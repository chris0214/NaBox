using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public static class CraftMaterials
    {
        internal const string Dir="Assets/NaRoom/Palette/";
        internal static void RequireLab()
        {
            if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"))
                throw new InvalidOperationException("Independent lab batch only");
        }
        public static void Prepare()
        {
            RequireLab();
            LabChecks.PrepareMaterials();
            void Add(string name,string hex,float gloss=.28f,float metal=0,string texture=null,float glow=0)
            {
                var path=Dir+name+".mat";
                if(File.Exists(path)) return;
                var m=new Material(Shader.Find("Standard"));
                ColorUtility.TryParseHtmlString("#"+hex,out var c);
                m.color=c;
                m.SetFloat("_Glossiness",gloss);
                m.SetFloat("_Metallic",metal);
                if(texture!=null)
                {
                    m.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+texture+".jpg");
                    if(!m.mainTexture) throw new InvalidOperationException("missing texture "+texture);
                }
                if(glow>0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor",c.linear*glow);
                    m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                }
                AssetDatabase.CreateAsset(m,path);
            }
            Add("Lacquer","AB4031",.41f,0,"OakVeneer");
            Add("Cypress","FFEFCA",.24f,0,"OakVeneer");
            Add("Walnut","8D6753",.27f,0,"OakVeneer");
            Add("Ink","212228",.3f,.1f);
            Add("Jade","144A48",.32f,.08f);
            Add("Gilt","E5AA54",.42f,.36f);
            Add("RicePaper","FFECC2",.08f,0,null,.16f);
            Add("Limestone","EADCC3",.18f);
            Add("Oxide","4B8278",.31f,.15f);
            Add("Ocean","236CA4",.32f,.06f,null,.26f);
            Add("Ruby","A63043",.32f,.04f,null,.32f);
            Add("Honey","F5A934",.32f,.06f,null,.24f);
            Add("Sage","7BBDB0",.34f,.08f,null,.25f);
            Add("Velvet","813141",.06f);
            Add("Plaster","B9B2A3",.07f);
            Add("Paving","625F5A",.11f);
            Add("SmokeTile","353E48",.23f);
            Add("Kawara","4F5863",.32f);
            Add("Glaze","536E76",.34f);
            Add("CopperRoof","42746E",.38f,.19f);
            Add("WelshSlate","C6CFDA",.2f,0,"RoofSlates");
            Add("Bronze","945733",.33f,.23f);
            Add("Plum","673532",.29f,0,"OakVeneer");
            foreach(var name in new[]{"Corinthian","Ionic","Voussoirs","Shoji","Newel","Baluster"})
            {
                Add(name,"FFFFFF",.17f,0,name);
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NaRoom/Editor/Modules/"+name+".obj");
                if(!asset) throw new InvalidOperationException(name+" not imported");
                var mesh=asset.GetComponentInChildren<MeshFilter>().sharedMesh;
                if(mesh.uv.Length!=mesh.vertexCount || mesh.normals.Length!=mesh.vertexCount) throw new InvalidOperationException(name+" import");
                Debug.Log("NaRoom QA STYLES import "+name+" "+mesh.bounds+" tris="+mesh.triangles.Length/3);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
