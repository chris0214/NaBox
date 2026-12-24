using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace NaRoom
{
    public static class FurnitureBake
    {
        const string Root="Assets/NaRoom/Furniture/", Cards="Assets/NaRoom/Editor/Library/";
        [Serializable] class Catalog { public Entry[] items=null; }
        [Serializable] class Entry
        {
            public string key="",title="",source="";
            public int style=0,kind=0,triangles=0;
            public string[] materials=null;
        }
        static readonly Dictionary<string,string> Tints=new Dictionary<string,string>{
            {"Indigo","304462"},{"Straw","D6C78D"},{"Silk","F89A62"},{"Washi","FFE4AC"},
            {"Moss","648275"},{"Linen","F5E8D9"},{"Saffron","D49D49"},{"OceanVelvet","246262"},{"Tea","8E4424"}};
        static Material Surface(string key)
        {
            var palette=AssetDatabase.LoadAssetAtPath<Material>("Assets/NaRoom/Palette/"+key+".mat");
            if(palette) return palette;
            string path=Root+key+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat) return mat;
            mat=new Material(Shader.Find("Standard"));
            mat.name=key;
            if(Tints.TryGetValue(key,out var hex))
            {
                ColorUtility.TryParseHtmlString("#"+hex,out var tone);
                mat.color=tone;
                if(key=="Washi" || key=="Silk")
                {
                    mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",tone*.46f);
                }
                if(key=="Straw") mat.mainTexture=Surface("Cypress").mainTexture;
            }
            else
            {
                bool detailed=File.Exists(Root+"Textures/"+key+"_diff_2k.jpg");
                Texture2D Load(string suffix)
                {
                    string file=Root+"Textures/"+key+"_"+suffix+(detailed?"_2k.jpg":"_1k.jpg");
                    var importer=AssetImporter.GetAtPath(file) as TextureImporter;
                    if(!importer) throw new FileNotFoundException(file);
                    importer.textureType=suffix=="diff"?TextureImporterType.Default:TextureImporterType.NormalMap;
                    importer.maxTextureSize=detailed?2048:1024;
                    importer.SaveAndReimport();
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
                }
                mat.mainTexture=Load("diff");mat.SetTexture("_BumpMap",Load("nor_gl"));
                mat.EnableKeyword("_NORMALMAP");mat.SetFloat("_BumpScale",.78f);
                if(detailed)
                {
                    // Standard expects metal in red, occlusion in green and smoothness in alpha.
                    string src=Directory.Exists("../../../Modeling/Furniture/Seating")?"../../../":"../";
                    bool roughOnly=key=="sofa_03";
                    var raw=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                    try
                    {
                        string file=src+"Modeling/Furniture/Seating/textures/"+key+(roughOnly?"_rough":"_arm")+"_2k.jpg";
                        if(!raw.LoadImage(File.ReadAllBytes(file))) throw new IOException(file);
                        var px=raw.GetPixels32();
                        for(int i=0;i<px.Length;i++)
                        {
                            var s=px[i];
                            px[i]=new Color32(roughOnly?(byte)0:s.b,roughOnly?(byte)255:s.r,0,(byte)(255-s.g));
                        }
                        raw.Reinitialize(raw.width,raw.height,TextureFormat.RGBA32,false);
                        raw.SetPixels32(px);raw.Apply();
                        string output=Root+"Textures/"+key+"_surface.png";
                        File.WriteAllBytes(output,raw.EncodeToPNG());
                        AssetDatabase.ImportAsset(output);
                        var importer=(TextureImporter)AssetImporter.GetAtPath(output);
                        importer.sRGBTexture=false;importer.maxTextureSize=1024;importer.SaveAndReimport();
                        var packed=AssetDatabase.LoadAssetAtPath<Texture2D>(output);
                        mat.SetTexture("_MetallicGlossMap",packed);
                        mat.EnableKeyword("_METALLICGLOSSMAP");
                        mat.SetFloat("_GlossMapScale",.94f);
                        if(!roughOnly) mat.SetTexture("_OcclusionMap",packed);
                    }
                    finally {UnityEngine.Object.DestroyImmediate(raw);}
                }
            }
            mat.enableInstancing=true;
            mat.SetFloat("_Glossiness",.19f);
            AssetDatabase.CreateAsset(mat,path);return mat;
        }
        // Vertex sharing keeps authored split normals and UV seams intact.
        static Mesh Read(Entry item,string path)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();
            var lookup=new Dictionary<(Vector3,Vector3,Vector2),int>();
            var mesh=new Mesh{name=item.key};
            var parts=new List<int[]>();
            using(var reader=new BinaryReader(File.OpenRead(path)))
            foreach(var key in item.materials)
            {
                var group=new int[reader.ReadInt32()];
                for(int i=0;i<group.Length;i++)
                {
                    Vector3 V()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    var p=V();var n=V();var q=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                    if(!lookup.TryGetValue((p,n,q),out int index))
                    {
                        lookup[(p,n,q)]=index=vertices.Count;vertices.Add(p);normals.Add(n);uv.Add(q);
                    }
                    group[i]=index;
                }
                parts.Add(group);
            }
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
            mesh.subMeshCount=parts.Count;
            for(int i=0;i<parts.Count;i++)mesh.SetTriangles(parts[i],i);
            mesh.RecalculateBounds();mesh.RecalculateTangents();
            return mesh;
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            var src=File.Exists("../Bake/furniture.json")?"../Bake/":"../.checks/Furnishing/Bake/";
            var source=JsonUtility.FromJson<Catalog>(File.ReadAllText(src+"furniture.json"));
            Directory.CreateDirectory(Cards);Directory.CreateDirectory(Root);
            AssetDatabase.Refresh();
            foreach(var item in source.items)
            {
                var path=Cards+item.key+".asset";
                var card=AssetDatabase.LoadAssetAtPath<FurnitureCard>(path);
                if(!card)
                {
                    card=ScriptableObject.CreateInstance<FurnitureCard>();
                    card.key=item.key;card.title=item.title;
                    card.style=item.style;card.kind=item.kind;card.source=item.source;
                    card.materials=item.materials.Select(Surface).ToArray();
                    string meshFile=Root+item.key+".asset";
                    card.mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshFile);
                    if(!card.mesh)
                    {
                        card.mesh=Read(item,src+item.key+".bin");
                        AssetDatabase.CreateAsset(card.mesh,meshFile);
                    }
                    card.triangles=card.mesh.triangles.Length/3;
                    AssetDatabase.CreateAsset(card,path);
                }
                if(card.triangles!=item.triangles || card.triangles>(File.Exists(Root+"Textures/"+item.key+"_diff_2k.jpg")?8200:3200)) throw new Exception(item.key);
                if(!card.picture) FurnitureCard.Photograph(card);
            }
            AssetDatabase.SaveAssets();FurnitureCard.Invalidate();
            var single=FurnitureCard.All.Where(t=>!t.Group).ToArray();
            Debug.Log("NaRoom ART baked "+single.Length+" max "+single.Max(c=>c.triangles));
        }
    }
}
