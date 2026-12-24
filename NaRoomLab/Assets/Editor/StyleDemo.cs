using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    public static class StyleDemo
    {
        internal const string Street="Assets/NaRoomStyles.unity";
        internal static readonly Craft[] Families={Craft.Jiangnan,Craft.Kyoto,Craft.Classical,Craft.Gothic,Craft.Deco};
        [MenuItem("工具/NaRoom/构件样板/五种风格街廊")]
        internal static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Street);
            NaRoomWindow.ShowSample();
            var window=EditorWindow.GetWindow<NaRoomWindow>();
            window.ChangeMode(NaRoomWindow.Mode.Parts);
            window.Frame(false);
            var view=SceneView.lastActiveSceneView;
            if(view) view.LookAtDirect(new Vector3(3.15f,1,-.9f),Quaternion.Euler(11,-9,0),4.9f);
        }

        internal static Layout Bay(Layout plan,Craft style,int ox)
        {
            var p=plan.Add(ox,0,ox+6300,3950);
            var front=p.walls.Single(w=>w.a==ox && w.line==0 && !w.vertical);
            var door=Fixture.Make(FixtureKind.Door,2); door.craft=style;door.shut=true;door.width=97;
            var win=Fixture.Make(FixtureKind.Window,style==Craft.Gothic?2:0);win.craft=style;
            p=p.PlaceFrame(door,front.id,ox+1930,1660,2330,0)
                .PlaceFrame(win,front.id,ox+4350,1840,1850,504);
            for(int i=0;i<2;i++)
            {
                var col=Fixture.Make(FixtureKind.Column,style==Craft.Classical?i:style==Craft.Jiangnan?1:style==Craft.Deco?2:0);
                col.craft=style;col.x=ox+(i==0?410:5890);col.z=-470;
                col.width=style==Craft.Classical?415:380;col.height=2800;
                p=p.SetFixture(col);
            }
            var s=Fixture.Make(FixtureKind.Stairs);
            s.x=s.endX=ox+1930;s.z=-4620;s.endZ=-1380;s.width=1860;
            s.elevation=-1620;s.height=1620;s.craft=style;
            return p.Box(ox-100,-1380,ox+6400,4060,1620,-1620).SetFixture(s);
        }

        static NaRoomDocument Model(Layout layout)
        {
            var doc=SceneBuilder.New(new Layout());
            doc.plaster=AssetDatabase.LoadAssetAtPath<Material>(CraftMaterials.Dir+"Plaster.mat");
            doc.plinth=AssetDatabase.LoadAssetAtPath<Material>(CraftMaterials.Dir+"Paving.mat");
            SceneBuilder.Apply(doc,layout,"搭建样板街廊");
            return doc;
        }
        static void LightRig()
        {
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.515f,.545f,.6f);
            var sun=Object.FindObjectOfType<Light>();
            sun.intensity=.72f;
            sun.color=new Color(1f,.95f,.88f);
            sun.shadowStrength=.76f;
            sun.shadows=LightShadows.Soft;
            sun.shadowNormalBias=.33f;
            sun.shadowBias=.10f;
            sun.transform.rotation=Quaternion.Euler(38,33,0);
            var cam=Camera.main;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.117f,.15f,.176f);
            cam.transform.position=new Vector3(6.9f,3.55f,-10.1f);
            cam.transform.LookAt(new Vector3(3.15f,.65f,-1.45f));
            cam.fieldOfView=36;
        }

        // Each tile is a real Unity camera exposure of an editable fixture.
        static void Shot(Texture2D sheet,int row,int width,int height,Vector3 center,float size,
            Vector3 eye,string filename,Texture2D lineup,int x,int tileWidth)
        {
            var cam=Camera.main;
            cam.orthographic=true;cam.orthographicSize=size;
            cam.transform.position=center+eye.normalized*13;
            cam.transform.LookAt(center);
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var single=new Texture2D(width,height,TextureFormat.RGB24,false);
            var prev=RenderTexture.active;
            try
            {
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                single.ReadPixels(new Rect(0,0,width,height),0,0);single.Apply();
                File.WriteAllBytes("Logs/"+filename+".png",single.EncodeToPNG());
                sheet.ReadPixels(new Rect(0,0,width,height),0,(Families.Length-1-row)*height);
                var small=RenderTexture.GetTemporary(tileWidth,358,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
                try
                {
                    cam.targetTexture=small;cam.Render();RenderTexture.active=small;
                    lineup.ReadPixels(new Rect(0,0,tileWidth,358),x,(Families.Length-1-row)*364);
                }
                finally
                {
                    RenderTexture.active=prev;cam.targetTexture=null;
                    RenderTexture.ReleaseTemporary(small);
                }
            }
            finally
            {
                cam.targetTexture=null;RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(single);
            }
        }

        public static void Preview()
        {
            CraftMaterials.RequireLab();
            CraftMaterials.Prepare();
            var wall=new Texture2D(1360,716*Families.Length,TextureFormat.RGB24,false);
            var stairs=new Texture2D(1024,680*Families.Length,TextureFormat.RGB24,false);
            var lineup=new Texture2D(1226,364*Families.Length-6,TextureFormat.RGB24,false);
            lineup.SetPixels32(Enumerable.Repeat(new Color32(26,31,33,255),lineup.width*lineup.height).ToArray());
            lineup.Apply();
            wall.hideFlags=stairs.hideFlags=lineup.hideFlags=HideFlags.HideAndDontSave;
            for(int i=0;i<Families.Length;i++)
            {
                var style=Families[i];
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                var doc=Model(Bay(new Layout(),style,0));
                LightRig();
                var stair=doc.architecture.Last();
                stair.SetActive(false);
                Shot(wall,i,1360,716,new Vector3(3.15f,1.375f,-.3f),1.84f,
                    new Vector3(2.5f,1.19f,-12),"Style"+style,lineup,0,680);
                foreach(var item in doc.owned) item.SetActive(item==stair);
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.position=new Vector3(2,-1.71f,-3);
                floor.transform.localScale=new Vector3(60,.18f,60);
                floor.GetComponent<Renderer>().sharedMaterial=doc.plaster;
                Shot(stairs,i,1024,680,new Vector3(1.93f,-.29f,-3),2.14f,
                    new Vector3(11,5,-6),"Rail"+style,lineup,686,540);
                Debug.Log("NaRoom QA STYLES shot "+style+" triangles="+string.Join(",",doc.architecture.Select(go=>
                    go.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3)));
            }
            wall.Apply();stairs.Apply();lineup.Apply();
            File.WriteAllBytes("Logs/StyleLineup.png",lineup.EncodeToPNG());
            Object.DestroyImmediate(lineup);
            File.WriteAllBytes("Logs/StyleGallery.png",wall.EncodeToPNG());
            File.WriteAllBytes("Logs/StyleStairs.png",stairs.EncodeToPNG());
            Object.DestroyImmediate(wall);Object.DestroyImmediate(stairs);
        }

        public static void Run()
        {
            CraftMaterials.RequireLab();
            CraftMaterials.Prepare();
            if(!File.Exists(Street))
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                var layout=new Layout();
                for(int i=0;i<Families.Length;i++) layout=Bay(layout,Families[i],7400*i);
                Model(layout);
                LightRig();
                if(!EditorSceneManager.SaveScene(scene,Street)) throw new IOException(Street);
            }
            EditorSceneManager.OpenScene(Street);
            var doc=SceneBuilder.Active();
            if(!doc || !doc.plaster || !doc.plinth || doc.architecture.Count!=25 || doc.plan.fixtures.Count!=25 ||
                !Families.All(c=>doc.plan.fixtures.Count(f=>f.craft==c)==5) ||
                !doc.architecture.All(g=>g && g.GetComponent<MeshFilter>().sharedMesh &&
                  g.GetComponent<MeshCollider>().sharedMesh && g.GetComponent<Renderer>().sharedMaterials.All(m=>m)))
                throw new InvalidOperationException("Check sample. No existing scene was overwritten.");
            Debug.Log("NaRoom QA STYLES saved and reloaded "+doc.architecture.Count);
        }
    }
}
