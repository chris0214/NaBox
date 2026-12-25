using UnityEngine;
using UnityEditor;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        // A separate capture from edit drags. Never reset the active brush,
        // selection or swap preview just to look around the scene.
        SceneView flyView;
        int flyControl,flyKeys;
        double flyTime;
        float flySpeed=3.6f;
        bool flyFast;

        static int FlyKey(KeyCode key)
        {
            switch(key)
            {
                case KeyCode.W:return 1;
                case KeyCode.S:return 2;
                case KeyCode.A:return 4;
                case KeyCode.D:return 8;
                case KeyCode.Q:return 16;
                case KeyCode.E:return 32;
                default:return 0;
            }
        }
        void StopFlying()
        {
            if(flyControl!=0 && GUIUtility.hotControl==flyControl)GUIUtility.hotControl=0;
            flyControl=flyKeys=0;flyFast=false;flyView=null;
        }
        void FlyTick()
        {
            if(flyControl==0)return;
            if(!flyView || !target || focusedWindow!=flyView || roam || !studio ||
                EditorApplication.isPlayingOrWillChangePlaymode || Top(flyView))
            {StopFlying();return;}
            double time=EditorApplication.timeSinceStartup;
            float dt=Mathf.Clamp((float)(time-flyTime),0,.05f);
            flyTime=time;
            if(flyKeys==0)return;
            int Axis(int positive,int negative)=>((flyKeys&positive)!=0?1:0)-((flyKeys&negative)!=0?1:0);
            Vector3 dir=flyView.rotation*new Vector3(Axis(8,4),0,Axis(1,2))+Vector3.up*Axis(32,16);
            flyView.pivot+=dir.normalized*(flySpeed*dt*(flyFast?3:1));
            flyView.Repaint();
        }
        void NavigateScene(SceneView view)
        {
            var e=Event.current;
            int id=GUIUtility.GetControlID("NaBox.Fly".GetHashCode(),FocusType.Passive);
            if(flyControl==0)
            {
                if(e.type!=EventType.MouseDown || e.button!=1 || e.alt || e.control || e.command ||
                    GUIUtility.hotControl!=0 || !studio || !target || roam || mode==Mode.Select || mode==Mode.Door ||
                    Top(view) || view.in2DMode || dragging || lifting || chain || wallOffer!=null ||
                    EditorApplication.isPlayingOrWillChangePlaymode)return;
                view.Focus();
                GUIUtility.keyboardControl=0;
                flyView=view;flyTime=EditorApplication.timeSinceStartup;flyKeys=0;
                flyControl=GUIUtility.hotControl=id;
                e.Use();return;
            }
            if(view!=flyView)return;
            if(e.rawType==EventType.Ignore || e.type==EventType.MouseLeaveWindow ||
                GUIUtility.hotControl!=flyControl || Top(view))
            {StopFlying();return;}
            if(e.rawType==EventType.MouseUp && e.button==1 ||
                e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape)
            {
                StopFlying();e.Use();view.Repaint();return;
            }
            flyFast=e.shift;
            if(e.type==EventType.KeyDown || e.type==EventType.KeyUp)
            {
                int key=FlyKey(e.keyCode);
                if(key!=0 && (!e.control && !e.command || e.type==EventType.KeyUp))
                {
                    if(e.type==EventType.KeyDown)flyKeys|=key;else flyKeys&=~key;
                    e.Use();
                }
                return;
            }
            if(e.type==EventType.ScrollWheel)
            {
                flySpeed=Mathf.Clamp(flySpeed*Mathf.Pow(1.12f,-e.delta.y),.2f,50f);
                e.Use();return;
            }
            if(e.type==EventType.MouseDrag && e.button==1)
            {
                var prev=view.rotation;
                float x=Mathf.Clamp(Mathf.DeltaAngle(0,prev.eulerAngles.x)+e.delta.y*.23f,-89,89);
                var rot=Quaternion.Euler(x,prev.eulerAngles.y+e.delta.x*.23f,0);
                // Orthographic 3D views orbit. In perspective keep the camera position fixed.
                var focus=view.pivot;
                if(!view.orthographic)focus+=(rot*Vector3.forward-prev*Vector3.forward)*view.cameraDistance;
                view.LookAt(focus,rot,view.size,view.orthographic,true);
                e.Use();view.Repaint();
            }
            else if(e.isMouse)e.Use();
        }
    }
}
