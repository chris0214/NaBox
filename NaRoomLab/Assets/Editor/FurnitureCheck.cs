using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Mode=NaRoom.NaRoomWindow.Mode;

namespace NaRoom
{
    public static class FurnitureCheck
    {
        static void Assert(bool value,string reason)
        {
            if(!value) throw new InvalidOperationException("Furniture QA "+reason);
        }
        static void CheckPlacement()
        {
            var plan=new Layout().Add(0,0,6000,5000);
            var blocks=Block.Build(plan).ToArray();
            Furnishing F(string id,int x,int z,int angle=0,int y=0) =>
                FurnitureCard.Get(id).Pieces().First().Placed(x,y,z,angle,1000);
            Furnishing Snap(int x,int z,int a,int dx,int dz,bool magnet,bool sweep)
            {
                var set=new[]{F("chabudai",x,z,a)};
                FurniturePlacement.Fit(set,blocks,magnet,sweep,ref dx,ref dz);
                return set[0];
            }
            var corner=Snap(800,500,0,0,0,true,false);
            Assert(corner.x==724 && corner.z==444,"corner "+corner.x+"/"+corner.z);
            var loose=Snap(800,500,0,0,0,false,false);
            Assert(loose.x==800 && loose.z==500,"no magnet");
            var turn=Snap(500,1700,33,0,0,true,false);
            Assert(Mathf.Abs(FurnitureCard.BoundsOf(turn).min.x-.084f)<.0011f,"rotated wall snap");
            var fast=Snap(2900,2000,0,-8900,750,false,true);
            Assert(fast.x==724 && fast.z==2750,"swept slide");
            var gate=new[]{new Block(Part.Wall,1,0,0,0,160,2800,5000),
                new Block(Part.Wall,2,950,0,0,1110,2800,5000)};
            int zero=0,offset=0;
            bool blocked=false;
            try{FurniturePlacement.Fit(new[]{F("chabudai",520,2500)},gate,true,false,ref zero,ref offset);}
            catch(LayoutError){blocked=true;}
            Assert(blocked,"narrow room");
            var tea=plan.Furnish(new[]{F("chabudai",2000,2400),F("tea",2300,2400,0,332),
                F("tea",1800,2400,0,332),F("silk",2000,2400),F("tea",3500,2400,0,332)});
            var table=tea.decor[0];table.yaw=90;table.scale=1500;table.x+=200;table.y+=125;
            var follow=FurniturePlacement.Follow(tea,table);
            Assert(follow.Length==3 && follow[1].x==2200 && follow[1].z==1950 && Math.Abs(follow[1].y-623)<=1 &&
                follow[1].yaw==90 && follow[1].scale==1000,"turn and resize table "+string.Join(";",follow.Select(a=>$"{a.model} x{a.x} z{a.z} y{a.y} yaw{a.yaw} s{a.scale}")));
            Assert(FurniturePlacement.IncludingTops(tea,new[]{table.id,tea.decor[1].id}).Count==3,"include once");
            Debug.Log("NaRoom ART placement PASS corner, rotation, shift, swept slide, narrow room, two tabletop props");
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            CheckPlacement();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            ShaderUtil.allowAsyncCompilation=false;
            var view=EditorWindow.GetWindow<SceneView>();
            var prior=view.position;
            view.position=new Rect(15,20,1280,820);
            FurnitureDemo.Open();
            var win=EditorWindow.GetWindow<NaRoomWindow>();
            win.position=new Rect(56,64,364,930);
            FusionCheck.CaptureBar(win,"FurnitureUI");
            view.Focus();
            // Initialise lighting in batch mode before the first scene-view repaint.
            FurnitureDemo.Photo(Camera.main,"GameView");
            FusionCheck.CaptureBar(view,"FurnitureFirstPaint");
            view.SendEvent(new Event{type=EventType.MouseMove,mousePosition=new Vector2(27,164)});
            FusionCheck.CaptureBar(view,"FurnitureView");
            var doc=SceneBuilder.Active();
            Assert(doc.plan.decor.Count==31,"showroom");
            Assert(doc.ceilings.All(o=>SceneVisibilityManager.instance.IsHidden(o)),"editor ceiling");
            Debug.Log("NaRoom ART showroom view "+view.cameraMode.name+" / "+view.cameraMode.drawMode);
            var location=NaRoomWindow.SpawnPoint(doc);
            Debug.Log("NaRoom ART gallery start "+location.x0+" "+location.z0);
            string groupFile=AssetDatabase.GenerateUniqueAssetPath("Assets/QAStudy.asset");
            string test=AssetDatabase.GenerateUniqueAssetPath("Assets/QAHome.unity");
            bool calibrate=false;Vector2 pos=default,offset=default;Vector3 world=default;
            void Observe(SceneView v)
            {
                if(v!=view) return;
                if(calibrate) offset=new Vector2(167,237)-Event.current.mousePosition;
                pos=HandleUtility.WorldToGUIPoint(world)+offset;
            }
            void Send(EventType t,Vector2 pt,bool ctrl=false)=>view.SendEvent(new Event{
                type=t,mousePosition=pt,button=0,control=ctrl});
            Vector2 Point(Vector3 at)
            {
                world=at;calibrate=true;Send(EventType.MouseMove,new Vector2(167,237));calibrate=false;return pos;
            }
            void Click(Vector2 p)
            {
                Send(EventType.MouseMove,p);Send(EventType.MouseDown,p);Send(EventType.MouseUp,p);
            }
            void Drag(Vector3 start,Vector3 end)
            {
                var a=Point(start);var b=Point(end);
                Send(EventType.MouseMove,a);Send(EventType.MouseDown,a);Send(EventType.MouseDrag,b);Send(EventType.MouseUp,b);
            }
            SceneView.duringSceneGui+=Observe;
            try
            {
                // A furnished single-storey scene should get an unfurnished copy.
                var oldSofa=doc.plan.decor.Single(a=>a.model=="sofa");
                var swapped=oldSofa;swapped.model="sofa_02";
                win.SaveItem(swapped);
                var newSofa=doc.plan.decor.Single(a=>a.id==oldSofa.id);
                Assert(newSofa.model=="sofa_02" && newSofa.x==oldSofa.x && newSofa.z==oldSofa.z &&
                    newSofa.yaw==oldSofa.yaw && doc.plan.decor.Count==31,"replace sofa in place");
                win.decorId=swapped.id;
                FusionCheck.CaptureBar(win,"SwapSofa");
                Debug.Log("NaRoom ART seat swap PASS");
                Assert(win.studio,"furniture opens in Studio");
                Point(Vector3.zero);
                Click(NaRoomWindow.AddStoreyButton.center+offset);
                Assert(doc.above && SceneBuilder.Active()==doc.above,"+ second floor");
                Assert(doc.above.plan.decor.Count==0 && doc.plan.decor.Count==31 &&
                    doc.above.plan.rooms.Count==doc.plan.rooms.Count,"furniture stays downstairs");
                FusionCheck.CaptureBar(view,"NewFloor");
                Debug.Log("NaRoom ART add level from furnished home PASS");
                EditorSceneManager.OpenScene("Assets/NaRoomDuplex.unity");
                doc=SceneBuilder.Active();
                Assert(doc && doc.above,"stored duplex");
                // Update only in this scratch scene. The old saved file is never overwritten.
                var door=doc.plan.fixtures.Single(f=>f.kind==FixtureKind.Door);
                var opening=doc.plan.PortalAt(door.anchor);
                var camera=Camera.main;
                camera.transform.position=new Vector3(3.92f,1.03f,-1.33f);
                camera.transform.LookAt(new Vector3(4.60f,.92f,.02f));camera.fieldOfView=62;
                var second=doc.above;
                FurnitureDemo.Photo(camera,"JambBefore");
                SceneBuilder.Apply(doc,doc.plan,"更新门框");
                FurnitureDemo.Photo(camera,"JambAfter");
                int index=doc.plan.fixtures.FindIndex(f=>f.id==door.id);
                var leaf=doc.architecture[index].GetComponent<MeshFilter>().sharedMesh;
                // This detailed surround uses a continuous return on both jambs.
                // Check the 3 mm reveal from floor to head, beyond both wall faces.
                var vertices=leaf.vertices;
                foreach(int side in new[]{-1,1})
                foreach(int face in new[]{-1,1})
                foreach(float y in new[]{opening.bottom*.001f,opening.top*.001f-.003f})
                {
                    float x=(side<0?opening.left:opening.right)*.001f-side*.003f;
                    Assert(vertices.Any(v=>Mathf.Abs(v.x-x)<.0001f && Mathf.Abs(v.y-y)<.0001f &&
                        face*(v.z-opening.line*.001f)>opening.thickness*.0005f),"door reveal "+side+"/"+face+" y="+y);
                }
                var actor=new GameObject("door test").AddComponent<NaRoomWalker>();
                actor.Setup(doc.plan,doc.plan.rooms[0]);actor.transform.position=new Vector3(3.65f,.04f,-.85f);
                actor.transform.rotation=Quaternion.identity;
                Physics.SyncTransforms();
                for(int t=0;t<60;t++) actor.Step(0,1,1f/60);
                Assert(actor.transform.position.z>.94f,"jamb collision");
                UnityEngine.Object.DestroyImmediate(actor.gameObject);
                Debug.Log("NaRoom ART door reveal and passage PASS");
                camera.transform.position=new Vector3(19,12,-16);
                NaRoomWindow.Open();DuplexDemo.FrameInterior(win);view.Focus();
                FusionCheck.CaptureBar(view,"FloorSwitch");
                var bar=new NaRoomWindow.Bar(view.position.width,false,false);
                Point(Vector3.zero);
                Click(new Vector2(bar.bounds.x+68,bar.bounds.yMax+23)+offset);
                Assert(SceneBuilder.Active()==second,"2F toolbar");
                Assert(SceneVisibilityManager.instance.IsHidden(doc.output) &&
                    !SceneVisibilityManager.instance.IsHidden(second.output),"isolate 2F");
                var roof=second.architecture[second.plan.fixtures.FindIndex(m=>m.kind==FixtureKind.Roof)];
                Assert(SceneVisibilityManager.instance.IsHidden(roof),"roof blocks 2F");
                FusionCheck.CaptureBar(view,"FloorUpper");
                Click(new Vector2(bar.bounds.x+118,bar.bounds.yMax+23)+offset);
                Assert(!SceneVisibilityManager.instance.IsHidden(roof),"restore roof");
                FusionCheck.CaptureBar(view,"FloorWhole");
                Assert(!SceneVisibilityManager.instance.IsHidden(doc.output),"whole building");
                Debug.Log("NaRoom ART level buttons PASS");
                Click(new Vector2(bar.bounds.x+68,bar.bounds.yMax+23)+offset);
                win.ChangeMode(Mode.Furniture);win.Frame(true);
                win.SetBrush(FurnitureCard.Get("chabudai"));
                var oldRoot=second.output;var existing=second.owned[1];
                var firstTable=Point(new Vector3(9,3,2));
                Send(EventType.MouseMove,firstTable);
                view.SendEvent(new Event{type=EventType.MouseDown,mousePosition=firstTable,button=0,shift=true});
                Send(EventType.MouseUp,firstTable);
                Assert(second.plan.decor.Count==1 && doc.plan.decor.Count==0,"placement");
                Assert(second.output==oldRoot && second.owned[1]==existing,"reused room");
                var pos3=Point(new Vector3(9,3,2));
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.R,mousePosition=pos3});
                Click(Point(new Vector3(9,3,5)));
                Assert(second.plan.decor.Count==2 && second.plan.decor.Last().yaw==90 && win.decorId==second.plan.decor.Last().id,"rotate stamp and finish placement");
                win.SetBrush(FurnitureCard.Get("tea"));
                Click(Point(new Vector3(9,3,2)));
                Assert(second.plan.decor.Last().y==332,"table support y="+second.plan.decor.Last().y);
                var f=second.plan.decor[0];var a=second.plan.decor.Last();
                var module=FurnitureCard.SaveGroup(groupFile,"小茶席",new[]{f,a});
                Assert(module.Group && module.picture && module.contents[1].y==332,"group card");
                win.SetBrush(module);
                Click(Point(new Vector3(6,3,1)));
                Assert(second.plan.decor.Count==5,"place grouping");
                win.SendEvent(new Event{type=EventType.Layout});view.SendEvent(new Event{type=EventType.Layout});
                Undo.FlushUndoRecordObjects();Undo.PerformUndo();
                Assert(second.plan.decor.Count==3 && second.output==oldRoot,"group undo");
                win.SendEvent(new Event{type=EventType.Layout});view.SendEvent(new Event{type=EventType.Layout});
                Undo.PerformRedo();Assert(second.plan.decor.Count==5,"group redo");
                win.ChangeMode(Mode.Smart);
                Drag(new Vector3(9,3,5),new Vector3(8.5f,3,4));
                var moved=second.plan.decor.Single(v=>v.yaw==90);
                Assert(moved.x==8500 && moved.z==4000,"drag "+moved.x+" "+moved.z);
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.D,control=true});
                Assert(second.plan.decor.Count==6,"Ctrl+D");
                Assert(second.owned.Count(g=>g.GetComponent<MeshFilter>().sharedMesh==moduleMesh())==4,"shared mesh");
                Mesh moduleMesh()=>FurnitureCard.Get("chabudai").mesh;
                SceneBuilder.Apply(second,second.plan,"full rebuild");
                Assert(second.owned.Count(g=>g.GetComponent<MeshFilter>().sharedMesh==moduleMesh())==4,"full rebuild");
                Assert(EditorSceneManager.SaveScene(doc.gameObject.scene,test),"save copy");
                EditorSceneManager.OpenScene(test);
                var saved=SceneBuilder.Active();
                Assert(saved.above.plan.decor.Count==6 && saved.plan.decor.Count==0,"reload");
                Assert(saved.above.owned.Count(g=>g.GetComponent<MeshFilter>().sharedMesh==moduleMesh())==4,"persist shared mesh");
                Debug.Log("NaRoom ART PASS place rotate table snap group undo redo drag duplicate 2F rebuild save");
                SceneBuilder.SelectLevel(saved.above);win.SwitchLevel(saved.above);
                view.Focus();
                var level=saved.above;
                var top=level.plan.decor.First(m=>m.model=="tea");
                Drag(new Vector3(9.44f,3,2),new Vector3(8.94f,3,2.5f));
                var movedTea=level.plan.decor.Single(m=>m.id==top.id);
                Assert(movedTea.x==8500 && movedTea.z==2500 && movedTea.y==332,
                    "table drag after reload "+movedTea.x+"/"+movedTea.z);
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.R,mousePosition=Point(new Vector3(8.5f,3,2.5f))});
                Assert(level.plan.decor.Single(m=>m.id==top.id).yaw==90,"rotate carried item");
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.D,control=true});
                Assert(level.plan.decor.Count==8 && level.plan.decor.Count(m=>m.model=="tea")==3,"duplicate tray and table");
                win.SendEvent(new Event{type=EventType.Layout});view.SendEvent(new Event{type=EventType.Layout});
                Undo.FlushUndoRecordObjects();Undo.PerformUndo();
                Assert(level.plan.decor.Count==6,"undo tray and table");
                Debug.Log("NaRoom ART carry PASS reload, drag, rotate, Ctrl+D with tray, undo");
            }
            finally
            {
                SceneView.duringSceneGui-=Observe;
                win.Close();view.position=prior;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(File.Exists(test)) AssetDatabase.DeleteAsset(test);
                if(File.Exists(groupFile)) AssetDatabase.DeleteAsset(groupFile);
            }
        }
    }
}
