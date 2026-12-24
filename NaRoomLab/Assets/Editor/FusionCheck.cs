using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Mode=NaRoom.NaRoomWindow.Mode;

namespace NaRoom
{
    public static class FusionCheck
    {
        static void Require(bool value,string reason)
        {
            if(!value) throw new InvalidOperationException("NaRoom QA "+reason);
        }

        // Only read the lab's own Scene view. GUIView is internal in Unity 2022.3.
        internal static void CaptureBar(EditorWindow view,string name)
        {
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public;
            var parent=typeof(EditorWindow).GetField("m_Parent",flags).GetValue(view);
            var grab=typeof(EditorWindow).Assembly.GetType("UnityEditor.GUIView").GetMethod("GrabPixels",flags);
            view.SendEvent(new Event {type=EventType.Layout});
            typeof(EditorWindow).GetMethod("RepaintImmediately",flags).Invoke(view,null);
            int w=(int)(view.position.width*EditorGUIUtility.pixelsPerPoint), h=(int)(view.position.height*EditorGUIUtility.pixelsPerPoint);
            var previous=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                grab.Invoke(parent,new object[]{rt,new Rect(0,0,w,h)});
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,w,h),0,0);
                // GUIView's D3D origin is at the top left in this Unity version.
                if(SystemInfo.graphicsUVStartsAtTop)
                {
                    var src=tex.GetPixels32();
                    var upright=new Color32[src.Length];
                    for(int y=0;y<h;y++) Array.Copy(src,y*w,upright,(h-1-y)*w,w);
                    tex.SetPixels32(upright);
                }
                tex.Apply();
                System.IO.File.WriteAllBytes("Logs/"+name+".png",tex.EncodeToPNG());
                Debug.Log("NaRoom QA SceneView "+name+" "+w+" x "+h);
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        public static void Run()
        {
            Require(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"),"lab only");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var doc=SceneBuilder.New(new Layout());
            var view=EditorWindow.GetWindow<SceneView>();
            Rect original=view.position;
            view.position=new Rect(40,40,1000,640);
            NaRoomWindow.Open();
            var window=EditorWindow.GetWindow<NaRoomWindow>();
            window.Frame(true);
            view.Focus();
            Vector3 desired=default;
            Vector2 screen=default;
            int events=0;
            Vector2 offset=default;
            bool calibrating=false;
            void Observer(SceneView v)
            {
                if(v!=view) return;
                if(calibrating) offset=new Vector2(120,155)-Event.current.mousePosition;
                screen=HandleUtility.WorldToGUIPoint(desired)+offset;
                events++;
            }
            SceneView.duringSceneGui+=Observer;
            Vector2 Point(Vector3 pos)
            {
                desired=pos;
                calibrating=true;
                view.SendEvent(new Event {type=EventType.MouseMove, mousePosition=new Vector2(120,155)});
                calibrating=false;
                Require(events>0,"scene did not receive events");
                return screen;
            }
            void At(EventType type,Vector2 xy,bool shift=false)
            {
                view.SendEvent(new Event {type=type, mousePosition=xy,button=0,shift=shift});
            }
            void Drag(Vector3 a,Vector3 b,bool shift=false)
            {
                var from=Point(a); var to=Point(b);
                At(EventType.MouseDown,from,shift);
                At(EventType.MouseDrag,to,shift);
                At(EventType.MouseUp,to,shift);
            }
            void Click(int x,int z)=>Drag(new Vector3(x,0,z),new Vector3(x,0,z));
            void Tab() => view.SendEvent(new Event {type=EventType.KeyDown,keyCode=KeyCode.Tab});
            void Hit(Vector2 pt)
            {
                At(EventType.MouseMove,pt+offset);
                At(EventType.MouseDown,pt+offset);
                At(EventType.MouseUp,pt+offset);
            }
            void Tool(int command)
            {
                var bar=new NaRoomWindow.Bar(view.position.width,view.orthographic,false);
                Hit(bar.Cell(Array.IndexOf(bar.tools,command)).center);
            }
            void History(bool redo=false)
            {
                window.SendEvent(new Event {type=EventType.Layout});
                view.SendEvent(new Event {type=EventType.Layout});
                if(redo) Undo.PerformRedo(); else Undo.PerformUndo();
            }
            try
            {
                foreach(bool plan in new[]{true,false})
                foreach(int width in new[]{220,248,320,392,450,547,960,1440})
                {
                    var bar=new NaRoomWindow.Bar(width,plan,false);
                    for(int i=0;i<bar.tools.Length;i++)
                    {
                        var rect=bar.Cell(i);
                        Require(rect.width>=32 && rect.height>=32 && rect.xMin>=44 && rect.xMax<=width-114 &&
                            rect.yMax<bar.bounds.yMax,"clipped toolbar at "+width);
                        for(int j=0;j<i;j++) Require(!rect.Overlaps(bar.Cell(j)),"overlap at "+width);
                    }
                }
                Drag(Vector3.zero,new Vector3(5,0,4));
                Require(doc.plan.rooms.Count==1,"smart draw first room");
                Click(5,2);
                CaptureBar(view,"ToolbarPlan");
                float widthNow=view.position.width;
                var strip=new NaRoomWindow.Bar(widthNow,true,false).Selection(widthNow,view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint);
                Hit(new Vector2(strip.xMax-55,strip.center.y));
                Require(doc.plan.rooms.Count==2 && doc.plan.openings.Count==1 &&
                    doc.plan.rooms.Sum(r=>r.Area)==32000000,"add adjacent and connect via toolbar");
                CaptureBar(view,"JoinedPlan");
                History();
                Require(doc.plan.rooms.Count==1 && doc.plan.openings.Count==0,"undo complete addition");
                History(true);
                Require(doc.plan.rooms.Count==2 && doc.plan.openings.Count==1,"redo complete addition");
                Tool(2);
                Drag(new Vector3(0,0,1),new Vector3(5,0,1));
                Require(doc.plan.rooms.Count==3,"select draw-wall via toolbar");
                Drag(new Vector3(5,0,3),new Vector3(5.1f,0,3));
                Require(doc.plan.GetWall(doc.plan.openings.Single().wall).line==5000,"tiny T movement");
                Drag(new Vector3(5,0,3),new Vector3(5.5f,0,3));
                CaptureBar(view,"LocalWall");
                var portal=doc.plan.openings.Single();
                Require(doc.plan.GetWall(portal.wall).line==5500 &&
                    doc.plan.walls.Any(w=>w.vertical && w.line==5000 && w.a==0 && w.b==1000),"local T drag");
                Tool(7);
                Require(!view.orthographic,"toolbar to 3D");
                CaptureBar(view,"Toolbar3D");
                Drag(new Vector3(5.58f,1.4f,3.1f),new Vector3(6.08f,1.4f,3.1f));
                Debug.Log("NaRoom QA moved "+doc.plan.GetWall(portal.wall).line+" walls "+string.Join("/",doc.plan.walls.Select(q=>$"{q.id} {(q.vertical?"x":"z")}={q.line}:{q.a}-{q.b}")));
                Require(doc.plan.GetWall(portal.wall).line==6000 &&
                    doc.plan.walls.Any(w=>w.vertical && w.line==5000 && w.a==0 && w.b==1000),"3D local T drag");
                Tool(6);
                Require(view.orthographic,"toolbar to plan");
                Debug.Log("NaRoom QA BEGINNER PASS 16 toolbar layouts, smart first room, click to attach with door, undo/redo, local T push in plan and 3D");
                scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                doc=SceneBuilder.New(new Layout());
                NaRoomWindow.Open();
                view.Focus();
                window.ChangeMode(Mode.Split);
                Click(0,0); Click(8,0); Click(8,4); Click(0,4);
                Require(doc.plan.walls.Count==3 && doc.plan.rooms.Count==0,"open chain");
                Click(0,0);
                Require(doc.plan.rooms.Count==1 && doc.plan.rooms[0].Area==32000000,"closure");
                window.ChangeMode(Mode.Split);
                Drag(new Vector3(5,0,0),new Vector3(5,0,4));
                window.ChangeMode(Mode.Door);
                Click(5,2);
                Require(doc.plan.rooms.Count==2 && doc.plan.openings.Count==1,"door and partition");
                Debug.Log("NaRoom QA offset "+offset+" walls "+string.Join("/",doc.plan.walls.Select(q=>$"{q.id} {(q.vertical?"x":"z")}={q.line}:{q.a}-{q.b}")));
                Debug.Log("NaRoom QA chain PASS open, close, divide and place door");
                Tab();
                Require(!view.orthographic,"3D toggle");
                Drag(new Vector3(5.08f,1.4f,3.1f),new Vector3(5.58f,1.4f,3.1f));
                int x=doc.plan.walls.Single(w=>w.Shared).line;
                Debug.Log("NaRoom QA wall after face push x="+x);
                Require(x==5500,"face push from wall centre");
                window.ChangeMode(Mode.Door);
                Drag(new Vector3(5.5f,1.35f,2f),new Vector3(5.5f,1.35f,2.3f));
                Require(doc.plan.openings.Count==1 && doc.plan.openings[0].offset==2300,"door opening selection");
                Tab();
                Require(view.orthographic && doc.plan.rooms[0].Area==22000000 && doc.plan.rooms[1].Area==10000000,"2D areas");
                Require(doc.plan.GetWall(doc.plan.openings[0].wall).line==5500,"door followed");
                Debug.Log("NaRoom QA 3D wall > 2D plan PASS 22 + 10 m2");
                window.ChangeMode(Mode.Box);
                Drag(new Vector3(1,0,1),new Vector3(3,0,3));
                Require(doc.plan.solids.Count==1,"footprint");
                Tab();
                Drag(new Vector3(2,1,2),new Vector3(2,1.5f,2));
                var box=doc.plan.solids.Single();
                Require(box.y1==1500,"top face height was "+box.y1);
                Drag(new Vector3(3,.75f,2),new Vector3(3.5f,.75f,2),true);
                Require(doc.plan.solids.Count==2 && doc.plan.solids[1].x1==3500,"shift side extrusion");
                window.ChangeMode(Mode.Cut);
                Drag(new Vector3(1.5f,1.5f,1.5f),new Vector3(2.5f,1.5f,2.5f));
                Require(doc.plan.solids.Count==2 && doc.plan.cuts.Count==1 &&
                    Block.Build(doc.plan).Count(b=>b.kind==Part.Solid)==5,"cut");
                CaptureBar(view,"BooleanTop");
                // A batch editor has no normal repaint loop between these commands.
                window.SendEvent(new Event {type=EventType.Layout});
                view.SendEvent(new Event {type=EventType.Layout});
                Undo.PerformUndo();
                Require(doc.plan.solids.Count==2 && doc.plan.cuts.Count==0,"cut undo, count="+doc.plan.solids.Count);
                window.SendEvent(new Event {type=EventType.Layout});
                view.SendEvent(new Event {type=EventType.Layout});
                Undo.PerformRedo();
                Require(doc.plan.solids.Count==2 && doc.plan.cuts.Count==1,"cut redo");
                Tab();
                Drag(new Vector3(1.2f,0,2),new Vector3(1,0,2));
                Require(doc.plan.solids.Any(b=>b.x0==800) && doc.plan.cuts.Single().left==1300,"plan slide");
                Debug.Log("NaRoom QA box PASS top, side, extrusion, cut, undo/redo, plan slide");
                Tab();
                window.ChangeMode(Mode.Box);
                Drag(new Vector3(3.8f,0,2.5f),new Vector3(4.7f,0,3.2f));
                var lift=Point(new Vector3(4.7f,.5f,3.2f));
                At(EventType.MouseMove,lift);
                At(EventType.MouseDown,lift);
                At(EventType.MouseUp,lift);
                var last=doc.plan.solids.Last();
                Require(doc.plan.solids.Count==3 && last.x0==3800 && last.z1==3200 && last.y1==1500,
                    "3D draw and lift count="+doc.plan.solids.Count+" at "+last.x0+","+last.z1+" height "+last.y1);
                Debug.Log("NaRoom QA 3D footprint and height PASS");
                window.ToggleRoam(view);
                Require(!view.orthographic && !EditorApplication.isPlaying,"scene walk");
                window.ToggleRoam(view);
                var temp=AssetDatabase.GenerateUniqueAssetPath("Assets/NaRoomFusionQA.unity");
                Require(EditorSceneManager.SaveScene(scene,temp),"save");
                EditorSceneManager.OpenScene(temp);
                doc=SceneBuilder.Active();
                Require(doc.plan.solids.Count==3 && doc.plan.tiles.Count==2 && doc.plan.openings.Count==1 &&
                    doc.plan.cuts.Count==1 && doc.plan.cuts.Single().targets.Length==1,"reload");
                NaRoomWindow.Open();
                SceneView wide=ScriptableObject.CreateInstance<SceneView>();
                wide.ShowUtility();
                wide.minSize=new Vector2(1000,640);
                wide.position=new Rect(60,60,1000,640);
                wide.Focus();
                wide.SendEvent(new Event {type=EventType.MouseMove,mousePosition=new Vector2(280,185)});
                try
                {
                    window.Frame(true);
                    CaptureBar(wide,"WidePlan");
                    window.Frame(false);
                    CaptureBar(wide,"WideModel");
                    wide.minSize=new Vector2(320,240);
                    wide.position=new Rect(60,60,480,340);
                    CaptureBar(wide,"CompactModel");
                }
                finally { wide.Close(); }
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                AssetDatabase.DeleteAsset(temp);
                // Exercise the same input path on an architectural wall and on a pair
                // of touching boxes. Use a straight-on camera for reproducible grip hits.
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                doc=SceneBuilder.New(new Layout().Add(0,0,5000,4000));
                NaRoomWindow.Open();
                window.Frame(false);
                view.Focus();
                view.LookAtDirect(new Vector3(2.5f,1.4f,0),Quaternion.identity,3.6f);
                Tool(5);
                Vector3 Front(float x,float y)=>new Vector3(x,y,-.08f);
                Drag(Front(1.2f,.8f),Front(2.8f,2.2f));
                Require(doc.plan.cuts.Count==1 && doc.plan.cuts[0].wall,"wall cut on front");
                int first=doc.plan.cuts[0].id;
                Cutout Aperture()=>doc.plan.cuts.Single(c=>c.id==first);
                bool Occupied(Vector3 pos)
                {
                    Physics.SyncTransforms();
                    return doc.owned.Any(go=>go.GetComponent<BoxCollider>().bounds.Contains(pos));
                }
                Require(!Occupied(new Vector3(2,1,0)) && Occupied(new Vector3(2,.5f,0)),"open collision and sill");
                CaptureBar(view,"CutWindow");
                Drag(Front(2,1.5f),Front(2.4f,1.6f));
                Require(Aperture().left==1600 && Aperture().bottom==900,"drag opening body");
                Drag(Front(1.6f,1.6f),Front(1.5f,1.6f));
                Require(Aperture().left==1500 && Occupied(new Vector3(1.55f,.7f,0)),"enlarge left edge without seam");
                Drag(Front(1.5f,1.6f),Front(1.7f,1.6f));
                Require(Aperture().left==1700 && Occupied(new Vector3(1.6f,1.5f,0)),"narrow left edge");
                Drag(Front(2.45f,2.3f),Front(2.45f,2.1f));
                Require(Aperture().top==2100,"vertical grip");
                Vector2 stripEnd=new Vector2(view.position.width*.5f+228,view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint-31);
                Hit(stripEnd-Vector2.right*100);
                Require(Aperture().depth==80 && !Aperture().positive &&
                    !Occupied(new Vector3(2,1.5f,-.04f)) && Occupied(new Vector3(2,1.5f,.04f)),"recess side and collision");
                var grip=Point(Front(2.45f,1.5f));
                foreach(var kind in new[]{EventType.MouseDown,EventType.MouseDrag,EventType.MouseUp})
                    view.SendEvent(new Event {type=kind,button=0,control=true,mousePosition=grip+new Vector2(0,kind==EventType.MouseDown?0:12)});
                Require(Aperture().depth==40,"interactive depth, was "+Aperture().depth);
                CaptureBar(view,"CutRecess");
                Vector2 edge=stripEnd+offset;
                At(EventType.MouseDown,edge-Vector2.right*260);
                At(EventType.MouseDrag,edge-Vector2.right*184);
                At(EventType.MouseUp,edge-Vector2.right*184);
                Require(Aperture().depth==120,"depth slider, was "+Aperture().depth);
                Hit(stripEnd-Vector2.right*100);
                Require(Aperture().depth==0 && !Occupied(new Vector3(2,1.5f,.04f)),"back to through");
                Drag(Front(.4f,1),Front(1.2f,2));
                Require(doc.plan.cuts.Count==2,"continuous cuts");
                Hit(stripEnd-Vector2.right*32);
                Require(doc.plan.cuts.Count==1 && Occupied(new Vector3(.8f,1.5f,0)),"fill button");
                Tool(0);
                Drag(Front(2.4f,1.5f),Front(2.4f,1.5f));
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.Delete});
                Require(doc.plan.cuts.Count==0 && Occupied(new Vector3(2,1.5f,0)),"smart reselect and fill");
                History();
                Require(doc.plan.cuts.Count==1 && !Occupied(new Vector3(2,1.5f,0)),"restore aperture via undo");
                History(true);
                Require(doc.plan.cuts.Count==0 && Occupied(new Vector3(2,1.5f,0)),"redo heal");
                Debug.Log("NaRoom QA WALL CUT PASS draw, move, edge grips, depth, two cuts, fill, collider, undo/redo");
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                doc=SceneBuilder.New(new Layout().Box(0,-80,2500,220,2800).Box(2500,-80,5000,220,2800));
                NaRoomWindow.Open();
                window.Frame(false);
                view.Focus();
                view.LookAtDirect(new Vector3(2.5f,1.4f,0),Quaternion.identity,3.6f);
                Tool(5);
                Drag(Front(1.5f,.9f),Front(3.4f,2.1f));
                Require(doc.plan.cuts.Count==1 && doc.plan.cuts.Single().targets.Length==2 &&
                    !Occupied(new Vector3(2,1.6f,0)) && !Occupied(new Vector3(3,1.6f,0)),"cross seam");
                var start=Point(Front(2.45f,1.5f));
                var end=Point(Front(2.85f,1.5f));
                At(EventType.MouseDown,start); At(EventType.MouseDrag,end);
                view.SendEvent(new Event {type=EventType.KeyDown,keyCode=KeyCode.Escape});
                At(EventType.MouseUp,end);
                Require(doc.plan.cuts.Single().left==1500 && !Occupied(new Vector3(1.6f,1.6f,0)),"cancel drag");
                Debug.Log("NaRoom QA MULTI CUT PASS two boxes, no seam, cancel");
                if(System.IO.File.Exists("Assets/NaRoomStudio.unity"))
                {
                    EditorSceneManager.OpenScene("Assets/NaRoomStudio.unity");
                    var oldDoc=SceneBuilder.Active();
                    var count=Block.Build(oldDoc.plan).Count();
                    Require(count>0 && oldDoc.plan.Box(100000,100000,101000,101000,1000).cuts!=null,"old scene copy");
                    Debug.Log("NaRoom QA LEGACY PASS read original studio and copy, "+count+" generated pieces");
                }
                if(System.IO.File.Exists(StudioExample.Path))
                {
                    EditorSceneManager.OpenScene(StudioExample.Path);
                    doc=SceneBuilder.Active();
                    NaRoomWindow.Open();
                    window.Frame(false);
                    view.Focus();
                    view.LookAtDirect(new Vector3(2.75f,1.3f,.2f),Quaternion.Euler(15,-22,0),3.1f);
                    Tool(5);
                    Drag(Front(2.5f,1.5f),Front(2.5f,1.5f));
                    CaptureBar(view,"CutStudioUI");
                    int glass=doc.plan.cuts.First(c=>c.wall && c.depth==0).host;
                    var pane=doc.plan.Push(glass,-500);
                    Require(pane.cuts.Count==3 && pane.GetWall(glass).line==-500 &&
                        !Block.Build(pane).Any(b=>b.source==glass && b.x0<2000 && b.x1>2000 && b.y0<1200 && b.y1>1200),
                        "window when wall moved");
                    Debug.Log("NaRoom QA STUDIO CUT PASS saved wall, recess and screen, moved wall with window");
                }
                Debug.Log("NaRoom QA FUSION PASS saved and reopened. events="+events);
            }
            finally
            {
                SceneView.duringSceneGui-=Observer;
                view.position=original;
                window.Close();
            }
        }
    }
}
