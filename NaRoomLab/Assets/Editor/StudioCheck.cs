using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static class StudioCheck
    {
        static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException("Studio QA "+msg);}
        const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        static void Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Private).Invoke(o,args);
        static void Set(object o,string name,object value)=>o.GetType().GetField(name,Private).SetValue(o,value);
        static void Input(NaRoomWindow w,SceneView view,NaRoomDocument doc)
        {
            var seat=doc.plan.decor.First(f=>FurnitureCard.Get(f.model).kind==0);
            Vector2 pos=Vector2.zero,offset=Vector2.zero;
            Vector3 point=FurnitureCard.BoundsOf(seat).center;
            bool calibrate=true;
            void Track(SceneView v)
            {
                if(v!=view)return;
                if(calibrate)offset=new Vector2(141,181)-Event.current.mousePosition;
                pos=HandleUtility.WorldToGUIPoint(point)+offset;
            }
            void Send(EventType type,Vector2 p)=>view.SendEvent(new Event{type=type,button=0,mousePosition=p});
            void Tap(Vector2 p)
            {
                Send(EventType.MouseMove,p);Send(EventType.MouseDown,p);Send(EventType.MouseUp,p);
            }
            SceneView.duringSceneGui+=Track;
            try
            {
                Send(EventType.MouseMove,new Vector2(141,181));calibrate=false;
                Tap(pos);Check(w.decorId==seat.id,"smart select seat");
                Vector3 centre=view.pivot;float zoom=view.size;
                w.TurnView(view,false,true);
                Check(w.decorId==seat.id && view.pivot==centre && Mathf.Approximately(view.size,zoom),"furniture view continuity");
                FusionCheck.CaptureBar(view,"Joined-3D");
                Check(!view.isRotationLocked,"3D navigation restored");
                Call(w,"ToggleSection");
                FusionCheck.CaptureBar(view,"RoomSection");
                Call(w,"ToggleSection");
                w.TurnView(view,true,true);
                Check(w.decorId==seat.id && view.pivot==centre && Mathf.Approximately(view.size,zoom),"furniture top continuity");
                Tap(offset+new Vector2(299,27));
                Check((NaRoomWindow.Mode)typeof(NaRoomWindow).GetField("mode",Private).GetValue(w)==NaRoomWindow.Mode.Finish,"header click");
                Tap(offset+new Vector2(66,83));
                var frame=doc.plan.fixtures.First(f=>f.kind==FixtureKind.Window);
                var door=doc.plan.PortalAt(frame.anchor);
                var distance=(door.left+door.right)*.0005f;
                point=door.vertical?new Vector3(door.line*.001f,0,distance):new Vector3(distance,0,door.line*.001f);
                Send(EventType.MouseMove,new Vector2(141,181));Tap(pos);
                Check((int)typeof(NaRoomWindow).GetField("partID",Private).GetValue(w)==frame.id,"smart select window");
                w.ChangeMode(NaRoomWindow.Mode.Smart);
                var wall=doc.plan.walls.First(k=>k.Shared);
                var old=doc.plan.decor.ToArray();
                point=wall.vertical?new Vector3(wall.line*.001f,0,wall.a*.001f+.6f):new Vector3(wall.a*.001f+.6f,0,wall.line*.001f);
                Send(EventType.MouseMove,new Vector2(141,181));var from=pos;
                point+=(wall.vertical?Vector3.right:Vector3.forward)*.4f;
                Send(EventType.MouseMove,from);var to=pos;
                Tap(from);
                Send(EventType.MouseDown,from);Send(EventType.MouseDrag,to);
                FusionCheck.CaptureBar(view,"AC-Wall");
                Send(EventType.MouseUp,to);
                Check(Math.Abs(doc.plan.GetWall(wall.id).line-wall.line)==400,"wall drag");
                var shifted=doc.plan.decor.Where(f=>old.Any(g=>g.id==f.id && (g.x!=f.x || g.z!=f.z))).ToArray();
                Check(shifted.Length>0 && shifted.Length<old.Length,"local furniture displacement");
                FurniturePlacement.Check(shifted,Block.Build(doc.plan).ToArray());
                Undo.PerformUndo();
                Check(doc.plan.GetWall(wall.id).line==wall.line && doc.plan.decor.SequenceEqual(old),"wall undo");
                Check((int)typeof(NaRoomWindow).GetField("selected",Private).GetValue(w)==wall.id,"wall selection on undo");
            }
            finally{SceneView.duringSceneGui-=Track;}
        }
        static void TestSegments(NaRoomWindow w,SceneView view)
        {
            Vector2 pos=default,offset=default;
            Vector3 point=default;
            bool calibrate=false;
            void Track(SceneView v)
            {
                if(v!=view)return;
                if(calibrate)offset=new Vector2(141,181)-Event.current.mousePosition;
                pos=HandleUtility.WorldToGUIPoint(point)+offset;
            }
            void Send(EventType type,Vector2 at,bool shift=false)=>view.SendEvent(new Event{type=type,button=0,mousePosition=at,shift=shift});
            Vector2 At(Vector3 world)
            {
                point=world;calibrate=true;Send(EventType.MouseMove,new Vector2(141,181));calibrate=false;
                return pos;
            }
            void Drag(Vector3 start,Vector3 end,string capture,bool shift=false)
            {
                var a=At(start);var b=At(end);
                Send(EventType.MouseMove,a);Send(EventType.MouseDown,a,shift);Send(EventType.MouseDrag,b,shift);
                FusionCheck.CaptureBar(view,capture);
                Send(EventType.MouseUp,b,shift);
            }
            int Selected()=>(int)typeof(NaRoomWindow).GetField("selected",Private).GetValue(w);
            var path=AssetDatabase.GenerateUniqueAssetPath("Assets/WallTrial.unity");
            SceneView.duringSceneGui+=Track;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                var doc=SceneBuilder.New(new Layout().Add(0,0,6000,9300));
                NaRoomWindow.OpenStudio();view.Focus();
                FusionCheck.CaptureBar(view,"LongWall");
                w.ChangeMode(NaRoomWindow.Mode.Room);
                Set(w,"fixedSize",true);Set(w,"roomWidth",2650);Set(w,"roomDepth",3450);
                var start=At(new Vector3(6.02f,0,.02f));
                Send(EventType.MouseMove,start);
                FusionCheck.CaptureBar(view,"PlanFixed");
                FusionCheck.CaptureBar(w,"RoomTool");
                Send(EventType.MouseDown,start);Send(EventType.MouseUp,start);
                Check(doc.plan.rooms.Count==2 && doc.plan.rooms.Any(r=>r.x0==6000 && r.x1==8650 && r.z0==0 && r.z1==3450),"fixed-size room to grid corner");
                Undo.PerformUndo();Check(doc.plan.rooms.Count==1,"undo fixed room");
                w.ChangeMode(NaRoomWindow.Mode.Room);
                Drag(new Vector3(0,0,5),new Vector3(-1,0,3),"PlanReverse");
                Check(doc.plan.rooms.Any(r=>r.x0==-2650 && r.x1==0 && r.z0==1550 && r.z1==5000),"reverse fixed room");
                Undo.PerformUndo();Set(w,"fixedSize",false);
                w.ChangeMode(NaRoomWindow.Mode.Room);
                Drag(new Vector3(6,0,7),new Vector3(7.5f,0,9.22f),"PlanAlign");
                Check(doc.plan.rooms.Any(r=>r.x0==6000 && r.x1==7500 && r.z1==9300),"align to remote corner");
                Undo.PerformUndo();
                w.ChangeMode(NaRoomWindow.Mode.Smart);
                var wallAt=At(new Vector3(0,0,4));
                Send(EventType.MouseMove,wallAt);Send(EventType.MouseDown,wallAt);Send(EventType.MouseUp,wallAt);
                Check(doc.plan.TryClearSpan(Selected(),doc.plan.rooms[0].id,out int span) && span==5840,"clear width 5840 mm");
                FusionCheck.CaptureBar(w,"WallTool");
                Call(w,"SetClearSpan",doc.plan.GetWall(Selected()),doc.plan.rooms[0].id,6215);
                Check(doc.plan.TryClearSpan(Selected(),doc.plan.rooms[0].id,out int edited) && edited==6215,"exact clear width");
                Undo.PerformUndo();Set(w,"selected",doc.plan.walls.Single(t=>t.vertical && t.line==0).id);
                Call(w,"AddRoom",doc.plan.GetWall(Selected()),2350);
                Check(doc.plan.rooms.Any(r=>r.x0==-2350) && doc.plan.openings.Count==1,"attach and connect");
                Undo.PerformUndo();w.Frame(true);
                FusionCheck.CaptureBar(view,"LongWall");
                At(Vector3.zero);
                var button=offset+new Vector2(66,56+3*62+30);
                Send(EventType.MouseDown,button);Send(EventType.MouseUp,button);
                Drag(new Vector3(0,0,3),new Vector3(0,0,5.5f),"DivideWall");
                int selected=Selected();
                Check(doc.plan.walls.Count==6 && selected!=0 && doc.plan.GetWall(selected).Length==2500,"divide by scene drag "+doc.plan.walls.Count);
                var saved=JsonUtility.FromJson<Layout>(JsonUtility.ToJson(doc.plan));
                Check(saved.GetWall(selected).breakStart && saved.GetWall(selected).breakEnd,"serialized marks");
                FusionCheck.CaptureBar(w,"DividePanel");
                w.TurnView(view,false,true);Check(Selected()==selected,"selected segment after tilt");
                w.TurnView(view,true,true);Check(Selected()==selected,"selected segment after top");
                Drag(new Vector3(0,0,4),new Vector3(-1.3f,0,4),"PullWall");
                Check(doc.plan.GetWall(selected).line==0,"drag waits for wall choice");
                Call(w,"ChooseWall",1);
                Check(doc.plan.GetWall(selected).line==-1300 && doc.plan.rooms.Count==1,"move section");
                Undo.PerformUndo();
                Check(doc.plan.GetWall(selected).line==0 && doc.plan.GetWall(selected).breakEnd,"undo preserves division");
                Drag(new Vector3(0,0,4),new Vector3(-1.3f,0,4),"PullRoom",true);
                Check(doc.plan.rooms.Count==2 && doc.plan.walls.Count(k=>k.Shared)==1,"retain partition with Shift");
                Undo.PerformUndo();
                Set(w,"partitionWall",selected);
                Drag(new Vector3(0,0,4),new Vector3(-1.3f,0,4),"PullPartition");
                Check(doc.plan.rooms.Count==2 && doc.plan.walls.Count(k=>k.Shared)==1,"retain partition by panel");
                Undo.PerformUndo();
                Check(EditorSceneManager.SaveScene(doc.gameObject.scene,path),"save cut scene");
                EditorSceneManager.OpenScene(path);
                doc=SceneBuilder.Active();
                Check(doc.plan.GetWall(selected).breakEnd && doc.plan.GetWall(selected).breakStart,"reload cut scene");
                NaRoomWindow.OpenStudio();view.Focus();
                var row=new Layout().Add(0,0,6000,5400).Add(6000,1000,12000,5400).Add(12000,0,18000,5400);
                var front=row.walls.Single(t=>!t.vertical && t.line==1000);
                row=row.SetCut(new Cutout{host=front.id,axis=2,wall=true,left=7500,right=10500,bottom=900,top=2200});
                var win=Fixture.Make(FixtureKind.Window,2);win.anchor=row.cuts.Single().id;
                SceneBuilder.Apply(doc,row.SetFixture(win),"recess sample");
                win=doc.plan.fixtures.Single(f=>f.anchor==win.anchor);
                Check(win.id!=0,"saved fixture id");
                w.ChangeMode(NaRoomWindow.Mode.Parts);Call(w,"FocusPart",win.id);
                var lowered=win;lowered.style=3;
                w.PreviewFrame(lowered);
                Check(doc.plan.PortalAt(win.anchor).bottom==900,"preview leaves sill untouched");
                w.CancelSwap();
                Check(doc.plan.PortalAt(win.anchor).bottom==900,"cancel floor-length change");
                w.PreviewFrame(lowered);w.ConfirmSwap();
                Check(doc.plan.PortalAt(win.anchor).bottom==0,"floor-length window matches classic");
                Undo.PerformUndo();
                Check(doc.plan.PortalAt(win.anchor).bottom==900,"one undo restores frame and sill");
                NaRoomWindow.OpenStudio();w.Frame(false);view.Focus();
                view.LookAt(new Vector3(9,1,1.8f),Quaternion.Euler(31,-22,0),6.7f,true,true);
                FusionCheck.CaptureBar(view,"RecessStart");
                Call(w,"ToggleSection");
                FusionCheck.CaptureBar(view,"SectionCheck");
                var mask=typeof(NaRoomWindow).GetMethod("SectionFixture",Private);
                Check((bool)mask.Invoke(w,new object[]{win}),"near window excluded from selection");
                var pick=typeof(NaRoomWindow).GetMethod("PartAt",Private);
                var ray=new Ray(new Vector3(9,1.5f,-1),Vector3.forward);
                Check((int)pick.Invoke(w,new object[]{ray,false,0f,0f})!=win.id,"pick through hidden window");
                Call(w,"ToggleSection");
                FusionCheck.CaptureBar(view,"RecessStart");
                Check((int)pick.Invoke(w,new object[]{ray,false,0f,0f})==win.id,"restored window");
                Check(doc.architecture.All(g=>g.GetComponentsInChildren<Renderer>().All(r=>!r.forceRenderingOff)),"restored renderers");
                var grip=At(new Vector3(8,.55f,.92f));
                Send(EventType.MouseDown,grip);Send(EventType.MouseUp,grip);
                Check(Selected()==front.id,"first press arms wall in 3D");
                Drag(new Vector3(8,.55f,.92f),new Vector3(8,.55f,-1.08f),"RecessPull");
                var result=doc.plan.GetWall(front.id);
                Check(result.line<0 && doc.plan.PortalAt(win.anchor).line==result.line,"3D drag crosses flush "+result.line);
                FusionCheck.CaptureBar(view,"RecessResult");
                Undo.PerformUndo();
                Check(doc.plan.GetWall(front.id).line==1000,"recess undo");
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.K});
                Drag(new Vector3(6.6f,.5f,.92f),new Vector3(11.4f,.5f,.92f),"Divide3D");
                Check(Selected()!=0 && doc.plan.GetWall(Selected()).Length==4800 && doc.plan.cuts.Single().host==Selected(),"3D split and rehost");
                Debug.Log("Studio QA PASS divide / drag / keep wall / reload / view switch / recessed facade 3D");
                void Tap(float x,float z)
                {
                    var at=At(new Vector3(x,0,z));
                    Send(EventType.MouseMove,at);Send(EventType.MouseDown,at);Send(EventType.MouseUp,at);
                }
                TestRoomFixtures(w,view,Tap,(a,b,name)=>Drag(a,b,name));
                TestDuplex(w,view,Tap,(a,b,name)=>Drag(a,b,name));
            }
            finally
            {
                SceneView.duringSceneGui-=Track;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(System.IO.File.Exists(path))AssetDatabase.DeleteAsset(path);
            }
        }

        static void TestRoomFixtures(NaRoomWindow w,SceneView view,Action<float,float> tap,Action<Vector3,Vector3,string> drag)
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var footprint=new Layout().Add(0,0,6000,5000).Add(6000,0,11000,5000)
                .Add(11000,0,15000,5000).Add(6000,5000,11000,8500).Add(2000,5000,6000,7100);
            var chair=FurnitureCard.All.First(c=>!c.Group && c.kind==0 && c.mesh.bounds.size.x<1.5f);
            var doc=SceneBuilder.New(footprint.Furnish(new[]{chair.Pieces().First().Placed(12600,0,1800,0,1000)}));
            NaRoomWindow.OpenStudio();view.Focus();
            FusionCheck.CaptureBar(view,"PartsPlan");
            int Focused()=>(int)typeof(NaRoomWindow).GetField("partID",Private).GetValue(w);
            void Turn()=>view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.R});
            Call(w,"StudioPart",(int)FixtureKind.Stairs);
            drag(new Vector3(3.4f,0,1.4f),new Vector3(5.8f,0,1.6f),"StartStair");
            var before=doc.plan.fixtures.Single();
            Turn();
            var after=doc.plan.fixtures.Single();
            FusionCheck.CaptureBar(w,"StairDirection");
            Call(w,"AimStair",.2f);
            var skewed=doc.plan.fixtures.Single();
            Check(skewed.endZ>before.z && skewed.endZ<before.z+12,"sub-degree stair adjustment");
            Call(w,"AimStair",0f);
            var aligned=doc.plan.fixtures.Single();
            Check(aligned.endZ==before.z && aligned.Run==before.Run && aligned.x==before.x,"aligned stair");
            Undo.PerformUndo();
            Check(doc.plan.fixtures.Single().Equals(skewed),"undo alignment");
            Undo.PerformUndo();
            Check(doc.plan.fixtures.Single().Equals(after),"undo fine adjustment");
            Fixture Draft()=>(Fixture)typeof(NaRoomWindow).GetField("draft",Private).GetValue(w);
            Check(Focused()==after.id && Draft().Equals(after),"selection and angle restored");
            Undo.PerformRedo();
            Check(Focused()==after.id && Draft().Equals(skewed),"selection on redo");
            Undo.PerformUndo();
            Call(w,"SwitchPanel",false);
            Check(Focused()==after.id && !w.studio,"switch to classic retains stair");
            Call(w,"SwitchPanel",true);
            Check(Focused()==after.id && w.studio,"switch to studio retains stair");
            Debug.Log($"Studio QA R start={before.x},{before.z} before={before.endX},{before.endZ} after={after.endX},{after.endZ}");
            Check(before.id==after.id && before.Run==after.Run && after.endX==3200 && after.endZ==3800,"stairs R");
            Call(w,"StudioPart",(int)FixtureKind.Roof);
            object GhostAt(float x)
            {
                Call(w,"ProposePart",new Ray(),false,new Vector3(x,0,3),false);
                return typeof(NaRoomWindow).GetField("ghost",Private).GetValue(w);
            }
            var first=GhostAt(2);
            Check(first!=null && ReferenceEquals(first,GhostAt(8)),"same layer should reuse roof preview");
            Call(w,"StylePart",3);
            Check(!ReferenceEquals(first,GhostAt(8)),"new roof style refreshes preview");
            Call(w,"StylePart",2);
            tap(8,3);
            var roof=doc.plan.fixtures.Single(f=>f.kind==FixtureKind.Roof);
            var area=doc.plan.RoofBays(roof).Sum(r=>r.Area);
            Debug.Log($"Studio QA roof scope={roof.roofScope} area={area} expected={footprint.Floors.Sum(r=>r.Area)}");
            w.TurnView(view,false,true);
            view.LookAt(new Vector3(7.5f,1.5f,4.25f),Quaternion.Euler(31,-26,0),9.8f,true,true);
            FusionCheck.CaptureBar(view,"PartsRoof");
            Check(roof.roofScope<0 && area==footprint.Floors.Sum(r=>r.Area) && Focused()==roof.id,"whole stepped footprint");
            FusionCheck.CaptureBar(w,"WholeRoofTool");
            int Hit(bool plan)=>(int)typeof(NaRoomWindow).GetMethod("HitItem",Private).Invoke(w,new object[]{
                new Ray(new Vector3(12.6f,10,1.8f),Vector3.down),plan});
            Check(Hit(false)==roof.id,"visible roof ahead of furniture");
            Call(w,"ToggleRoofVisibility");
            Check(Focused()==0 && Hit(false)==doc.plan.decor.Single().id,"hidden roof releases selection");
            Call(w,"ToggleRoofVisibility");Call(w,"FocusPart",roof.id);
            Call(w,"ToggleSection");FusionCheck.CaptureBar(view,"StairCutaway");
            Check(Hit(false)==doc.plan.decor.Single().id,"section picks chair instead");
            Call(w,"ToggleSection");
            w.TurnView(view,true,true);
            FusionCheck.CaptureBar(view,"WholeRoofPlan");
            Check(Hit(true)==doc.plan.decor.Single().id,"2D picks chair under roof");
            Call(w,"StudioPart",(int)FixtureKind.Roof);tap(2,3);
            Check(Focused()==roof.id && doc.plan.fixtures.Count==2,"no duplicate fitted roof");
            Undo.PerformUndo();
            Check(doc.plan.fixtures.Count==1 && Focused()==0,"undo whole layer drops missing selection");
            Call(w,"StudioPart",(int)FixtureKind.Roof);Set(w,"roomRoof",true);
            FusionCheck.CaptureBar(w,"RoomRoofTool");
            tap(2,3);tap(13,2);
            var covered=doc.plan.fixtures.Where(f=>f.kind==FixtureKind.Roof).ToArray();
            Check(covered.Length==2 && covered.All(f=>f.roofScope>0) && covered[0].roofScope!=covered[1].roofScope,"two room roofs");
            w.TurnView(view,false,true);
            FusionCheck.CaptureBar(view,"SeparateRoofs");
            w.TurnView(view,true,true);
            FusionCheck.CaptureBar(view,"TwoRoofPlan");
            tap(2,3);
            Check(doc.plan.fixtures.Count==3 && Focused()==covered[0].id,"select existing room roof");
            Call(w,"CoverHouse");
            Check(doc.plan.fixtures.SequenceEqual(new[]{after,covered[0],covered[1]}),"no silent merge");
            Undo.PerformUndo();Call(w,"FocusPart",covered[0].id);Call(w,"CoverHouse");
            var full=doc.plan.fixtures.Last();
            Check(full.id==covered[0].id && full.roofScope<0 && doc.plan.RoofBays(full).Sum(r=>r.Area)==area,"expand existing room roof");
            var upper=SceneBuilder.AddLevel(doc);
            w.SwitchLevel(doc,false);view.Focus();
            var gap=upper.plan.floorGaps.Single();
            var linked=doc.plan.fixtures.Single();
            Check(linked.height==Layout.StoreyRise,"stair linked to upper floor");
            w.ChangeMode(NaRoomWindow.Mode.Parts);Call(w,"FocusPart",after.id);
            FusionCheck.CaptureBar(view,"StairBefore");
            Turn();
            Check(!upper.plan.floorGaps.Single().Equals(gap) && upper.plan.floorGaps.SequenceEqual(doc.plan.CeilingGaps()),"3D rotate linked floor");
            Undo.PerformUndo();
            Check(doc.plan.fixtures.Single().Equals(linked) && upper.plan.floorGaps.Single().Equals(gap),"undo stair and opening");
            Check(Focused()==linked.id && Draft().Equals(linked),"linked undo keeps selection");
            w.SwitchLevel(upper);
            Check(Focused()==0,"do not follow a reused ID upstairs");
            Debug.Log("Studio QA PASS angled stairs, linked stairwell, irregular layer roof, per-room roofs, undo");
            CheckSave(w);
        }

        static void TestDuplex(NaRoomWindow w,SceneView view,Action<float,float> tap,Action<Vector3,Vector3,string> drag)
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var plan=new Layout().Add(0,0,13000,9000);
            int front=plan.walls.Single(s=>!s.vertical && s.line==0).id;
            var beam=Fixture.Make(FixtureKind.Beam);beam.endX=13000;
            var flight=Fixture.Make(FixtureKind.Stairs);flight.x=1300;flight.endX=5800;flight.z=flight.endZ=8000;
            var d=SceneBuilder.New(plan.SetFixture(beam).SetFixture(flight));
            NaRoomWindow.OpenStudio();view.Focus();
            object Field(string key)=>typeof(NaRoomWindow).GetField(key,Private).GetValue(w);
            Call(w,"StudioPart",(int)FixtureKind.Door);Call(w,"StylePart",2);tap(6.35f,0);
            Check(d.plan.openings.Single().width==1500,"double entry width");
            w.ChangeMode(NaRoomWindow.Mode.Smart);tap(4.91f,0);
            Check((int)Field("selected")==front && (int)Field("partID")==0,"wall wins over lintel trim");
            tap(6.35f,0);
            Check((int)Field("partID")==d.plan.fixtures.Last().id,"door wins in aperture");
            var up=SceneBuilder.AddLevel(d);
            Check(up.plan.openings.Count==0 && !up.plan.fixtures.Any(f=>f.Frame),"no exterior entry upstairs");
            w.SwitchLevel(d);view.Focus();tap(3.4f,8);
            var stair=d.plan.fixtures.Single(f=>f.kind==FixtureKind.Stairs);
            var gap=up.plan.floorGaps.Single();
            view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.R});
            Check(d.plan.fixtures.Contains(stair) && up.plan.floorGaps.Single().Equals(gap) &&
                (int)Field("partID")==stair.id && Field("error")!=null,"reject overrun without clearing selection");
            drag(new Vector3(3.4f,0,8),new Vector3(3.2f,0,8),"LinkedMove");
            Check(!d.plan.fixtures.Contains(stair) && !up.plan.floorGaps.Single().Equals(gap),"legal stair move");
            w.SwitchLevel(up);Undo.FlushUndoRecordObjects();Undo.PerformUndo();
            Check(d.plan.fixtures.Contains(stair) && up.plan.floorGaps.Single().Equals(gap),"switch and undo once");
            w.ChangeMode(NaRoomWindow.Mode.Furniture);w.SetBrush(FurnitureCard.Get("chinese_stool"));view.Focus();
            tap(3,8);Check(up.plan.decor.Count==0 && Field("error")!=null,"reject stool on opening");
            tap(3,7.3f);Check(up.plan.decor.Count==0 && Field("error")!=null,"stool straddling edge");
            tap(3,6);Check(up.plan.decor.Count==1 && w.decorId==0 && Field("brush")==null,"return to library");
            Call(w,"StudioPart",(int)FixtureKind.Column);tap(6,5);
            int first=(int)Field("partID");
            Call(w,"StudioPart",(int)FixtureKind.Column);tap(6,5);
            Check(first!=0 && first==(int)Field("partID") && up.plan.fixtures.Count(f=>f.kind==FixtureKind.Column)==1,
                "repeated placement selects post");
            Debug.Log("Studio QA PASS duplex wall priority, exterior door, stair bounds, switch undo, opening, library and post");
        }

        static void CheckSave(NaRoomWindow w)
        {
            const string sample="Assets/NaRoomSeats.unity";
            var file="Assets/Copy-"+Guid.NewGuid().ToString("N")+".unity";
            var examples=System.IO.Directory.GetFiles("Assets","NaRoom*.unity");
            foreach(var s in examples)
            {
                var path=s.Replace('\\','/');
                if(NaRoomWindow.ExamplePath(path))
                    Check(!NaRoomWindow.ExamplePath("Assets/Sub/"+System.IO.Path.GetFileName(path)),"same name in user folder");
            }
            Check(examples.Count(NaRoomWindow.ExamplePath)>=16 && NaRoomWindow.ExamplePath(sample) &&
                NaRoomWindow.ExamplePath("Assets/NaRoomDuplex.unity") && NaRoomWindow.ExamplePath("Assets/NaRoomEavesLOD.unity"),
                "built-in scenes");
            var source=System.IO.File.ReadAllBytes(sample);
            try
            {
                var scene=EditorSceneManager.OpenScene(sample);
                Call(w,"Refresh");
                EditorSceneManager.MarkSceneDirty(scene);
                Check(!w.SaveDesign(()=>null) && scene.isDirty && scene.path==sample,"cancel copy");
                Check(!w.SaveDesign(()=>"Assets/NaRoomHouse.unity") && scene.isDirty,"reject another template");
                Check(w.SaveDesign(()=>file) && scene.path==file && !scene.isDirty,"switch to copy");
                EditorSceneManager.MarkSceneDirty(scene);
                Check(w.SaveDesign(()=>throw new Exception("unexpected picker")) && !scene.isDirty,"save in place");
                Check(source.SequenceEqual(System.IO.File.ReadAllBytes(sample)),"sample bytes changed");
                Debug.Log("Studio QA PASS sample cancel, protected destination, copy and resave");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(System.IO.File.Exists(file))AssetDatabase.DeleteAsset(file);
            }
        }

        public static void Run()
        {
            Check(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"),"lab only");
            ShaderUtil.allowAsyncCompilation=false;
            Check(typeof(NaRoomWindow).Assembly.GetType("NaRoom.ModelBench")==null,"standalone editor removed");
            var legacy=AssetDatabase.LoadAssetAtPath<FurnitureCard>("Assets/NaRoom/Furniture/LegacyTest.asset");
            if(legacy)
            {
                var parent=new GameObject("QA");
                try
                {
                    var go=SceneBuilder.SpawnDecor(parent,new Furnishing{model=legacy.key,scale=1000});
                    Check(legacy.style==3 && !string.IsNullOrEmpty(legacy.modelRecipe) && legacy.mesh &&
                        go.GetComponent<MeshFilter>().sharedMesh==legacy.mesh && go.GetComponent<BoxCollider>()!=null &&
                        go.GetComponent<Renderer>().sharedMaterials.All(m=>m),"old custom mesh and materials");
                    Debug.Log("Studio QA legacy PASS "+legacy.key+" "+legacy.mesh.vertexCount+" "+legacy.modelRecipe.Length);
                }
                finally{UnityEngine.Object.DestroyImmediate(parent);}
            }
            EditorSceneManager.OpenScene("Assets/NaRoomFurniture.unity");
            FurnitureDemo.Photo(Camera.main,"RoomReference");
            var doc=SceneBuilder.Active();
            var view=EditorWindow.GetWindow<SceneView>();var old=view.position;
            try
            {
                view.position=new Rect(40,40,1190,790);
                NaRoomWindow.OpenStudio();
                var w=EditorWindow.GetWindow<NaRoomWindow>();
                Check(w.studio && doc && doc.plan.rooms.Count>0,"document");
                w.Frame(true);view.Focus();
                FusionCheck.CaptureBar(view,"AC-Plan");
                w.RenderPictures();FusionCheck.CaptureBar(view,"AC-Plan");
                Check(view.isRotationLocked,"drawing orientation");
                Set(w,"showFurniture",false);
                FusionCheck.CaptureBar(view,"PlanStructure");
                Set(w,"showFurniture",true);
                FusionCheck.CaptureBar(w,"AC-Inspector");
                Input(w,view,doc);
                view.position=new Rect(40,40,542,498);w.Frame(true);
                FusionCheck.CaptureBar(view,"AC-Compact");
                view.position=new Rect(40,40,1190,790);w.Frame(true);
                foreach(var mode in new[]{NaRoomWindow.Mode.Finish,NaRoomWindow.Mode.Furniture,NaRoomWindow.Mode.Parts,NaRoomWindow.Mode.Box,NaRoomWindow.Mode.Cut})
                {
                    w.ChangeMode(mode);
                    FusionCheck.CaptureBar(w,"AC-"+mode);
                }
                w.ChangeMode(NaRoomWindow.Mode.Furniture);
                var seat=doc.plan.decor.First(f=>FurnitureCard.Get(f.model).kind==0);
                var pick=FurnitureCard.All.Where(c=>!c.Group && c.kind==0 && c.key!=seat.model).OrderBy(c=>c.mesh.bounds.size.magnitude).First();
                w.decorId=seat.id;w.Frame(false);
                w.PreviewCard(seat,pick);
                w.TurnView(view,true,true);w.TurnView(view,false,true);
                Check(doc.plan.decor.Find(f=>f.id==seat.id).model==seat.model,"preview mutated");
                FusionCheck.CaptureBar(w,"AC-Swap");
                FusionCheck.CaptureBar(view,"AC-Room");
                w.CancelSwap();Check(doc.plan.decor.Find(f=>f.id==seat.id).model==seat.model,"cancel");
                w.PreviewCard(seat,pick);w.ConfirmSwap();
                Check(doc.plan.decor.Find(f=>f.id==seat.id).model==pick.key,"confirm");
                Undo.PerformUndo();Check(doc.plan.decor.Find(f=>f.id==seat.id).model==seat.model && w.decorId==seat.id,"undo swap and retain chair");
                var frame=doc.plan.fixtures.First(f=>f.kind==FixtureKind.Window);
                w.ChangeMode(NaRoomWindow.Mode.Parts);Call(w,"FocusPart",frame.id);
                var next=frame;next.craft=frame.craft==Craft.Kyoto?Craft.Jiangnan:Craft.Kyoto;
                w.PreviewFrame(next);FusionCheck.CaptureBar(view,"AC-Window");
                FusionCheck.CaptureBar(w,"AC-WindowPanel");
                w.RenderPictures();FusionCheck.CaptureBar(w,"AC-WindowPanel");
                Check(doc.plan.fixtures.Find(f=>f.id==next.id).craft==frame.craft,"frame preview");
                w.ConfirmSwap();Check(doc.plan.fixtures.Find(f=>f.id==next.id).craft==next.craft,"frame apply");
                Undo.PerformUndo();Check(doc.plan.fixtures.Find(f=>f.id==next.id).craft==frame.craft,"frame undo");
                TestSegments(w,view);
                Debug.Log("Studio QA PASS | "+SystemInfo.graphicsDeviceName);
            }
            finally
            {
                FurnitureCard.Invalidate();view.position=old;
            }
        }
    }
}
