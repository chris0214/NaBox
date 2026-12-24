using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

namespace NaRoom
{
    public static class EavesDemo
    {
        // Keep the original high-density samples and any user edits intact.
        public const string Court="Assets/NaRoomEavesLOD.unity",Town="Assets/NaRoomKyotoLOD.unity";
        public const string Wings="Assets/NaRoomWings.unity";
        [MenuItem("工具/NaRoom/构件样板/双翼合院")]
        public static void OpenWings()=>Show(Wings);
        [MenuItem("工具/NaRoom/构件样板/江南庭院")]
        public static void OpenCourt()=>Show(Court);
        [MenuItem("工具/NaRoom/构件样板/和风町屋")]
        public static void OpenTown()=>Show(Town);
        static void Show(string path)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(path);
            NaRoomWindow.ShowSample();
            var window=EditorWindow.GetWindow<NaRoomWindow>();
            window.ChangeMode(NaRoomWindow.Mode.Parts);
            window.Frame(false);
            var view=SceneView.lastActiveSceneView;
            if(view && path==Wings) view.LookAtDirect(new Vector3(3.95f,2,4.23f),Quaternion.Euler(41,-151,0),8.8f);
            else if(view) view.LookAtDirect(new Vector3(4.2f,2.14f,1.9f),Quaternion.Euler(15,-27,0),7.73f);
        }

        internal static Layout House(Craft craft)
        {
            var p=new Layout().Add(0,0,8400,5400);
            var front=p.walls.Single(w=>!w.vertical && w.line==0);
            var door=Fixture.Make(FixtureKind.Door,2);door.width=97;door.shut=true;
            var win=Fixture.Make(FixtureKind.Window,craft==Craft.Gothic?2:0);
            p=p.PlaceFrame(door,front.id,4200,1680,2220,0);
            foreach(int x in new[]{1630,6770}) p=p.PlaceFrame(win,front.id,x,1720,1570,624);
            foreach(var w in p.walls.Where(v=>v.vertical).ToArray())
                p=p.PlaceFrame(win,w.id,2700,1980,1610,573);
            var skirt=Fixture.Make(FixtureKind.Skirt,1);
            skirt.width=28;skirt.height=154;skirt.anchor=p.rooms.First().id;p=p.SetFixture(skirt);
            foreach(int x in new[]{150,2940,5460,8250})
            {
                var col=Fixture.Make(FixtureKind.Column,craft==Craft.Jiangnan?1:craft==Craft.Deco?2:0);
                col.x=x;col.z=-1120;col.height=2590;col.width=259;
                p=p.SetFixture(col);
            }
            var beam=Fixture.Make(FixtureKind.Beam);
            beam.height=310;beam.width=265;beam.elevation=2590;
            beam.x=-160;beam.endX=8560;beam.z=beam.endZ=-1120;p=p.SetFixture(beam);
            foreach(int x in new[]{150,8250})
            {
                beam.x=beam.endX=x;beam.z=-1120;beam.endZ=90;
                p=p.SetFixture(beam);
            }
            var roof=Fixture.Make(FixtureKind.Roof,3);
            roof.z=-1120;roof.endX=8400;roof.endZ=5400;
            roof.height=craft==Craft.Jiangnan?1990:craft==Craft.Gothic?2920:2150;
            roof.overhang=craft==Craft.Jiangnan?780:craft==Craft.Kyoto?710:394;
            var s=Fixture.Make(FixtureKind.Stairs);
            s.x=s.endX=4200;s.z=-2900;s.endZ=-1470;s.width=1940;s.elevation=-720;s.height=720;
            return p.Box(-145,-1470,8545,5545,620,-720).Box(-145,-1470,8545,0,100,-100)
                .Box(-145,0,0,5400,100,-100).Box(8400,0,8545,5400,100,-100).Box(-145,5400,8545,5545,100,-100)
                .SetFixture(s).FitRoof(roof).DressBuilding(craft);
        }

        static Layout WingCourt()
        {
            var p=RoofReview.Wing("U",Craft.Jiangnan);
            var window=Fixture.Make(FixtureKind.Window);
            var door=Fixture.Make(FixtureKind.Door,2);
            foreach(var w in p.walls.ToArray())
            {
                int mid=(w.a+w.b)/2;
                if(w.Shared)
                {
                    p=p.PlaceFrame(Fixture.Make(FixtureKind.Door),w.id,mid,1480,2220,0);
                }
                else if(!w.vertical && w.line==4000)
                {
                    door.shut=true;p=p.PlaceFrame(door,w.id,mid,1650,2240,0);
                }
                else if(w.vertical && (w.line==0 || w.line==7900))
                {
                    foreach(int z in new[]{2010,6320})
                        if(w.a<z && z<w.b) p=p.PlaceFrame(window,w.id,z,2110,1510,680);
                }
                else if(w.vertical || w.line==8470)
                    p=p.PlaceFrame(window,w.id,mid,1560,1580,625);
            }
            foreach(var room in p.rooms)
            {
                var sk=Fixture.Make(FixtureKind.Skirt,1);sk.anchor=room.id;
                p=p.SetFixture(sk);
            }
            return p.Box(2650,4000,5250,8470,100,-100).DressBuilding(Craft.Jiangnan);
        }
        internal static NaRoomDocument Create(Layout layout)
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var doc=SceneBuilder.New(new Layout());
            doc.plaster=AssetDatabase.LoadAssetAtPath<Material>(CraftMaterials.Dir+"Plaster.mat");
            doc.plinth=AssetDatabase.LoadAssetAtPath<Material>(CraftMaterials.Dir+"Paving.mat");
            SceneBuilder.Apply(doc,layout,"搭建屋檐样板");
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.56f,.618f,.688f);
            var sun=Object.FindObjectOfType<Light>();
            sun.intensity=.81f;sun.color=new Color(1,.926f,.813f);
            sun.shadowStrength=.795f;sun.shadows=LightShadows.Soft;
            sun.shadowNormalBias=.32f;sun.shadowBias=.11f;
            sun.transform.rotation=Quaternion.Euler(39,21,0);
            var camera=Camera.main;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.59f,.70f,.765f);
            camera.transform.position=new Vector3(13.7f,6.5f,-14.2f);
            camera.transform.LookAt(new Vector3(4.18f,2.03f,2.2f));
            camera.fieldOfView=31;
            return doc;
        }

        internal static void Take(string name,Vector3 aim,Vector3 delta,float size,int w=1460,int h=916)
        {
            var cam=Camera.main;cam.orthographic=true;cam.orthographicSize=size;
            cam.transform.position=aim+delta.normalized*(delta.y<0?8:21);cam.transform.LookAt(aim);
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
                RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(img);
            }
        }
        internal static void Backdrop(NaRoomDocument doc)
        {
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position=new Vector3(4.2f,-.77f,0);floor.transform.localScale=new Vector3(145,.1f,145);
            floor.GetComponent<Renderer>().sharedMaterial=doc.plaster;
        }
        static void CompareSeam()
        {
            // Same legacy saved scene, camera, light, and hidden ceiling.
            // Never write the modifications back to the original scene.
            EditorSceneManager.OpenScene(ArchitectureDemo.House);
            var doc=SceneBuilder.Active();
            Camera.main.clearFlags=CameraClearFlags.SolidColor;
            Camera.main.backgroundColor=new Color(.67f,.824f,.915f);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.72f,.755f,.79f);
            void Compare(string name)
            {
                foreach(var c in doc.ceilings) c.SetActive(false);
                Take(name,new Vector3(.4f,2.59f,2.91f),new Vector3(-12,.25f,-.9f),1.73f,1392,520);
            }
            Compare("EavesBefore");
            SceneBuilder.Apply(doc,doc.plan,"封边");
            Compare("EavesAfter");
            var bound=doc.plan.FitRoof(doc.plan.fixtures.Single(f=>f.kind==FixtureKind.Roof));
            SceneBuilder.Apply(doc,bound.DressBuilding(Craft.Jiangnan),"江南屋檐");
            Compare("EavesAfterCraft");
        }

        public static void Preview()
        {
            CraftMaterials.RequireLab();
            CraftMaterials.Prepare();
            CompareSeam();
            foreach(var style in StyleDemo.Families)
            {
                var doc=Create(House(style));
                Backdrop(doc);
                foreach(var c in doc.ceilings) c.SetActive(false);
                Take("Eaves"+style,new Vector3(4.2f,2.17f,1.78f),new Vector3(7,4.6f,-13),4.66f);
                if(style==Craft.Jiangnan || style==Craft.Kyoto)
                {
                    Take("EavesDetail"+style,new Vector3(7.84f,3.36f,-1.12f),new Vector3(5,1.4f,-8),1.77f);
                    Take("EavesSeam"+style,new Vector3(8.36f,2.26f,2.45f),new Vector3(12,-.68f,-2),2.31f);
                }
                var roof=doc.architecture.Last();
                Debug.Log("NaRoom QA EAVES "+style+" roof "+roof.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3+
                    " body "+roof.GetComponent<MeshCollider>().sharedMesh.triangles.Length/3);
                RenderSettings.ambientLight=new Color(.73f,.755f,.81f);
                foreach(var go in doc.owned)
                    if(go==roof || go.name.StartsWith("Wall ") || go.name.StartsWith("Joint ") ||
                        go.name.StartsWith("Lintel ") || go.name.StartsWith("NaRoom Window")) go.SetActive(false);
                Take("EavesBeam"+style,new Vector3(2.96f,2.41f,-1.13f),new Vector3(3.5f,-2.4f,-10),.806f,1160,584);
                var trim=doc.architecture[5];
                foreach(var go in doc.owned) go.SetActive(go==trim || go.name.StartsWith("Floor "));
                Take("EavesTrim"+style,new Vector3(.41f,.119f,.39f),new Vector3(5.7f,2,7),.362f,1160,584);
            }
            var plan=new Layout().Add(0,0,7900,4000).Add(0,4000,3800,7710);
            var top=Fixture.Make(FixtureKind.Roof,3);top.craft=Craft.Kyoto;top.overhang=446;
            var model=Create(plan.FitRoof(top));Backdrop(model);
            foreach(var c in model.ceilings) c.SetActive(false);
            Take("EavesL",new Vector3(3.95f,1.9f,3.82f),new Vector3(6,14,9),5.98f);
        }

        public static void Run()
        {
            CraftMaterials.RequireLab();
            CraftMaterials.Prepare();
            foreach(var style in new[]{Craft.Jiangnan,Craft.Kyoto})
            {
                string path=style==Craft.Jiangnan?Court:Town;
                if(!File.Exists(path))
                {
                    var model=Create(House(style));
                    if(!EditorSceneManager.SaveScene(model.gameObject.scene,path)) throw new IOException(path);
                }
                EditorSceneManager.OpenScene(path);
                var doc=SceneBuilder.Active();
                if(!doc || doc.architecture.Count!=15 || doc.plan.fixtures.Any(f=>f.craft!=style) ||
                    doc.architecture.Any(g=>!g || !g.GetComponent<MeshFilter>().sharedMesh || g.GetComponent<Renderer>().sharedMaterials.Any(m=>!m)) ||
                    doc.builtColliders.Any(g=>!g || !g.sharedMesh)) throw new InvalidOperationException("Sample reload "+path);
                RoofLodCheck.Validate(doc,path,true);
                Debug.Log("NaRoom QA EAVES reload "+path);
            }
            if(!File.Exists(Wings))
            {
                var court=Create(WingCourt());
                Camera.main.transform.position=new Vector3(13,13,23);
                Camera.main.transform.LookAt(new Vector3(3.95f,1.82f,4.235f));
                Camera.main.fieldOfView=35;
                if(!EditorSceneManager.SaveScene(court.gameObject.scene,Wings)) throw new IOException(Wings);
            }
            EditorSceneManager.OpenScene(Wings);
            var wings=SceneBuilder.Active();
            RoofLodCheck.Validate(wings,Wings,true);
            var roof=wings.plan.fixtures.First(x=>x.kind==FixtureKind.Roof);
            if(wings.plan.RoofBays(roof).Count!=3 || roof.roofScope>=0) throw new InvalidOperationException("U-shape reload");
            Backdrop(wings);
            EavesDemo.Take("RoofWings",new Vector3(3.95f,1.8f,4.235f),new Vector3(5.8f,10,10),5.72f,1440,1040);
            EavesDemo.Take("RoofWingsPlan",new Vector3(3.95f,1.8f,4.235f),new Vector3(0,12,-.0001f),5.13f,1180,1096);
            Debug.Log("NaRoom QA EAVES reload "+Wings);
        }
    }
}
