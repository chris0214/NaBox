using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static class RotationCheck
    {
        static void Require(bool condition,string reason)
        {
            if(!condition) throw new InvalidOperationException("Rotation QA "+reason);
        }

        static void TestDragging()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var raw=Fixture.Make(FixtureKind.Stairs);
            raw.x=1500;raw.endX=5300;raw.z=raw.endZ=5700;
            var doc=SceneBuilder.New(new Layout().Add(0,0,10600,6900).SetFixture(raw));
            var above=SceneBuilder.AddLevel(doc);
            var start=doc.plan.fixtures.Single();
            var view=EditorWindow.GetWindow<SceneView>();var bounds=view.position;
            view.position=new Rect(40,40,1350,920);
            NaRoomWindow.OpenStudio();
            var w=EditorWindow.GetWindow<NaRoomWindow>();
            view.drawGizmos=false;view.sceneLighting=true;
            // Initialise the render context before the first SceneView in batch mode.
            FurnitureDemo.Photo(Camera.main,"RotationLighting");
            w.SwitchLevel(doc,true);
            view.Focus();
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            object Field(string name)=>typeof(NaRoomWindow).GetField(name,flags).GetValue(w);
            void Focus(int key)
            {
                w.ChangeMode(NaRoomWindow.Mode.Parts);
                typeof(NaRoomWindow).GetMethod("FocusPart",flags).Invoke(w,new object[]{key});
            }

            bool measuring=false;
            Vector2 shift=default,button=default,end=default;
            float angle=0;
            NaRoomDocument level=doc;
            Fixture part=start;
            void Observe(SceneView current)
            {
                if(view!=current || !measuring)return;
                shift=new Vector2(177,223)-Event.current.mousePosition;
                var grip=NaRoomWindow.Grips(level.plan,part,view.orthographic).Single(g=>g.kind==NaRoomWindow.GripKind.Rotate);
                using(new Handles.DrawingScope(Matrix4x4.Translate(level.Offset)))button=grip.Button;
                var pivot=new Vector3(part.x*.001f,grip.anchor.y,part.z*.001f)+level.Offset;
                var ray=HandleUtility.GUIPointToWorldRay(button);
                if(!new Plane(Vector3.up,pivot).Raycast(ray,out var length))throw new InvalidOperationException("no projection");
                var rotated=pivot+Quaternion.AngleAxis(-angle,Vector3.up)*(ray.GetPoint(length)-pivot);
                end=HandleUtility.WorldToGUIPoint(rotated)+shift;
                button+=shift;
            }
            void Send(EventType type,Vector2 pt,bool snap=false)=>view.SendEvent(new Event{type=type,mousePosition=pt,button=0,shift=snap});
            void Spin(float delta,bool snap=false,bool cancel=false,bool invalid=false,string shot=null)
            {
                var previous=level.plan;
                part=previous.fixtures.Single();angle=delta;
                measuring=true;Send(EventType.MouseMove,new Vector2(177,223));measuring=false;
                Send(EventType.MouseMove,button);Send(EventType.MouseDown,button);
                Require(((NaRoomWindow.PartGrip)Field("pulled")).kind==NaRoomWindow.GripKind.Rotate,"rotation pick "+button);
                for(int i=1;i<=4;i++)Send(EventType.MouseDrag,Vector2.Lerp(button,end,i*.25f),snap);
                Require(previous==level.plan,"early commit");
                Debug.Log("ROT preview "+Field("dragMeasure")+" error="+Field("error")+" from="+button+" to="+end);
                if(shot!=null)FusionCheck.CaptureBar(view,shot);
                Require(invalid?(Field("partEdit")==null&&Field("error")!=null):Field("partEdit")!=null,"preview "+Field("error"));
                if(cancel)view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.Escape});
                Send(EventType.MouseUp,end,snap);
                Require((int)Field("partID")==part.id && !(bool)Field("dragging"),"selection and release");
                if(cancel||invalid){Require(level.plan==previous,"cancel or rejected changed plan");return;}
                var item=level.plan.fixtures.Single();
                float before=Mathf.Atan2(part.endZ-part.z,part.endX-part.x)*Mathf.Rad2Deg;
                float expected=before+delta;if(snap)expected=Mathf.Round(expected/15)*15;
                float actual=Mathf.Atan2(item.endZ-item.z,item.endX-item.x)*Mathf.Rad2Deg;
                Require(Mathf.Abs(Mathf.DeltaAngle(actual,expected))<.38f && item.x==part.x && item.z==part.z &&
                    item.Run==part.Run && item.width==part.width && item.height==part.height,"rotation result "+actual+" expected "+expected);
                Require(above.plan.floorGaps.SequenceEqual(doc.plan.CeilingGaps()),"opening sync");
                Debug.Log($"ROT applied {item.kind} {level.level+1}F delta={delta} actual={actual:F2} run={item.Run}");
            }
            int leaks=0;
            void HiddenUpper(string stage)
            {
                var vis=SceneVisibilityManager.instance;
                var shown=above.owned.Where(g=>g && !vis.IsHidden(g)).ToArray();
                Debug.Log($"ROT visibility {stage} rootHidden={vis.IsHidden(above.output)} visible={shown.Length} names="+string.Join(",",shown.Select(g=>g.name).Take(5)));
                if(shown.Length!=0 || !vis.IsHidden(above.output))leaks++;
            }
            SceneView.duringSceneGui+=Observe;
            try
            {
                view.LookAt(new Vector3(5.3f,0,3.45f),Quaternion.Euler(90,0,0),7.65f,true,true);
                FusionCheck.CaptureBar(view,"RotationInit");
                measuring=true;Send(EventType.MouseMove,new Vector2(177,223));measuring=false;
                var here=new Vector2(177,223);
                void Select(SceneView s){if(s==view)here=HandleUtility.WorldToGUIPoint(new Vector3(3.25f,0,5.7f))+shift;}
                SceneView.duringSceneGui+=Select;
                try{Send(EventType.MouseMove,here);}finally{SceneView.duringSceneGui-=Select;}
                Send(EventType.MouseMove,here);Send(EventType.MouseDown,here);Send(EventType.MouseUp,here);
                Require((int)Field("partID")==start.id,"plan pick");
                var gap=above.plan.floorGaps.Single();
                HiddenUpper("initial");
                FusionCheck.CaptureBar(view,"RotationHandle");
                Spin(-32.6f,cancel:true);
                Spin(65,invalid:true);
                Require(above.plan.floorGaps.Single().Equals(gap),"blocked rotation altered floor");
                Spin(-32.6f,shot:"RotationPlan");
                var rotated=doc.plan.fixtures.Single();
                HiddenUpper("edited");
                Require(!above.plan.floorGaps.Single().Equals(gap),"stale stair opening");
                Undo.PerformUndo();
                HiddenUpper("undo");
                Require(above.plan.floorGaps.Single().Equals(gap)&&doc.plan.fixtures.Single().Equals(start),"one undo");
                Undo.PerformRedo();
                HiddenUpper("redo");
                Require(doc.plan.fixtures.Single().Equals(rotated)&&above.plan.floorGaps.SequenceEqual(doc.plan.CeilingGaps()),"redo");
                Spin(-14,true);
                HiddenUpper("snap");
                Spin(6);
                HiddenUpper("free");
                Spin(-6);
                HiddenUpper("back");
                Send(EventType.MouseMove,shift+new Vector2(675,73));
                Send(EventType.MouseDown,shift+new Vector2(675,73));
                Send(EventType.MouseUp,shift+new Vector2(675,73));
                view.LookAt(new Vector3(4,1.1f,3.6f),Quaternion.Euler(44,-24,0),8f,false,true);
                Require((bool)Field("sectionView"),"interior tab");
                FusionCheck.CaptureBar(view,"Rotation3DInit");
                HiddenUpper("interior");
                Spin(20,shot:"Rotation3D");
                HiddenUpper("perspective");
                Require(leaks==0,"hidden storey leaking "+leaks);
                var beam=Fixture.Make(FixtureKind.Beam);beam.x=3400;beam.endX=6500;beam.z=beam.endZ=3800;
                level=above;w.SwitchLevel(level,true);
                Require(above.owned.Where(g=>g.name.StartsWith("Floor ")).All(g=>!SceneVisibilityManager.instance.IsHidden(g)),"upper floor did not reappear");

                SceneBuilder.Apply(level,level.plan.SetFixture(beam),"放梁");Focus(level.plan.fixtures.Single().id);
                view.LookAt(new Vector3(5.3f,3,3.45f),Quaternion.Euler(90,0,0),7.65f,true,true);
                FusionCheck.CaptureBar(view,"RotationBeamInit");
                Spin(31.6f,shot:"RotationBeam");
                Send(EventType.MouseMove,shift+new Vector2(675,73));
                Send(EventType.MouseDown,shift+new Vector2(675,73));
                Send(EventType.MouseUp,shift+new Vector2(675,73));
                view.LookAt(new Vector3(5,4.8f,3.6f),Quaternion.Euler(43,32,0),8f,false,true);
                FusionCheck.CaptureBar(view,"RotationBeamPerspective");
                Spin(-40);
                Debug.Log("ROT PASS drag, snap, escape, rejection, opening, undo, redo, beam, upper, perspective");
            }
            finally
            {
                SceneView.duringSceneGui-=Observe;
                view.position=bounds;
            }
        }

        public static void Run()
        {
            Require(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"),"lab only");
            ShaderUtil.allowAsyncCompilation=false;
            int missing=0;
            for(int repeat=0;repeat<3;repeat++)
            {
                var p=new Layout().Add(0,0,10600,6900);
                foreach(var kind in new[]{FixtureKind.Stairs,FixtureKind.Beam})
                foreach(bool top in new[]{true,false})
                {
                    var f=Fixture.Make(kind);
                    f.x=1500;f.endX=5300;f.z=f.endZ=5700;
                    var plan=p.SetFixture(f);
                    var grips=NaRoomWindow.Grips(plan,plan.fixtures.Single(),top).ToArray();
                    Debug.Log($"ROT {repeat} {kind} {(top?"2D":"3D")} "+string.Join(",",grips.Select(g=>g.kind)));
                    if(grips.Count(g=>g.kind==NaRoomWindow.GripKind.Rotate)!=1)missing++;
                }
            }
            Require(missing==0,"missing rotation handles "+missing);
            Debug.Log("ROT PASS handles");
            foreach(var kind in new[]{FixtureKind.Stairs,FixtureKind.Beam})
            for(int style=0;style<(kind==FixtureKind.Stairs?4:1);style++)
            {
                var source=Fixture.Make(kind,style);
                source.x=5150;source.z=source.endZ=4100;
                source.endX=source.x+(kind==FixtureKind.Beam?100:style==3?700:500);
                var p=new Layout().Add(0,0,10600,6900);
                var flight=source;
                for(int k=-180;k<=180;k++)
                {
                    flight=NaRoomWindow.AtHeading(flight,k);
                    float angle=Mathf.Atan2(flight.endZ-flight.z,flight.endX-flight.x)*Mathf.Rad2Deg;
                    Require(flight.Run==source.Run && Mathf.Abs(Mathf.DeltaAngle(angle,k))<.65f,"drift at "+k);
                    p.SetFixture(flight);
                }
            }
            Debug.Log("ROT PASS 1805 length and angle checks");
            TestDragging();
        }
    }
}
