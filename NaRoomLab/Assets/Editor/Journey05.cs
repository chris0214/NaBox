using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace NaRoom
{
    public static partial class Journey04
    {
        static void Right(EventType type,int x=0,int y=0)
        {
            view.SendEvent(new Event{type=type,button=1,mousePosition=new Vector2(620+x,430+y),delta=new Vector2(x,y)});
        }
        static void NavKey(EventType type,KeyCode key)=>view.SendEvent(new Event{type=type,keyCode=key});
        public static void Navigation05()
        {
            Begin();
            int bad=0;
            void Assert(bool ok,string step){Debug.Log("NAV "+(ok?"ok ":"FAIL ")+step);if(!ok)bad++;}
            var card=FurnitureCard.Get("chinese_stool");
            var wall=d.plan.walls.First(x=>!x.vertical && x.line==0 && x.a==0);
            var p=d.plan.Furnish(new[]{card.Pieces().First().Placed(3000,0,2400,0,1000)})
                .PlaceFrame(Fixture.Make(FixtureKind.Door,1),wall.id,2200,1000,2200,0);
            SceneBuilder.Apply(d,p,"test");Call("EditingView",view,false);
            view.LookAt(new Vector3(3,1,2.5f),Quaternion.Euler(24,6,0),4,true,true);
            view.Focus();Shot("NavStart");
            string state=JsonUtility.ToJson(d.plan);
            w.ChangeMode(NaRoomWindow.Mode.Furniture);w.decorId=d.plan.decor.First().id;
            var q=view.rotation;
            Right(EventType.MouseDown);Right(EventType.MouseDrag,50,-10);
            Right(EventType.MouseUp);
            Assert(w.decorId!=0 && Quaternion.Angle(view.rotation,q)>1,"selected furniture RMB rotation");
            w.decorId=0;w.brush=card;
            q=view.rotation;
            Right(EventType.MouseDown);Right(EventType.MouseDrag,-25,12);
            NavKey(EventType.KeyDown,KeyCode.Escape);
            Right(EventType.MouseUp);
            Assert(w.brush==card && Quaternion.Angle(q,view.rotation)>1 && (int)Get("flyControl")==0,
                "escape during RMB keeps furniture brush");
            Call("StudioPart",0);Assert(((Fixture)Get("draft")).Operable,"new single door");
            Call("StudioPart",1);Assert(((Fixture)Get("draft")).Operable,"new window");
            Call("FocusPart",p.fixtures.First().id);
            q=view.rotation;
            Right(EventType.MouseDown);Right(EventType.MouseDrag,-30,12);Right(EventType.MouseUp);
            Assert((int)Get("partID")!=0 && Quaternion.Angle(view.rotation,q)>1,"selected door RMB rotation");
            Assert(state==JsonUtility.ToJson(d.plan),"navigation did not edit furniture or door");
            w.ChangeMode(NaRoomWindow.Mode.Finish);Call("ChooseFinish",3);Set("finishChoice",1);
            var aim=new Vector3(3,2.7f,4.35f);
            view.LookAt(aim,Quaternion.Euler(-43,0,0),.91f,false,true);
            Shot("NavPaint");Click(aim);
            Assert(d.plan.FinishAt(Part.Ceiling,d.plan.rooms[0].id).material=="Walnut","paint before fly");
            state=JsonUtility.ToJson(d.plan);
            Call("SeeCeiling");Shot("NavCeiling");
            q=view.rotation;
            Right(EventType.MouseDown);Right(EventType.MouseDrag,12,7);
            var eye=view.pivot;var next=view.rotation*Vector3.forward;
            NavKey(EventType.KeyDown,KeyCode.W);
            System.Threading.Thread.Sleep(35);Call("Tick");
            NavKey(EventType.KeyUp,KeyCode.W);
            var moved=view.pivot;
            NavKey(EventType.KeyDown,KeyCode.S);
            System.Threading.Thread.Sleep(35);Call("Tick");
            Right(EventType.MouseUp);
            var stop=view.pivot;System.Threading.Thread.Sleep(35);Call("Tick");
            Assert(Quaternion.Angle(view.rotation,q)>1 && Vector3.Dot(moved-eye,next)>.005f &&
                Vector3.Dot(stop-moved,next)<-.005f && Vector3.Distance(stop,view.pivot)<.0001f,"ceiling W S and release");
            Assert((int)Get("finishPart")==3 && state==JsonUtility.ToJson(d.plan),"unchanged plan");
            NavKey(EventType.KeyUp,KeyCode.S);
            Call("EditingView",view,true);Shot("NavPlan");
            q=view.rotation;Right(EventType.MouseDown);Right(EventType.MouseDrag,45,10);Right(EventType.MouseUp);
            Assert(Quaternion.Angle(q,view.rotation)<.01f,"plan stays locked");
            Check(bad==0,"navigation and defaults "+bad);
            Debug.Log("VQA PASS 05 navigation");
        }
    }
}
