using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static class BrushCheck
    {
        static void Check(bool ok,string msg)
        {
            if(!ok) throw new InvalidOperationException("NaRoom QA BRUSH "+msg);
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var doc=SceneBuilder.New(new Layout());
            var originalRoot=doc.output;
            var view=EditorWindow.GetWindow<SceneView>();
            var old=view.position;view.position=new Rect(40,40,1220,824);
            NaRoomWindow.Open();
            var win=EditorWindow.GetWindow<NaRoomWindow>();
            win.ChangeMode(NaRoomWindow.Mode.Box);
            win.Frame(false);view.Focus();
            view.LookAtDirect(new Vector3(2.6f,.64f,2),Quaternion.Euler(28,-22,0),4.65f);
            Vector3 desired=default;
            Vector2 pos=default,offset=default;
            bool calibrate=false;
            void Observer(SceneView v)
            {
                if(v!=view) return;
                if(calibrate) offset=new Vector2(200,242)-Event.current.mousePosition;
                pos=HandleUtility.WorldToGUIPoint(desired)+offset;
            }
            void Send(EventType t,Vector2 pt,bool shift=false,int button=0)=>
                view.SendEvent(new Event{type=t,mousePosition=pt,button=button,shift=shift});
            Vector2 Point(Vector3 v)
            {
                desired=v;calibrate=true;Send(EventType.MouseMove,new Vector2(200,242));calibrate=false;
                return pos;
            }
            void Click(Vector2 at)
            {
                Send(EventType.MouseMove,at);Send(EventType.MouseDown,at);Send(EventType.MouseUp,at);
            }
            void Choose(int i,int n=4)=>Click(NaRoomWindow.BoxCell(view.position.width,i,n).center+offset);
            void Drag(Vector3 a,Vector3 b,bool shift=false)
            {
                var from=Point(a);var to=Point(b);
                Send(EventType.MouseDown,from,shift);Send(EventType.MouseDrag,to,shift);Send(EventType.MouseUp,to,shift);
            }
            void Flush()
            {
                win.SendEvent(new Event{type=EventType.Layout});view.SendEvent(new Event{type=EventType.Layout});
            }
            SceneView.duringSceneGui+=Observer;
            try
            {
                FusionCheck.CaptureBar(view,"BrushStart");
                Debug.Log("NaRoom QA BRUSH from "+Point(new Vector3(.3f,0,1.6f))+" to "+Point(new Vector3(4.3f,0,3.2f))+" offset "+offset);
                Drag(new Vector3(.3f,0,1.6f),new Vector3(4.3f,0,3.2f));
                var end=Point(new Vector3(4.3f,.8f,3.2f));
                Click(end);
                FusionCheck.CaptureBar(view,"BrushFree");
                Check(doc.plan.solids.Count==1 && doc.plan.solids.First().y1==1800,"free rectangle then height count="+doc.plan.solids.Count+
                    " actual="+doc.plan.solids.FirstOrDefault().y1+" end="+end);
                Drag(new Vector3(2,1.8f,2.4f),new Vector3(2,2.2f,2.4f));
                Check(doc.plan.solids.First().y1==2200,"pull without switching");
                Choose(1);
                Drag(new Vector3(.9f,.8f,1.6f),new Vector3(3.6f,1.3f,1.6f));
                // The last confirmed height is 1.8 m. Move inwards by 1.3 m.
                end=Point(new Vector3(3.6f,1.3f,2.9f));
                Click(end);
                Check(doc.plan.solids.Count==2,"side patch count "+doc.plan.solids.Count);
                var patch=doc.plan.solids.Last();
                Debug.Log("NaRoom QA BRUSH patch "+patch.x0+","+patch.y0+","+patch.z0+" -> "+patch.x1+","+patch.y1+","+patch.z1);
                Check(patch.z0==1100 && patch.z1==1600 && patch.x0==900 && patch.x1==3600 &&
                    patch.y0==800 && patch.y1==1300,"side patch extents");
                Choose(3); // repeat depth
                Drag(new Vector3(.9f,1.57f,1.6f),new Vector3(3.6f,1.8f,1.6f));
                Check(doc.plan.solids.Count==3 && doc.plan.solids.Last().z0==1100,"locked depth");
                FusionCheck.CaptureBar(view,"BrushPatch");
                Choose(2);
                Choose(4,7); // 50 cm
                var start=Point(new Vector3(.52f,2.2f,2.3f));var finish=Point(new Vector3(4.06f,2.2f,2.3f));
                Send(EventType.MouseDown,start);Send(EventType.MouseDrag,finish);
                Check(doc.plan.solids.Count==3,"stroke committed too early");
                FusionCheck.CaptureBar(view,"BrushStroke");
                Send(EventType.MouseUp,finish);
                Check(doc.plan.solids.Count==11 && doc.plan.solids.Last().x1==4300,"interpolated line "+doc.plan.solids.Count);
                Flush();Undo.PerformUndo();
                Check(doc.plan.solids.Count==3,"whole stroke undo");
                Flush();Undo.PerformRedo();
                Check(doc.plan.solids.Count==11,"whole stroke redo "+doc.plan.solids.Count+" objects "+doc.output.transform.childCount);
                var top=new Vector3(.52f,2.7f,2.3f);
                Click(Point(top));
                Check(doc.plan.solids.Count==12 && doc.plan.solids.Last().y1==3200,"stack click");
                var side=new Vector3(.57f,2.43f,2.1f);
                Click(Point(side));
                Check(doc.plan.solids.Count==13 && doc.plan.solids.Last().z0==1600,"place on side");
                FusionCheck.CaptureBar(view,"BrushPlaced");
                var erased=Point(new Vector3(.57f,2.43f,1.6f));
                Send(EventType.MouseDown,erased,true);Send(EventType.MouseUp,erased,true);
                Check(doc.plan.solids.Count==12 && doc.plan.solids.Last().y1==3200,"erase single painted cell");
                Flush();Undo.PerformUndo();
                Check(doc.plan.solids.Count==13 && doc.plan.solids.Last().painted,"undo erasure");
                start=Point(new Vector3(1.05f,2.7f,2.3f));finish=Point(new Vector3(3.95f,2.7f,2.3f));
                Send(EventType.MouseDown,start);Send(EventType.MouseDrag,finish);
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.Escape});
                Send(EventType.MouseUp,finish);
                Check(doc.plan.solids.Count==13,"cancel stroke");
                Choose(0,7);
                Drag(new Vector3(4.3f,.52f,2.6f),new Vector3(4.9f,.52f,2.6f),true);
                Check(doc.plan.solids.Count==14 && doc.plan.solids.Last().x1==4900,"shift creates another solid");
                Check(doc.output==originalRoot && doc.owned.Count==14 && doc.owned.All(g=>g && g.transform.parent==originalRoot.transform),
                    "incremental undo hierarchy");
                Click(Point(new Vector3(2,.36f,1.6f)));
                FusionCheck.CaptureBar(view,"BrushConvert");
                Click(NaRoomWindow.RoomFromBoxButton(view.position.width).center+offset);
                Check(doc.plan.rooms.Count==1 && doc.plan.solids.Count==13 && doc.plan.rooms.Single().x0==300,
                    "convert selected box to room");
                Flush();Undo.PerformUndo();
                Check(doc.plan.rooms.Count==0 && doc.plan.solids.Count==14 && doc.output==originalRoot,"conversion undo");
                Flush();Undo.PerformRedo();
                Check(doc.plan.rooms.Count==1 && doc.plan.solids.Count==13,"conversion redo");
                // Exercise the transition from an empty drawing to finished walls and a roof.
                SceneBuilder.Apply(doc,new Layout(),"空图");
                NaRoomWindow.Open();win.ChangeMode(NaRoomWindow.Mode.Box);win.Frame(false);view.Focus();
                view.LookAtDirect(new Vector3(3,1.6f,2),Quaternion.Euler(23,-24,0),6.1f);
                Choose(0);
                Drag(new Vector3(0,0,0),new Vector3(6,0,4));
                Check(doc.plan.solids.Count==1 && doc.plan.solids.Single().y1==500,"repeat on blank ground");
                Click(NaRoomWindow.RoomFromBoxButton(view.position.width).center+offset);
                Check(doc.plan.rooms.Count==1 && doc.plan.walls.Count==4,"convert immediately after drawing");
                win.ChangeMode(NaRoomWindow.Mode.Box);
                Choose(1);
                Drag(new Vector3(.87f,.7f,-.08f),new Vector3(2.1f,.9f,-.08f));
                var sill=doc.plan.solids.Single();
                Check(sill.z1==-80 && sill.z0==-580 && sill.y0==700,"patch on actual wall");
                win.ChangeMode(NaRoomWindow.Mode.Parts);
                void Tool(int slot)=>Click(NaRoomWindow.PartCell(view.position.width,0,slot,8).center+offset);
                Tool(1);
                Click(NaRoomWindow.CraftCell(2).center+offset);
                Click(Point(new Vector3(3,1.2f,-.08f)));
                Check(doc.plan.openings.Count==1 && doc.plan.fixtures[0].craft==Craft.Kyoto,"add door after conversion");
                Tool(5);
                win.SetRoofScope(1); // Exercise explicit per-room placement in both panels.
                Click(Point(new Vector3(3,0,2)));
                Click(Point(new Vector3(3,0,2))); // Select the fitted roof without stacking a copy.
                var roof=doc.plan.fixtures.Last();
                Check(roof.kind==FixtureKind.Roof && roof.roofScope==doc.plan.rooms[0].id &&
                    roof.craft==Craft.Kyoto && roof.style==3,"click fit with previous family");
                var full=new Vector2(Mathf.Floor((view.position.width-4*98)*.5f)+48,
                    view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint-78);
                Click(full+offset+Vector2.right*98);
                Check(doc.plan.fixtures.Last().reverse!=roof.reverse && doc.plan.fixtures.Last().roofScope>0,
                    "rotate preserves fit");
                Click(full+offset+Vector2.right*98);
                Click(full+offset);
                Check(doc.plan.fixtures.Last().roofScope<0,"whole house button");
                FusionCheck.CaptureBar(view,"BrushHouse");
                var hide=NaRoomWindow.PartCell(view.position.width,0,7,8);
                hide.x+=hide.width+8;hide.width=82;
                var visibility=SceneVisibilityManager.instance;
                Click(hide.center+offset);
                Check(visibility.IsHidden(doc.architecture.Last()) &&
                    visibility.IsHidden(doc.roofDistant.Single().gameObject),"hide both roof levels");
                Click(hide.center+offset);
                Check(!visibility.IsHidden(doc.architecture.Last()) &&
                    !visibility.IsHidden(doc.roofDistant.Single().gameObject),"show both roof levels");
                Debug.Log("NaRoom QA BRUSH PASS draw pull local face repeat stroke undo redo click stack erase cancel shift convert wall door roof");
            }
            finally {SceneView.duringSceneGui-=Observer;view.position=old;win.Close();}
        }
    }
}
