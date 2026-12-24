using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static class ModuleCheck
    {
        static void Check(bool value,string why)
        {
            if(!value) throw new InvalidOperationException("NaRoom QA MODULE "+why);
        }
        public static void Run()
        {
            Check(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"),"lab batch only");
            Imports();
            var p=new Layout().Add(0,0,10000,7000).Split(true,6000,0,7000);
            var wall=p.walls.First(w=>!w.vertical && w.line==0 && w.a==0);
            p=p.PlaceFrame(Fixture.Make(FixtureKind.Window,2),wall.id,1500,1600,1300,820)
                .PlaceFrame(Fixture.Make(FixtureKind.Door,1),wall.id,4500,1100,2300,0);
            var f=Fixture.Make(FixtureKind.Roof,2);f.x=4800;f.z=0;f.endX=6600;f.endZ=7000;
            p=p.SetFixture(f);
            var walls=p.walls.ToArray();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.64f,.71f,.81f);
            var sun=UnityEngine.Object.FindObjectOfType<Light>();
            sun.transform.rotation=Quaternion.Euler(47,35,0);sun.shadowStrength=.5f;
            var doc=SceneBuilder.New(p);
            var view=EditorWindow.GetWindow<SceneView>();
            var old=view.position;
            view.position=new Rect(40,40,1260,850);
            NaRoomWindow.Open();
            var window=EditorWindow.GetWindow<NaRoomWindow>();
            window.ChangeMode(NaRoomWindow.Mode.Parts);
            view.Focus();
            Vector2 offset=default,pos=default;
            Vector3 desired=default;
            bool calibrate=false;
            NaRoomWindow.GripKind kind=default;
            void Observe(SceneView s)
            {
                if(view!=s) return;
                if(calibrate) offset=new Vector2(180,280)-Event.current.mousePosition;
                if(kind!=default)
                {
                    var g=NaRoomWindow.Grips(doc.plan,f,view.orthographic).Single(t=>t.kind==kind);
                    pos=g.Button+offset;
                }
                else pos=HandleUtility.WorldToGUIPoint(desired)+offset;
            }
            void Send(EventType type,Vector2 pt,bool shift=false)=>view.SendEvent(new Event{type=type,button=0,
                mousePosition=pt,modifiers=shift?EventModifiers.Shift:EventModifiers.None});
            Vector2 Point(Vector3 v)
            {
                desired=v;calibrate=true;Send(EventType.MouseMove,new Vector2(180,280));calibrate=false;return pos;
            }
            void Click(Vector2 pt)
            {
                Send(EventType.MouseMove,pt);Send(EventType.MouseDown,pt);Send(EventType.MouseUp,pt);
            }
            void Pull(NaRoomWindow.GripKind k,float meters,bool both=false,bool cancel=false)
            {
                var g=NaRoomWindow.Grips(doc.plan,f,view.orthographic).Single(t=>t.kind==k);
                var delta=Point(g.anchor+meters*g.axis)-Point(g.anchor);
                kind=k;Point(g.anchor);var from=pos;kind=default;
                var previous=doc.plan;
                Send(EventType.MouseDown,from,both);
                Send(EventType.MouseDrag,from+delta,both);
                Check(previous==doc.plan,"drag committed before release");
                if(k==NaRoomWindow.GripKind.Left && meters>0)
                {
                    FusionCheck.CaptureBar(view,"ModuleRoofDrag");
                    Check(doc.architecture.All(o=>!o.GetComponent<Renderer>().forceRenderingOff),"renderer not restored");
                }
                if(cancel)
                {
                    view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.Escape});
                    Check(previous==doc.plan,"escape failed");
                }
                else Send(EventType.MouseUp,from+delta,both);
                int key=f.id;f=doc.plan.fixtures.Single(t=>t.id==key);
                Debug.Log("NaRoom QA MODULE drag "+k+" "+f.kind+" from="+f.x+" to="+f.endX+" height="+f.height);
            }
            SceneView.duringSceneGui+=Observe;
            try
            {
                f=doc.plan.fixtures.Last();
                Click(Point(new Vector3(5.7f,0,2)));
                window.Frame(false);view.Focus();
                FusionCheck.CaptureBar(view,"ModuleRoofStart");
                Pull(NaRoomWindow.GripKind.Left,2);
                Check(f.x==2800 && f.endX==6600 && f.RidgeAlongZ,"3D left anchored");
                Check(!Resources.FindObjectsOfTypeAll<Mesh>().Any(m=>m.name=="NaRoom preview"),"mesh leaked");
                Pull(NaRoomWindow.GripKind.Height,.4f);
                Check(f.height>1500,"raise ridge");
                window.Frame(true);view.Focus();
                int held=f.x;
                Pull(NaRoomWindow.GripKind.Right,3.2f);
                Check(f.x==held && f.endX==9800 && f.RidgeAlongZ,"right edge held opposite and ridge");
                int oldMax=f.endX;
                Pull(NaRoomWindow.GripKind.Right,.4f,true);
                Check(f.x==held-400 && f.endX==oldMax+400,"symmetry");
                Pull(NaRoomWindow.GripKind.Left,-13);
                Check(f.x==held-400,"cannot invert");
                Pull(NaRoomWindow.GripKind.Near,.6f,false,true);
                Check(f.z==0 && doc.plan.walls.SequenceEqual(walls),"preserve neighbors");
                window.SendEvent(new Event{type=EventType.Layout});
                view.SendEvent(new Event{type=EventType.Layout});
                Undo.PerformUndo();
                Check(doc.plan.fixtures.Last().x==held,"undo entire gesture");
                window.SendEvent(new Event{type=EventType.Layout});
                view.SendEvent(new Event{type=EventType.Layout});
                Undo.PerformRedo();
                Check(doc.plan.fixtures.Last().x==held-400,"redo gesture");
                window.Frame(true);view.Focus();
                f=doc.plan.fixtures.First();
                Click(Point(new Vector3(1.5f,0,0)));
                Pull(NaRoomWindow.GripKind.Right,.5f);
                Check(doc.plan.cuts[0].right==2800 && doc.plan.cuts[0].left==700,"stretch fitted window");
                Pull(NaRoomWindow.GripKind.Slide,.3f);
                Check(doc.plan.cuts[0].right==3100 && doc.plan.cuts[0].left==1000,"slide fitted window");
                Pull(NaRoomWindow.GripKind.Right,1.2f);
                Check(doc.plan.cuts[0].right==3100 && doc.plan.openings.Single().width==1100,"door blocks overlapping window");
                var roof=doc.plan.fixtures.Last();
                var fit=doc.plan.FitRoof(roof);
                Check(fit.fixtures.Last().x==0 && fit.fixtures.Last().endX==10000 && fit.fixtures.Last().RidgeAlongZ,"cover all");
                Check(doc.plan.walls.SequenceEqual(walls),"no wall movement");
                void Action(int button,int total)
                {
                    Point(Vector3.zero);
                    var cell=new Vector2(Mathf.Floor((view.position.width-total*98)*.5f)+button*98+48,
                        view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint-78);
                    Click(cell+offset);
                }
                window.Frame(false);view.Focus();
                Click(Point(new Vector3(6.3f,3.2f,2)));
                Action(0,4);
                Check(doc.plan.fixtures.Last().x==0 && doc.plan.fixtures.Last().endX==10000,"cover button");
                FusionCheck.CaptureBar(view,"ModuleRoofFull");
                var roofObj=doc.architecture.Last();
                Check(roofObj.GetComponent<MeshCollider>().sharedMesh.vertexCount <
                    roofObj.GetComponent<MeshFilter>().sharedMesh.vertexCount,"seams leaked into physics");
                int rich=doc.architecture.Last().GetComponent<MeshFilter>().sharedMesh.vertexCount;
                Action(2,4);
                Check(doc.plan.fixtures.Last().plain && rich>doc.architecture.Last().GetComponent<MeshFilter>().sharedMesh.vertexCount,
                    "remove seams on same roof");
                Action(1,4);
                Check(!doc.plan.fixtures.Last().RidgeAlongZ,"manual ridge");
                Action(2,4);
                Check(!doc.plan.fixtures.Last().plain,"restore seams");
                Debug.Log("NaRoom QA MODULE actions PASS fit, swap surface and ridge");
                var pieces=doc.plan.RemoveFixture(roof.id);
                var column=Fixture.Make(FixtureKind.Column,1);column.x=1800;column.z=2500;
                var beam=Fixture.Make(FixtureKind.Beam);beam.x=4100;beam.z=4900;beam.endX=7300;beam.endZ=4900;
                var stair=Fixture.Make(FixtureKind.Stairs);stair.x=8000;stair.z=1400;stair.endX=8000;stair.endZ=4000;
                var trim=Fixture.Make(FixtureKind.Skirt,1);trim.anchor=pieces.rooms.First().id;
                SceneBuilder.Apply(doc,pieces.SetFixture(column).SetFixture(beam).SetFixture(stair).SetFixture(trim),"QA fixtures");
                NaRoomWindow.Open();window.ChangeMode(NaRoomWindow.Mode.Parts);view.Focus();
                void Select(FixtureKind type,float x,float z)
                {
                    f=doc.plan.fixtures.First(k=>k.kind==type);
                    Click(Point(new Vector3(x,0,z)));
                }
                Select(FixtureKind.Column,1.8f,2.5f);
                Pull(NaRoomWindow.GripKind.Width,.1f);
                Check(f.width==520,"column width");
                Action(1,2);Click(Point(new Vector3(3.5f,0,2.5f)));
                Check(doc.plan.fixtures.Last().width==520 && doc.plan.fixtures.Last().style==1 && doc.plan.fixtures.Last().x==3500,"reuse column preset");
                Select(FixtureKind.Beam,5,4.9f);
                Pull(NaRoomWindow.GripKind.Tail,.4f);
                Check(f.x==3700 && f.endX==7300,"beam end");
                Select(FixtureKind.Stairs,8,2.5f);
                Pull(NaRoomWindow.GripKind.Length,.5f);
                Check(f.endZ==4500 && f.z==1400,"stairs extension");
                window.Frame(false);view.Focus();
                Pull(NaRoomWindow.GripKind.Height,.3f);
                Check(f.height==3100 && f.Steps==18,"steps recalculated");
                window.Frame(true);view.Focus();
                Select(FixtureKind.Door,4.5f,0);
                Pull(NaRoomWindow.GripKind.Left,.2f);
                Check(doc.plan.openings.Single().width==1300,"door grip");
                var segment=doc.plan.Skirting(trim).OrderByDescending(s=>s.b-s.a).First();
                var center=(segment.a+segment.b)*.0005f;
                var lateral=(segment.wall.line+segment.side*90)*.001f;
                Select(FixtureKind.Skirt,segment.wall.vertical?lateral:center,segment.wall.vertical?center:lateral);
                window.Frame(false);view.Focus();
                Pull(NaRoomWindow.GripKind.Height,.4f);
                Check(f.height>105,"skirting grip");
                Check(doc.plan.walls.SequenceEqual(walls),"no neighbouring mutations");
                Debug.Log("NaRoom QA MODULE PASS seven types, copy, orientation, symmetry, cancel, undo, redo, windows, fit");
            }
            finally { SceneView.duringSceneGui-=Observe;view.position=old;window.Close(); }
        }

        public static void Imports()
        {
            foreach(string part in new[]{"Crown","Knob","Corbel","TurnedPost"})
            {
                var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NaRoom/Editor/Modules/"+part+".obj");
                Check(model,"missing "+part);
                var mesh=model.GetComponentInChildren<MeshFilter>().sharedMesh;
                Check(mesh.triangles.Length>0 && mesh.triangles.Length%3==0,"empty module");
                if(part=="Corbel") Check(mesh.bounds.min.x<-.47f && mesh.bounds.max.x<.001f,"OBJ handedness");
                if(part=="TurnedPost") Check(Mathf.Abs(mesh.bounds.max.z-.92f)<.001f,"post height");
                Debug.Log("NaRoom QA MODULE "+part+" "+mesh.bounds+" first="+mesh.vertices[1]+" tris="+mesh.triangles.Length/3);
            }
        }
    }
}
