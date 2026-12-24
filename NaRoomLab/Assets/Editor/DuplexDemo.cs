using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static class DuplexDemo
    {
        const string Path="Assets/NaRoomDuplex.unity";
        public static void Launch() => EditorApplication.delayCall+=Open;

        [MenuItem("工具/NaRoom/构件样板/复式与装修")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Path);
            NaRoomWindow.OpenStudio();
            FrameInterior(EditorWindow.GetWindow<NaRoomWindow>());
        }

        internal static void FrameInterior(NaRoomWindow window)
        {
            window.Frame(false);
            var view=SceneView.lastActiveSceneView;
            if(!view || view.position.height<450) return;
            float scale=Mathf.Lerp(.84f,.68f,Mathf.InverseLerp(450,770,view.position.height));
            view.LookAtDirect(view.pivot,view.rotation,view.size*scale);
        }

        static Layout Home()
        {
            var p=new Layout().Add(0,0,10900,7300).Split(true,7300,0,7300);
            var divider=p.walls.Single(w=>w.Shared);
            p=p.SetCut(new Cutout{host=divider.id,wall=true,axis=0,left=1000,right=3200,
                bottom=0,top=2480,shape=Aperture.Arch})
                .SetCut(new Cutout{host=divider.id,wall=true,axis=0,left=4350,right=6100,
                    bottom=660,top=2410,shape=Aperture.Oval});
            var door=Fixture.Make(FixtureKind.Door,2);
            var window=Fixture.Make(FixtureKind.Window,2);window.count=3;window.rows=2;
            foreach(var w in p.walls.ToArray())
            {
                if(w.Shared) continue;
                if(!w.vertical && w.line==0 && w.a==0)
                {
                    p=p.PlaceFrame(door,w.id,3650,2000,2260,0);
                    foreach(int u in new[]{1400,5900}) p=p.PlaceFrame(window,w.id,u,1680,1470,740);
                }
                else if(w.Length>6000)
                {
                    foreach(int u in new[]{1840,5460}) p=p.PlaceFrame(window,w.id,u,2350,1690,580);
                }
                else p=p.PlaceFrame(window,w.id,(w.a+w.b)/2,2190,1580,660);
            }
            foreach(var r in p.rooms.ToArray())
            {
                var f=Fixture.Make(FixtureKind.Skirt,1);f.anchor=r.id;f.height=130;
                p=p.SetFixture(f)
                   .Decorate(new Finish{part=Part.Floor,room=r.id,material=r.x0==0?"Cypress":"Walnut",repeat=1800})
                   .Decorate(new Finish{part=Part.Wall,room=r.id,material=r.x0==0?"Plaster":"Sage",repeat=1500})
                   .Decorate(new Finish{part=Part.Ceiling,room=r.id,material="Plaster",repeat=2000,drop=100});
            }
            var stair=Fixture.Make(FixtureKind.Stairs);
            stair.x=1420;stair.endX=5800;stair.z=stair.endZ=5890;stair.width=1170;
            var roof=Fixture.Make(FixtureKind.Roof,3);roof.overhang=750;roof.height=2180;
            return p.SetFixture(stair).FitRoof(roof).DressBuilding(Craft.Kyoto);
        }

        static Layout Rail(Layout p,int x,int z,int a,int b)
        {
            var rail=Fixture.Make(FixtureKind.Beam);
            rail.width=64;rail.height=65;
            rail.x=x;rail.z=z;rail.endX=a;rail.endZ=b;
            int n=Mathf.CeilToInt(rail.Run/560f);
            for(int i=0;i<n;i++)
            {
                var post=Fixture.Make(FixtureKind.Column);
                post.width=i==0?90:49;post.height=935;post.detail=false;post.plain=true;
                post.x=x+(a-x)*i/n;post.z=z+(b-z)*i/n;
                p=p.SetFixture(post);
            }
            foreach(int y in new[]{125,500,935}) {rail.elevation=y;p=p.SetFixture(rail);}
            return p;
        }
        static Layout Entry(Layout p)
        {
            // The foundation, stone coping, steps and belt of timber are
            // individually editable. Keep all of them on the ground storey.
            p=p.Box(-180,-180,11080,7480,560,-720)
                .Box(-240,-240,11140,7540,60,-160)
                .Box(-240,-240,11140,0,100,-100)
                .Box(-240,7300,11140,7540,100,-100)
                .Box(-240,0,0,7300,100,-100)
                .Box(10900,0,11140,7300,100,-100)
                .Box(2040,-1080,5260,-240,720,-720);
            for(int i=1;i<=7;i++)
                p=p.Box(2040-i*42,-1080-i*258,5260+i*42,-1080-(i-1)*258,720-i*90,-720);
            var beam=Fixture.Make(FixtureKind.Beam,1);
            beam.elevation=2790;beam.height=220;beam.width=140;
            foreach(int offset in new[]{-80,7380})
            {
                beam.x=-150;beam.z=beam.endZ=offset;beam.endX=11050;
                p=p.SetFixture(beam);
            }
            foreach(int offset in new[]{-80,10980})
            {
                beam.z=-10;beam.x=beam.endX=offset;beam.endZ=7310;
                p=p.SetFixture(beam);
            }
            return p;
        }

        static NaRoomDocument Build()
        {
            var doc=EavesDemo.Create(Home());
            var upper=SceneBuilder.AddLevel(doc);
            SceneBuilder.SelectLevel(doc);
            SceneBuilder.Apply(doc,Entry(doc.plan.Void(1830,1780,4680,3830)),"中庭与门前石阶");
            SceneBuilder.SelectLevel(upper);
            var p=upper.plan;
            var front=p.walls.Single(w=>!w.vertical && w.line==0 && w.a==0);
            if(p.openings.Any(o=>p.GetWall(o.wall).Exterior))throw new InvalidOperationException("外门不应复制到楼上。");
            var screen=Fixture.Make(FixtureKind.Window,2);screen.craft=Craft.Kyoto;screen.rows=2;
            p=p.PlaceFrame(screen,front.id,3650,2000,1470,740);
            p=Rail(p,1760,1710,4750,1710);p=Rail(p,4750,1710,4750,3900);
            p=Rail(p,4750,3900,1760,3900);p=Rail(p,1760,3900,1760,1710);
            p=Rail(p,5820,5190,1350,5190);p=Rail(p,1350,5190,1350,6590);
            p=Rail(p,1350,6590,5820,6590);
            SceneBuilder.Apply(upper,p,"回廊栏杆");
            SceneBuilder.SelectLevel(doc);
            Camera.main.transform.position=new Vector3(17,10,-14);
            Camera.main.transform.LookAt(new Vector3(5.45f,3,3.65f));
            Camera.main.fieldOfView=35;
            return doc;
        }

        static void Walk(NaRoomDocument doc)
        {
            var probe=new GameObject("Test stairs");
            var actor=probe.AddComponent<NaRoomWalker>();
            actor.Setup(doc.plan,doc.plan.rooms.First());
            probe.transform.position=new Vector3(.75f,.04f,5.89f);
            probe.transform.rotation=Quaternion.identity;
            Physics.SyncTransforms();
            for(int i=0;i<174;i++) actor.Step(1,0,1f/60);
            var high=probe.transform.position;
            for(int i=0;i<174;i++) actor.Step(-1,0,1f/60);
            var low=probe.transform.position;
            probe.transform.position=new Vector3(3.65f,-.585f,-2.69f);
            Physics.SyncTransforms();
            for(int i=0;i<118;i++) actor.Step(0,1,1f/60);
            var entry=probe.transform.position;
            UnityEngine.Object.DestroyImmediate(probe);
            Debug.Log("NaRoom HOME entrance "+entry);
            if(entry.z<.8f || Mathf.Abs(entry.y)>.10f) throw new InvalidOperationException("entry blocked "+entry);
            Debug.Log("NaRoom HOME stair trip "+high+" -> "+low);
            if(high.x<6 || Mathf.Abs(high.y-3)>.11f || low.x>1.3f || Mathf.Abs(low.y)>.11f)
                throw new InvalidOperationException("stairs blocked");
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            var doc=Build();
            Walk(doc);
            if(!File.Exists(Path) && !EditorSceneManager.SaveScene(doc.gameObject.scene,Path)) throw new IOException(Path);
            EditorSceneManager.OpenScene(Path);
            doc=SceneBuilder.Active();
            if(!doc.above || doc.above.plan.floorGaps.Count!=2 || doc.above.plan.finishes.Count!=6)
                throw new InvalidOperationException("duplex reload");
            Walk(doc);
            foreach(var layer in new[]{doc,doc.above})
            {
                var patches=layer.owned.Where(g=>g && g.name.StartsWith("Infill ")).ToArray();
                if(patches.Length!=2 || patches.Any(g=>!g.GetComponent<MeshRenderer>().sharedMaterials.Any(m=>m && m.name=="Sage")))
                    throw new InvalidOperationException("Arch and circle need a continuous wall finish.");
            }
            EavesDemo.Backdrop(doc);
            var upper=doc.above;
            EavesDemo.Take("HomeWhole",new Vector3(5.45f,3.15f,3.1f),new Vector3(9,6,-15),6.45f,1450,1040);
            for(int i=0;i<upper.architecture.Count;i++)
                if(upper.plan.fixtures[i].kind==FixtureKind.Roof) upper.architecture[i].SetActive(false);
            foreach(var g in upper.ceilings)g.SetActive(false);
            EavesDemo.Take("HomeAbove",new Vector3(5.45f,3.4f,3.65f),new Vector3(4,14,-7),6.1f,1450,1040);
            upper.output.SetActive(false);
            foreach(var g in doc.ceilings)g.SetActive(false);
            EavesDemo.Take("HomeRooms",new Vector3(5.45f,1.1f,3.65f),new Vector3(4,14,-7),6.1f,1450,1040);
            upper.output.SetActive(true);
            foreach(var g in doc.ceilings)g.SetActive(true);
            var light=new GameObject("Interior photo").AddComponent<Light>();
            light.type=LightType.Point;light.transform.position=new Vector3(3.6f,2.48f,2.9f);
            light.range=10;light.intensity=1.25f;light.color=new Color(1,.93f,.83f);
            var camera=Camera.main;camera.orthographic=false;
            camera.transform.position=new Vector3(.75f,1.69f,.62f);
            camera.transform.LookAt(new Vector3(5.6f,1.28f,4.9f));camera.fieldOfView=58;
            var frame=RenderTexture.GetTemporary(1344,810,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var texture=new Texture2D(frame.width,frame.height,TextureFormat.RGB24,false);var prev=RenderTexture.active;
            try
            {
                camera.targetTexture=frame;camera.Render();RenderTexture.active=frame;
                texture.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);texture.Apply();
                File.WriteAllBytes("Logs/HomeInside.png",texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(frame);UnityEngine.Object.DestroyImmediate(texture);
            }
            Debug.Log("NaRoom HOME PASS duplex reload and stair round trip");
        }
    }
}
