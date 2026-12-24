using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    public static class ArchitectureDemo
    {
        public const string House="Assets/NaRoomModules.unity", Gallery="Assets/NaRoomModulesGallery.unity";
        [MenuItem("工具/NaRoom/构件样板/住宅")]
        public static void OpenHouse()=>OpenExample(House);
        [MenuItem("工具/NaRoom/构件样板/楼梯和屋顶")]
        public static void OpenGallery()=>OpenExample(Gallery);
        static void OpenExample(string path)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(path);
            NaRoomWindow.ShowSample();
            var window=EditorWindow.GetWindow<NaRoomWindow>();
            window.ChangeMode(NaRoomWindow.Mode.Parts);
            window.Frame(false);
        }

        static void Check(bool value,string why)
        {
            if(!value) throw new InvalidOperationException("NaRoom QA ARCH "+why);
        }
        static Fixture Piece(FixtureKind type,int style,int x,int z,int endX=0,int endZ=0)
        {
            var f=Fixture.Make(type,style);f.x=x;f.z=z;f.endX=endX;f.endZ=endZ;return f;
        }
        static Layout Cottage()
        {
            var p=new Layout().Add(0,0,10000,7000).Split(true,6000,0,7000);
            var front=p.walls.Single(w=>!w.vertical && w.line==0 && w.a==0);
            var room=p.walls.Single(w=>!w.vertical && w.line==0 && w.b==10000);
            var inside=p.walls.Single(w=>w.Shared);
            p=p.PlaceFrame(Fixture.Make(FixtureKind.Door,2),front.id,3500,1500,2340,0)
                .PlaceFrame(Fixture.Make(FixtureKind.Window,2),front.id,1300,1800,1450,740)
                .PlaceFrame(Fixture.Make(FixtureKind.Window,1),room.id,8000,2500,1750,510)
                .PlaceFrame(Fixture.Make(FixtureKind.Door,1),inside.id,3400,1100,2200,0);
            foreach(var w in p.walls.Where(w=>w.vertical && !w.Shared).ToArray())
                p=p.PlaceFrame(Fixture.Make(FixtureKind.Window,2),w.id,3650,3400,1500,750);
            foreach(var r in p.rooms)
            {
                var f=Fixture.Make(FixtureKind.Skirt,1);f.anchor=r.id;p=p.SetFixture(f);
            }
            var roof=Piece(FixtureKind.Roof,3,0,-1470,10000,7000);
            roof.height=1900;roof.overhang=380;
            p=p.SetFixture(roof);
            foreach(int x in new[]{240,2400,4600,6000,9760})
            {
                var post=Piece(FixtureKind.Column,0,x,-1220);post.width=205;post.height=2580;p=p.SetFixture(post);
            }
            var beam=Piece(FixtureKind.Beam,0,20,-1220,9980,-1220);beam.elevation=2580;beam.height=320;
            p=p.SetFixture(beam).Box(-100,-1570,10100,0,850,-850)
                .Box(-100,0,10100,7080,750,-850);
            var stairs=Piece(FixtureKind.Stairs,0,3500,-3240,3500,-1570);
            stairs.height=850;stairs.elevation=-850;stairs.width=1850;
            p=p.SetFixture(stairs);
            return p;
        }
        static Layout Collection()
        {
            var p=new Layout();
            for(int i=0;i<5;i++)
            {
                int x=(i-2)*5000;
                var roof=Piece(FixtureKind.Roof,i,x-1830,3300,x+1830,6360);
                roof.elevation=2580; roof.height=i==0?160:1130;
                p=p.SetFixture(roof).Box(x-1970,3160,x+1970,6500,160,-160);
                foreach(int z in new[]{3550,6100})
                {
                    foreach(int side in new[]{-1,1})
                    {
                        var post=Piece(FixtureKind.Column,i%3,x+side*1570,z);
                        post.width=225;post.height=2340;p=p.SetFixture(post);
                    }
                    var beam=Piece(FixtureKind.Beam,i%2,x-1830,z,x+1830,z);
                    beam.height=240;beam.elevation=2340;p=p.SetFixture(beam);
                }
            }
            for(int i=0;i<4;i++)
            {
                int x=-9700+i*5800;
                var s=Piece(FixtureKind.Stairs,i,x,-4900,x,i==0?-720:-2580);
                s.width=1250;
                if(i==3) {s.z=-2750; s.endX=x+1480; s.endZ=s.z;s.width=1360;}
                p=p.SetFixture(s);
            }
            return p;
        }

        static NaRoomDocument Create(string path,Layout p)
        {
            if(!File.Exists(path))
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                var doc=SceneBuilder.New(p);
                var cam=Camera.main;
                cam.transform.position=new Vector3(12,8,-14);
                cam.transform.LookAt(new Vector3(4,1.3f,2.3f));
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.59f,.66f,.77f);
                var sun=Object.FindObjectOfType<Light>();
                if(sun) { sun.intensity=1.12f; sun.shadowStrength=.52f; sun.transform.rotation=Quaternion.Euler(48,-32,0); }
                Check(EditorSceneManager.SaveScene(scene,path),"save "+path);
            }
            EditorSceneManager.OpenScene(path);
            var result=SceneBuilder.Active();
            Check(result && result.architecture!=null && result.architecture.Count==p.fixtures.Count,"sample changed; left untouched "+path);
            Check(result.architecture.All(g=>g && g.GetComponent<MeshFilter>().sharedMesh &&
                g.GetComponent<MeshFilter>().sharedMesh.vertexCount>0 && g.GetComponent<Renderer>().sharedMaterials.All(m=>m)),"render meshes after reopen");
            Check(result.builtColliders.All(c=>c && c.sharedMesh && c.sharedMesh.vertexCount>0),"collision meshes after reopen");
            Debug.Log("NaRoom QA ARCH reload "+path+" components="+result.architecture.Count+" meshes="+result.builtMeshes.Count);
            return result;
        }

        static void Render(string name,Vector3 center,float size,Vector3 dir,bool inside=false)
        {
            var cam=Camera.main;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.128f,.177f,.23f);
            cam.orthographic=true;cam.orthographicSize=size;
            cam.transform.position=center+dir.normalized*47;
            cam.transform.LookAt(center);
            var light=Object.FindObjectOfType<Light>();
            if(light) light.transform.rotation=Quaternion.Euler(46,37,0);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position=new Vector3(center.x,inside?-1.01f:-.33f,center.z);
            floor.transform.localScale=new Vector3(130,.3f,130);
            floor.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/NaRoom/Palette/Iron.mat");
            int w=1440,h=inside?900:780;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var img=new Texture2D(w,h,TextureFormat.RGB24,false);
            var prev=RenderTexture.active;
            try
            {
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                img.ReadPixels(new Rect(0,0,w,h),0,0);img.Apply();
                File.WriteAllBytes("Logs/"+name+".png",img.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture=null;RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(img);Object.DestroyImmediate(floor);
            }
        }

        public static void Run()
        {
            Check(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"),"lab batch only");
            LabChecks.PrepareMaterials();
            var house=Create(House,Cottage());
            Render("Modules-House",new Vector3(5,1.35f,1.7f),5.5f,new Vector3(6,5,-13),true);
            Render("Modules-Porch",new Vector3(3.45f,1.15f,-.8f),2.35f,new Vector3(-2,1,-13),true);
            foreach(var go in house.ceilings.Concat(house.architecture.Where((g,i)=>house.plan.fixtures[i].kind==FixtureKind.Roof)))
                go.GetComponent<Renderer>().enabled=false;
            Render("Modules-Inside",new Vector3(5,1.15f,2.25f),7.15f,new Vector3(5,15,-8),true);
            var gallery=Create(Gallery,Collection());
            Render("Modules-Gallery",new Vector3(0,1.55f,.9f),8.7f,new Vector3(3,12,-9));
            Render("Modules-Stairs",new Vector3(2.5f,1.65f,-3.2f),2.85f,new Vector3(-7,7,-11));
            Check(gallery.plan.fixtures.Count(f=>f.kind==FixtureKind.Stairs)==4,"stairs");
            Debug.Log("NaRoom QA ARCH DEMO PASS");
        }
    }
}
