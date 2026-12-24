using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    public static class ArchitectureCheck
    {
        static void Check(bool ok,string why)
        {
            if(!ok) throw new InvalidOperationException("NaRoom QA ARCH "+why);
        }
        static void CheckObjects(NaRoomDocument doc)
        {
            Check(doc.architecture.Count==doc.plan.fixtures.Count,"ownership count");
            Check(doc.architecture.All(o=>o && o.GetComponent<MeshFilter>().sharedMesh &&
                o.GetComponent<Renderer>().sharedMaterials.All(m=>m)),"render after undo");
            Check(doc.builtColliders.All(c=>c && c.sharedMesh),"collision after undo");
        }
        public static void Run()
        {
            Check(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"),"lab only");
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var doc=SceneBuilder.New(new Layout().Add(0,0,8000,6000));
            var view=EditorWindow.GetWindow<SceneView>();
            var old=view.position;
            var asyncShaders=ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation=false;
            view.position=new Rect(40,40,1250,840);
            NaRoomWindow.Open();
            var window=EditorWindow.GetWindow<NaRoomWindow>();
            window.Frame(true);
            view.Focus();
            Vector2 offset=default,pos=default;
            Vector3 desired=default;
            bool calibrate=false;
            void Observe(SceneView s)
            {
                if(view!=s) return;
                if(calibrate) offset=new Vector2(180,280)-Event.current.mousePosition;
                pos=HandleUtility.WorldToGUIPoint(desired)+offset;
            }
            void Send(EventType kind,Vector2 pt)=>view.SendEvent(new Event{type=kind,button=0,mousePosition=pt});
            Vector2 Point(float x,float z,float y=0)
            {
                desired=new Vector3(x,y,z);calibrate=true;Send(EventType.MouseMove,new Vector2(180,280));calibrate=false;return pos;
            }
            void Click(Vector2 pt)
            {
                Send(EventType.MouseMove,pt);Send(EventType.MouseDown,pt);Send(EventType.MouseUp,pt);
            }
            void UI(int column,int row=0,int count=8)=>Click(NaRoomWindow.PartCell(view.position.width,row,column,count).center+offset);
            void Drag(float x,float z,float ex,float ez)
            {
                var a=Point(x,z);var b=Point(ex,ez);
                Send(EventType.MouseDown,a);Send(EventType.MouseDrag,b);Send(EventType.MouseUp,b);
            }
            void History(bool redo)
            {
                window.SendEvent(new Event{type=EventType.Layout});
                view.SendEvent(new Event{type=EventType.Layout});
                if(redo) Undo.PerformRedo();else Undo.PerformUndo();
                CheckObjects(doc);
            }
            void Tool()
            {
                Point(0,0);
                var bar=new NaRoomWindow.Bar(view.position.width,view.orthographic,false);
                Click(bar.Cell(Array.IndexOf(bar.tools,10)).center+offset);
            }
            SceneView.duringSceneGui+=Observe;
            try
            {
                Tool();
                UI(1);Click(Point(2,0));
                Check(doc.plan.openings.Count==1 && doc.plan.fixtures.Count==1,"door by click");
                UI(2);UI(2,1,4);Click(Point(5,0));
                Check(doc.plan.cuts.Count==1 && doc.plan.fixtures.Count==2 && doc.plan.fixtures.Last().rows==2,"grid window by click");
                UI(3,1,4);
                Check(doc.plan.cuts.Single().bottom==0,"window extends to floor");
                History(false);
                Check(doc.plan.cuts.Single().bottom==900,"restore sill");
                UI(3);Click(Point(3,2));Check(doc.plan.fixtures.Count==3,"skirting");
                UI(6);UI(1,1,3);Click(Point(1,1));UI(6);Click(Point(5,1));
                Check(doc.plan.fixtures.Count==5 && doc.plan.fixtures[3].style==1,"column placement");
                UI(7);Drag(1.1f,1,4.9f,1);
                Check(doc.plan.fixtures.Last().kind==FixtureKind.Beam && doc.plan.fixtures.Last().Run==4000,"beam snap");
                UI(4);UI(1,1,4);Drag(1.5f,2,1.5f,4);
                Check(doc.plan.fixtures.Last().kind==FixtureKind.Stairs && doc.plan.fixtures.Last().style==1,"L stair");
                UI(5);UI(3,1,5);Click(Point(3,3));
                Check(doc.plan.fixtures.Count==8 && doc.plan.fixtures.Last().kind==FixtureKind.Roof &&
                    doc.plan.fixtures.Last().style==3 && doc.plan.fixtures.Last().endX==8000,"roof fit");
                History(false);
                Check(doc.plan.fixtures.Count==7,"undo roof");
                History(true);
                Check(doc.plan.fixtures.Count==8,"redo roof");
                UI(0);Click(Point(3,3));
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.Delete});
                Check(doc.plan.fixtures.Count==7,"pick and delete");
                UI(0);Drag(1,1,1.4f,1);
                Check(doc.plan.fixtures[3].x==1400,"column movement "+doc.plan.fixtures[3].x);
                CheckObjects(doc);
                Debug.Log("NaRoom QA ARCH INPUT PASS all seven tools, style, snap, fit, undo/redo, delete, movement");
                UI(6);
                foreach(float cx in new[]{3f,5f})
                {
                    var pt=Point(cx,4);
                    foreach(var kind in new[]{EventType.MouseDown,EventType.MouseUp})
                        view.SendEvent(new Event {type=kind,button=0,mousePosition=pt,modifiers=EventModifiers.Shift});
                }
                Check(doc.plan.fixtures.Count==9 && doc.plan.fixtures.Last().kind==FixtureKind.Column,"repeat placement");
                window.Frame(false);view.Focus();
                view.LookAtDirect(new Vector3(4,1.4f,0),Quaternion.Euler(14,0,0),4);
                UI(2);Click(Point(7,0,1.4f));
                Check(doc.plan.cuts.Count==2 && doc.plan.fixtures.Count==10,"3D click to cut and fit");
                UI(2);UI(0,1,4);Click(Point(5,0,1.4f));
                Check(doc.plan.cuts.Count==2 && doc.plan.fixtures[1].style==0,"3D refit through opening");
                view.LookAtDirect(new Vector3(3,1.6f,1),Quaternion.Euler(21,-14,0),4.8f);
                UI(7);
                var from=Point(1.4f,1,2.72f);var to=Point(5,1,2.72f);
                Send(EventType.MouseDown,from);Send(EventType.MouseDrag,to);Send(EventType.MouseUp,to);
                Check(doc.plan.fixtures.Last().kind==FixtureKind.Beam && doc.plan.fixtures.Last().Run==3600,"3D beam from column tops");
                Debug.Log("NaRoom QA ARCH 3D PASS repeat placement, click wall, refit existing window, snap beam to column tops");
                EditorSceneManager.OpenScene(ArchitectureDemo.House);
                doc=SceneBuilder.Active();CheckObjects(doc);
                NaRoomWindow.Open(); window.Frame(true);
                window.ChangeMode(NaRoomWindow.Mode.Parts);
                FusionCheck.CaptureBar(view,"ArchitecturePlan");
                window.Frame(false);view.Focus();
                FusionCheck.CaptureBar(view,"ArchitectureStart");
                var roofIndex=doc.plan.fixtures.FindIndex(f=>f.kind==FixtureKind.Roof);
                var roofObject=doc.architecture[roofIndex];
                var roofToggle=NaRoomWindow.PartCell(view.position.width,0,7,8).center+offset+new Vector2(84,0);
                Click(roofToggle);
                Check(SceneVisibilityManager.instance.IsHidden(roofObject),"hide roof");
                Click(roofToggle);
                Check(!SceneVisibilityManager.instance.IsHidden(roofObject),"restore roof");
                var shared=doc.plan.walls.Single(w=>w.Shared);
                SceneBuilder.Apply(doc,doc.plan.Push(shared.id,300),"QA push opening");
                CheckObjects(doc);
                var frame=doc.plan.fixtures.FindIndex(k=>k.kind==FixtureKind.Door &&
                    doc.plan.openings.Any(d=>d.id==k.anchor && d.wall==shared.id));
                var bounds=doc.architecture[frame].GetComponent<Renderer>().bounds;
                Check(bounds.min.x>6.12f && bounds.min.x<6.25f,"frame followed wall "+bounds);
                History(false);History(true);
                CheckWalkDoor(doc);
                EditorSceneManager.OpenScene(ArchitectureDemo.Gallery);
                doc=SceneBuilder.Active();CheckObjects(doc);
                NaRoomWindow.Open(); window.Frame(false);
                view.Focus();
                view.LookAtDirect(new Vector3(.6f,1.4f,-3.5f),Quaternion.Euler(49,-31,0),5.6f);
                Tool();UI(0);
                var index=doc.plan.fixtures.FindIndex(f=>f.kind==FixtureKind.Stairs && f.style==2);
                Check(index>=0,"gallery U stairs");
                Click(Point(1.9f,-4.9f));
                FusionCheck.CaptureBar(view,"ArchitectureUI");
                foreach(var f in doc.plan.fixtures.Where(f=>f.kind==FixtureKind.Stairs)) WalkStair(f);
                Debug.Log("NaRoom QA ARCH CHECK PASS");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation=asyncShaders;
                SceneView.duringSceneGui-=Observe;
                view.position=old;
                window.Close();
            }
        }

        internal static CharacterController Walker(Vector3 pos)
        {
            var go=new GameObject("Walk test");
            go.transform.position=pos;
            var body=go.AddComponent<CharacterController>();
            body.height=1.76f;body.radius=.22f;body.center=Vector3.up*.88f;
            body.skinWidth=.02f;body.stepOffset=.12f;body.slopeLimit=46;
            Physics.SyncTransforms();
            return body;
        }

        static void CheckWalkDoor(NaRoomDocument doc)
        {
            var cc=Walker(new Vector3(5.15f,.03f,3.4f));
            try
            {
                for(int i=0;i<60;i++) cc.Move(new Vector3(.04f,-.01f,0));
                Check(cc.transform.position.x>7.2f,"fitted doorway blocked "+cc.transform.position);
                Check(Physics.Raycast(new Vector3(1.45f,1.1f,-.45f),Vector3.forward,.8f),"glass missing collision");
                Debug.Log("NaRoom QA ARCH DOOR PASS moved wall, walk through, glass collision");
            }
            finally {Object.DestroyImmediate(cc.gameObject);}
        }
        internal static void WalkStair(Fixture f)
        {
            Vector3 start=new Vector3(f.x*.001f,0,f.z*.001f);
            Vector3 end=new Vector3(f.endX*.001f,0,f.endZ*.001f);
            bool spiral=f.style==3;
            var player=new GameObject("Stair walk test").AddComponent<NaRoomWalker>();
            player.Setup(new Layout(),default);
            var cc=player.GetComponent<CharacterController>();
            cc.transform.position=start+Vector3.up*.08f+(spiral?Vector3.right*.93f:Vector3.zero);
            Physics.SyncTransforms();
            void Go(Vector3 pt)
            {
                for(int i=0;i<440;i++)
                {
                    Vector3 r=pt-cc.transform.position;r.y=0;
                    if(r.magnitude<.03f) return;
                    var move=cc.transform.InverseTransformDirection(r.normalized);
                    player.Step(move.x,move.z,.0175f);
                }
                throw new InvalidOperationException("NaRoom QA ARCH stair stuck "+f.style+" "+cc.transform.position+" -> "+pt);
            }
            try
            {
                if(!spiral)
                {
                    Go(end-Vector3.forward*.06f);
                    if(f.style==1 || f.style==2)
                    {
                        Go(end+Vector3.forward*.625f);
                        if(f.style==1) Go(end+Vector3.forward*.625f+Vector3.right*2.85f);
                        else
                        {
                            Go(end+Vector3.forward*.625f+Vector3.right*1.37f);
                            Go(start+Vector3.right*1.37f+Vector3.forward*.065f);
                        }
                    }
                }
                else for(int i=1;i<96;i++)
                {
                    float theta=i*2*Mathf.PI/96;
                    Go(start+new Vector3(Mathf.Cos(theta),0,-Mathf.Sin(theta))*.93f);
                }
                float h=cc.transform.position.y;
                Debug.Log("NaRoom QA ARCH STEP "+f.style+" climb "+h);
                Check(h>2.56f && h<3.06f,"stair "+f.style+" climb ended at "+cc.transform.position);
                if(spiral) for(int i=94;i>=0;i--)
                {
                    float theta=i*2*Mathf.PI/96;
                    Go(start+new Vector3(Mathf.Cos(theta),0,-Mathf.Sin(theta))*.93f);
                }
                else
                {
                    if(f.style!=0)
                    {
                        if(f.style==2) Go(end+Vector3.forward*.625f+Vector3.right*1.37f);
                        Go(end+Vector3.forward*.625f);
                    }
                    Go(start+Vector3.forward*.05f);
                }
                float back=cc.transform.position.y;
                Debug.Log("NaRoom QA ARCH STEP "+f.style+" descent "+back);
                Check(back>-.15f && back<.24f,"stair descent");
            }
            finally {Object.DestroyImmediate(cc.gameObject);}
        }
    }
}
