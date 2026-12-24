using System.IO;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    // Editor-only bake. Rolling channels, the raised collar and weathered lap
    // edges are periodic in both directions. Derive tangent normals in metres.
    public static class RoofBake
    {
        const string Dir=CraftMaterials.Dir;
        const int Count=512;
        static float Bell(float x)=>Mathf.Exp(-x*x);
        static float Band(float x,float r)=>Mathf.Clamp01((r-Mathf.Abs(x))*135f+.5f);
        static Color Tint(string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex,out Color c);return c;
        }
        static float Tile(float u,float v,out float value)
        {
            float x=Mathf.Repeat(u,1)-.5f;
            float center=1-Mathf.Min(1,Mathf.Abs(x)*2);
            float y=Mathf.Repeat(v-.032f*center*center,1);
            float arc=Mathf.Sqrt(Mathf.Max(0,1-19.6f*x*x));
            float cap=Mathf.SmoothStep(0,1,Band(x,.227f));
            float collar=Mathf.Repeat(v+.32f,1);
            float roll=.047f*arc+.003f;
            float lap=.013f*(1-y)*Mathf.SmoothStep(0,1,Mathf.Min(y*43,1));
            float bevel=Bell((collar-.076f)*19);
            float grime=.74f+.26f*Mathf.SmoothStep(0,1,Mathf.Min(.5f*(1-y)*14,1));
            float scratch=.013f*Mathf.Sin(75.398224f*u+Mathf.Sin(6.283185f*v)*.4f);
            float grain=.029f*Mathf.Sin(6.2831853f*(u*19+v*4))*
                Mathf.Sin(6.2831853f*(u*7-v*14));
            float mortar=1-.395f*Bell((Mathf.Abs(x)-.234f)*22);
            value=Mathf.Lerp((.91f+.085f*center)*grime+.13f*Bell((y-.032f)*36),
                .97f+arc*.21f+.106f*bevel-.19f*Bell((collar-.14f)*65),cap)*mortar+grain+scratch;
            return Mathf.Lerp(.008f*center*center+lap,roll+bevel*.0055f,cap);
        }

        // The bottom half of the shared atlas is a palette for the narrow trim,
        // the top holds four embossed roundels with a gutter on every side.
        static readonly Color[] Tones={
            Tint("353E48"),Tint("505A68"),Tint("526E79"),Tint("9F392A"),
            Tint("4D342A"),Tint("C08D60"),Tint("114944"),Tint("DAA051"),
            Tint("E2D6BE"),Tint("262429"),Tint("734525"),Tint("35363D"),
            Tint("8E5A3B"),Tint("693329"),Tint("46312C"),Tint("1E2732")
        };
        static float Trim(float u,float v,out Color col)
        {
            if(v<.5f)
            {
                int k=Mathf.FloorToInt(8*u)+8*Mathf.FloorToInt(v*4);
                col=Tones[k];return 0;
            }
            int i=Mathf.FloorToInt(4*u);
            bool cn=i<2,accent=(i&1)!=0;
            float x=(Mathf.Repeat(4*u,1)-.5f)*2.32f;
            float y=(v-.75f)*4.64f;
            float r=Mathf.Sqrt(x*x+y*y);
            float a=Mathf.Atan2(y,x);
            float lobe=Mathf.Cos(a*(cn?8:5));
            float petal=Band(r-.425f,.095f+.084f*lobe)*Mathf.Clamp01((.45f+lobe)*2.05f);
            float bead=Band(r-.757f,.041f)*Mathf.Clamp01(Mathf.Cos(20*a)*1.5f);
            float rim=Band(r-.909f,.07f)+Band(r-.65f,.024f);
            float bloom=Mathf.Max(petal,Mathf.Clamp01((.224f-r)*90));
            float shape=Mathf.Clamp01(rim+bead+bloom);
            var edge=cn?Tones[2]:Tones[1];
            var c=Color.Lerp(Tones[0]*.67f,edge,rim+bead);
            col=Color.Lerp(c,accent?(cn?Tones[7]:Tones[8]):Tones[1]*1.27f,bloom);
            if(r>1) col=Tones[0]*.78f;
            return .0028f*shape+.002f*Mathf.Clamp01(1-r*r);
        }

        static Texture2D Save(string file,Color32[] pixels,int width,int height,bool normal,bool repeat)
        {
            string asset=Dir+file+".png";
            var t=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
            t.SetPixels32(pixels);t.Apply();
            File.WriteAllBytes(asset,t.EncodeToPNG());Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(asset,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(asset);
            importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            importer.sRGBTexture=!normal;
            importer.alphaSource=TextureImporterAlphaSource.None;
            importer.wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
            importer.anisoLevel=4;importer.filterMode=FilterMode.Trilinear;importer.mipmapEnabled=true;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
        }
        static void Bake(bool trim)
        {
            int w=trim?1024:Count,h=Count;
            var diff=new Color32[w*h];var normals=new Color32[w*h];var z=new float[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int k=x+w*y;
                float u=(x+.5f)/w,v=(y+.5f)/h;
                Color c;
                if(trim) z[k]=Trim(u,v,out c);
                else
                {
                    z[k]=Tile(u*2,v*2,out float shade);
                    c=new Color(1,.998f,.99f)*(shade*.76f);
                }
                c.a=1;diff[k]=c;
            }
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int k=x+w*y;
                float dx=z[(x+w-1)%w+y*w]-z[(x+1)%w+y*w];
                float dy=z[x+(y+h-1)%h*w]-z[x+(y+1)%h*w];
                var n=new Vector3(dx*.5f*w/(trim?.53f:.46f),dy*.5f*h/(trim?.265f:.66f),1).normalized;
                normals[k]=new Color(.5f+.5f*n.x,.5f+.5f*n.y,.5f+.5f*n.z,1);
            }
            string file=trim?"EaveMedallion":"PanAndRoll";
            var albedo=Save(file,diff,w,h,false,!trim);
            var relief=Save(file+"Normal",normals,w,h,true,!trim);
            void MaterialFor(string name,Color color,float bump)
            {
                string path=Dir+name+".mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                bool create=!material;
                if(create) material=new Material(Shader.Find("Standard"));
                material.mainTexture=albedo;material.color=color;
                material.SetFloat("_Glossiness",trim?.29f:.235f);
                material.SetTexture("_BumpMap",relief);
                material.SetFloat("_BumpScale",bump);material.EnableKeyword("_NORMALMAP");
                if(create) AssetDatabase.CreateAsset(material,path);
                else EditorUtility.SetDirty(material);
            }
            if(trim) MaterialFor("CarvedFascia",Color.white,.82f);
            else
            {
                MaterialFor("GreyPanTile",Tint("526074"),.85f);
                MaterialFor("SilverPanTile",Tint("657081"),.86f);
            }
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            Bake(false);Bake(true);
            AssetDatabase.SaveAssets();
            Debug.Log("NaRoom QA ROOF baked two shared tile maps and two trim maps");
        }
    }
}
