using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace NaRoom
{
    public static partial class Journey04
    {
        const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
        static SceneView view;
        static NaRoomWindow w;
        static NaRoomDocument d;
        static void Check(bool ok,string why){if(!ok) throw new InvalidOperationException("VQA "+why);}
        static void Set(string key,object val)=>typeof(NaRoomWindow).GetField(key,Flags).SetValue(w,val);
        static object Get(string key)=>typeof(NaRoomWindow).GetField(key,Flags).GetValue(w);
        static object Call(string key,params object[] args)=>typeof(NaRoomWindow).GetMethod(key,Flags).Invoke(w,args);
        static void Begin()
        {
            Check(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"),"isolated editor only");
            ShaderUtil.allowAsyncCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            d=SceneBuilder.New(new Layout().Add(0,0,6000,5000).Add(6000,0,11000,5000));
            view=EditorWindow.GetWindow<SceneView>();view.position=new Rect(30,30,1300,850);
            NaRoomWindow.OpenStudio();w=EditorWindow.GetWindow<NaRoomWindow>();
            view.drawGizmos=false;view.sceneLighting=true;
            var light=new GameObject("Test ceiling illumination").AddComponent<Light>();
            light.type=LightType.Directional;light.shadows=LightShadows.None;
            light.transform.rotation=Quaternion.Euler(-68,30,0);
            FurnitureDemo.Photo(Camera.main,"Lighting04");
            view.Focus();Shot("First04");
        }
        static void Shot(string name)=>FusionCheck.CaptureBar(view,name);
        static void Send(EventType type,Vector2 p)=>view.SendEvent(new Event{type=type,button=0,mousePosition=p});
        static void Click(Vector3 pos)
        {
            Vector2 click=default;
            void Locate(SceneView v)
            {
                if(v==view && Event.current.type==EventType.MouseMove)
                    click=HandleUtility.WorldToGUIPoint(pos)-Event.current.mousePosition+new Vector2(200,200);
            }
            SceneView.duringSceneGui+=Locate;
            Send(EventType.MouseMove,new Vector2(200,200));
            SceneView.duringSceneGui-=Locate;
            Send(EventType.MouseMove,click); Send(EventType.MouseDown,click);Send(EventType.MouseUp,click);
            Debug.Log("VQA click "+click+" err="+Get("error")+" hint="+Get("hint"));
        }
        // Run without -quit. The exit command closes on Unity's following editor tick.
        public static void ExitButton()
        {
            Begin();
            Vector2 offset=default;
            void Calibrate(SceneView v)
            {
                if(v==view && Event.current.type==EventType.MouseMove)
                    offset=new Vector2(141,181)-Event.current.mousePosition;
            }
            SceneView.duringSceneGui+=Calibrate;
            Send(EventType.MouseMove,new Vector2(141,181));
            SceneView.duringSceneGui-=Calibrate;
            void Tap(float x,float y)
            {
                var p=offset+new Vector2(x,y);
                Send(EventType.MouseMove,p);Send(EventType.MouseDown,p);Send(EventType.MouseUp,p);
            }
            Tap(302,25);
            Check((NaRoomWindow.Mode)Get("mode")==NaRoomWindow.Mode.Finish,"select materials via toolbar");
            Call("ChooseFinish",3);Set("finishChoice",1);
            Shot("Workbench04");
            Click(new Vector3(3,0,2));
            Check(d.plan.FinishAt(Part.Ceiling,d.plan.rooms.First().id).material=="Walnut","paint");
            Call("SeeCeiling");Shot("Inspect04");
            Tap(view.position.width-145,27);
            EditorApplication.delayCall+=()=>
            {
                bool ok=!w && d && d.output && !view.isRotationLocked &&
                    d.ceilings.All(o=>!SceneVisibilityManager.instance.IsHidden(o)) &&
                    d.plan.FinishAt(Part.Ceiling,d.plan.rooms.First().id).material=="Walnut";
                Debug.Log(ok?"VQA PASS toolbar click material and exit, visibility and design preserved":"VQA FAIL exit");
                EditorApplication.Exit(ok?0:1);
            };
        }
        public static void Ceiling()
        {
            Begin();
            var a=d.plan.rooms[0].id;var b=d.plan.rooms[1].id;
            w.ChangeMode(NaRoomWindow.Mode.Finish);
            Set("finishPart",3);Set("finishChoice",1);
            var aim=new Vector3(3,2.7f,4.35f);
            view.LookAt(aim,Quaternion.Euler(-43,0,0),.91f,false,true);
            Shot("LookUp");Click(aim);
            Check(d.plan.FinishAt(Part.Ceiling,a).material=="Walnut","look up, click actual ceiling");
            Check(d.plan.FinishAt(Part.Ceiling,b).repeat==0,"neighbour changed");
            Check(!d.ceilings.Any(o=>SceneVisibilityManager.instance.IsHidden(o)),"ceiling invisible");
            Shot("AfterDirect");Call("SeeCeiling");Shot("NewCeiling");
            Check(d.ceilings.Any(o=>o.GetComponent<Renderer>().sharedMaterials.Any(m=>m && m.name=="Walnut")),"mesh material");Undo.PerformUndo();Check(d.plan.FinishAt(Part.Ceiling,a).repeat==0,"undo");
            Undo.PerformRedo(); Check(d.plan.FinishAt(Part.Ceiling,a).material=="Walnut","redo");
            Call("EditingView",view,true);Set("finishChoice",0);Shot("Top04");
            Click(new Vector3(8f,0,2.5f));
            Check(d.plan.FinishAt(Part.Ceiling,b).material=="Oak" && d.plan.FinishAt(Part.Ceiling,a).material=="Walnut","top click");
            w.ChangeMode(NaRoomWindow.Mode.Smart);
            Check(d.ceilings.All(o=>SceneVisibilityManager.instance.IsHidden(o)),"cutaway restore");
            Call("SwitchPanel",false);Check(!w.studio,"classic");Call("SwitchPanel",true);Check(w.studio,"back");
            w.Close();Check(!d.ceilings.Any(o=>SceneVisibilityManager.instance.IsHidden(o)),"exit visibility");
            Debug.Log("VQA PASS Ceiling, plan, undo/redo, panel return and close");
        }
    }
}
