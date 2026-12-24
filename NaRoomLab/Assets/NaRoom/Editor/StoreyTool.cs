using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public static partial class SceneBuilder
    {
        static NaRoomDocument current;
        internal static void SelectLevel(NaRoomDocument doc)
        {
            GuardScene();GuardOwnership(doc);current=doc;
        }
        public static void Apply(NaRoomDocument doc,Layout next,string label,bool boxEdit=false)
        {
            if(doc!=Active()) throw new LayoutError("请先切换到图纸所在楼层。");
            if(doc.plan.hasUpper!=next.hasUpper || next.hasUpper!=(bool)doc.above ||
                doc.level>0 && (!doc.below || doc.below.above!=doc))
                throw new LayoutError("楼层关联已改变，请先撤销对图纸层级的手动修改。");
            var old=doc.plan;
            bool boundary=!old.walls.SequenceEqual(next.walls) || !old.Floors.SequenceEqual(next.Floors)
                || !old.openings.SequenceEqual(next.openings) || !old.cuts.SequenceEqual(next.cuts);
            if(boundary && doc.below)doc.below.plan.CheckStairLinks(next);
            if(doc.above && (boundary || !old.voids.SequenceEqual(next.voids) ||
                !old.fixtures.Where(f=>f.kind==FixtureKind.Stairs).SequenceEqual(next.fixtures.Where(f=>f.kind==FixtureKind.Stairs))))
                next.CheckStairLinks(doc.above.plan);
            // A change upstairs can expose a strip of the lower roof or bury it
            // again. Commit the neighbouring meshes in the same undo operation.
            var below=doc.below;
            var above=doc.above;
            bool refit=below && (!old.Floors.SequenceEqual(next.Floors) || !old.cuts.SequenceEqual(next.cuts)) &&
                below.plan.fixtures.Any(f=>f.kind==FixtureKind.Roof && f.roofScope!=0);
            bool link=above && !above.plan.floorGaps.SequenceEqual(next.CeilingGaps());
            if(!refit && !link){BuildLevel(doc,next,label,boxEdit);return;}
            if(refit)GuardOwnership(below);
            Layout top=null;
            if(link)
            {
                if(above.below!=doc) throw new LayoutError("楼上图纸缺少关联。");
                GuardOwnership(above);
                top=LinkedFloor(next,above.plan);
            }
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            try
            {
                BuildLevel(doc,next,label,boxEdit);
                if(refit)BuildLevel(below,below.plan,label,refit:true);
                if(link)BuildLevel(above,top,label);
                Undo.CollapseUndoOperations(group);
            }
            catch { Undo.RevertAllDownToGroup(group);throw; }
        }

        internal static Layout LinkedFloor(Layout lower,Layout upper)
        {
            var top=upper.LinkFloor(lower);
            // Removing a void must remain possible even in a legacy plan.
            var added=top.floorGaps.Except(upper.floorGaps).ToList();
            if(added.Count!=0)
            {
                try{FurniturePlacement.CheckFloor(new Layout{floorGaps=added},top.decor);}
                catch(LayoutError){throw new LayoutError("新洞口会挖到楼上的家具下方。请先挪开家具，或调整洞口位置。");}
            }
            return top;
        }

        public static NaRoomDocument AddLevel(NaRoomDocument doc)
        {
            GuardScene();GuardOwnership(doc);
            if(doc!=Active() || doc.above) throw new LayoutError("请切到顶层再添加。");
            var lower=doc.plan.Stack(out var top);
            lower.CheckStairLinks(top);
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            try
            {
                var go=new GameObject("NaRoom · 户型图纸 · "+(doc.level+2)+"F"){tag="EditorOnly"};
                var upper=go.AddComponent<NaRoomDocument>();
                upper.siteOrigin=doc.siteOrigin;upper.siteYaw=doc.siteYaw;upper.siteName=doc.siteName;
                upper.level=doc.level+1;upper.below=doc;upper.plaster=doc.plaster;upper.plinth=doc.plinth;
                Undo.RegisterCreatedObjectUndo(go,"复制楼层");
                Undo.RegisterCompleteObjectUndo(doc,"连接楼层");
                doc.above=upper;
                BuildLevel(doc,lower,"连接楼梯");
                BuildLevel(upper,top,"复制楼层");
                Undo.CollapseUndoOperations(group);current=upper;
                return upper;
            }
            catch {Undo.RevertAllDownToGroup(group);throw;}
        }
    }

    public sealed partial class NaRoomWindow
    {
        Vector3 StoreyOffset=>target?target.Offset:Vector3.zero;
        bool isolate=true;
        Ray SheetRay(Vector2 point)
        {
            var ray=HandleUtility.GUIPointToWorldRay(point);
            ray.origin=SiteLocal(ray.origin);ray.direction=SheetDir(ray.direction);
            return ray;
        }
        Bounds LocalBounds(Renderer r)
        {
            var b=r.localBounds;
            var m=SheetMatrix.inverse*r.localToWorldMatrix;
            var a=m.MultiplyVector(Vector3.right*b.extents.x);
            var c=m.MultiplyVector(Vector3.up*b.extents.y);
            var d=m.MultiplyVector(Vector3.forward*b.extents.z);
            Vector3 Abs(Vector3 v)=>new Vector3(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
            return new Bounds(m.MultiplyPoint3x4(b.center),2*(Abs(a)+Abs(c)+Abs(d)));
        }
        IEnumerable<NaRoomDocument> Levels()
        {
            if(!target) yield break;
            var doc=target;
            var seen=new HashSet<NaRoomDocument>();
            while(doc.below && seen.Add(doc)) doc=doc.below;
            seen.Clear();
            while(doc && seen.Add(doc)) {yield return doc;doc=doc.above;}
        }
        // Unity 2022.3's Show/Hide records a global Undo step for each view
        // change. Use the same visibility setter without recording a model
        // edit. Keep the public API fallback for editors with another ABI.
        static readonly Action<GameObject,bool,bool> viewVisibility=VisibilitySetter();
        static Action<GameObject,bool,bool> VisibilitySetter()
        {
            var type=typeof(SceneVisibilityManager).Assembly.GetType("UnityEditor.SceneVisibilityState");
            var method=type?.GetMethod("SetGameObjectHidden",System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null,new[]{typeof(GameObject),typeof(bool),typeof(bool)},null);
            return method==null?null:Delegate.CreateDelegate(typeof(Action<GameObject,bool,bool>),method,false)
                as Action<GameObject,bool,bool>;
        }
        static void SetVisibility(GameObject go,bool hidden,bool children)
        {
            if(viewVisibility!=null)viewVisibility(go,hidden,children);
            else if(hidden)SceneVisibilityManager.instance.Hide(go,children);
            else SceneVisibilityManager.instance.Show(go,children);
        }
        void ShowLevels(bool restore=false)
        {
            if(!target || EditorApplication.isPlaying) return;
            var vis=SceneVisibilityManager.instance;
            foreach(var layer in Levels())
            {
                if(!layer.output) continue;
                bool hidden=!restore && isolate && layer!=target;
                // A partial rebuild keeps the hidden root. New floor slabs or
                // roof sections do not inherit its editor visibility in Unity.
                if(hidden!=vis.IsHidden(layer.output) ||
                   hidden && layer.owned.Any(go=>go && !vis.IsHidden(go)))
                    SetVisibility(layer.output,hidden,true);
                if(!hidden && layer!=target) SetCeilings(layer,false);
            }
            if(!restore) {SetCeilings(target,HideCeiling);ShowRoofs();}
        }
        internal void SwitchLevel(NaRoomDocument doc,bool top=true)
        {
            if(hideRoof) {hideRoof=false;ShowRoofs();}
            ShowLevels(true);if(target)SetCeilings(target,false);
            SceneBuilder.SelectLevel(doc);
            hideRoof=isolate && doc.plan.fixtures.Any(f=>f.kind==FixtureKind.Roof);
            Refresh();ChangeMode(Mode.Smart);Frame(top);
        }
        void ViewOneStorey(bool only)
        {
            isolate=only;
            if(studio){cutaway=only;sectionView=only;UnlockPlan();}
            hideRoof=only && target.plan.fixtures.Any(f=>f.kind==FixtureKind.Roof);
            ShowLevels();
            if(only) { Frame(false);return; }
            var view=SceneView.lastActiveSceneView;
            if(!view) return;
            var renderers=Levels().Where(d=>d.output).SelectMany(d=>d.output.GetComponentsInChildren<Renderer>()).ToArray();
            if(renderers.Length==0) return;
            var b=renderers[0].bounds;
            foreach(var r in renderers) b.Encapsulate(r.bounds);
            view.in2DMode=false;view.orthographic=false;
            view.LookAtDirect(b.center,Quaternion.Euler(25,-32,0),b.extents.magnitude*1.12f);
        }
        bool LevelBar(SceneView view,Event e,Rect tools)
        {
            if(roam || dragging || looking || mode==Mode.Select || view.position.width<380 ||
               mode==Mode.Box || mode==Mode.Parts || view.position.height<320) return false;
            var levels=Levels().ToArray();
            bool single=levels.Length==1;
            int start=Math.Max(0,Math.Min(target.level-1,levels.Length-4));
            int count=Math.Min(4,levels.Length);
            var strip=new Rect(tools.x,tools.yMax+5,count*43+88,36);
            Rect Cell(int i)=>new Rect(strip.x+4+i*43,strip.y+3,i==count?80:41,30);
            var mouse=e.mousePosition;
            if(e.type==EventType.Repaint)
            {
                Handles.BeginGUI();
                try
                {
                    Card(strip,Paper);
                    for(int i=0;i<count;i++) ButtonFace(Cell(i),(start+i+1)+"F",levels[start+i]==target,Cell(i).Contains(mouse));
                    ButtonFace(Cell(count),single?"+ 二楼":isolate?"看整栋":"只看本层",!single && !isolate,Cell(count).Contains(mouse));
                }
                finally {Handles.EndGUI();}
            }
            if(!strip.Contains(mouse)) return false;
            if(e.type==EventType.MouseDown && e.button==0 && !e.alt)
            {
                try
                {
                    for(int i=0;i<count;i++)
                        if(Cell(i).Contains(mouse) && (levels[start+i]!=target || !isolate))
                        {isolate=true;SwitchLevel(levels[start+i],Top(view));break;}
                    if(Cell(count).Contains(mouse))
                    {
                        if(single) {isolate=true;SwitchLevel(SceneBuilder.AddLevel(target),Top(view));}
                        else ViewOneStorey(!isolate);
                    }
                }
                catch(LayoutError ex){error=ex.Message;}
                e.Use();Repaint();view.Repaint();
                return true;
            }
            return e.type==EventType.MouseMove;
        }
        bool LevelPanel()
        {
            var levels=Levels().ToArray();
            GUILayout.BeginHorizontal();
            int index=Array.IndexOf(levels,target);
            int selectedLevel=EditorGUILayout.Popup(index,levels.Select(l=>$"{l.level+1}F    ·    +{l.Offset.y:0.##} m").ToArray());
            bool clone=!target.above && GUILayout.Button(new GUIContent("复制到楼上","保留室内门和窗，外门和家具留在本层。"),GUILayout.Width(96));
            GUILayout.EndHorizontal();
            try
            {
                if(clone || index!=selectedLevel)
                {
                    SwitchLevel(clone?SceneBuilder.AddLevel(target):levels[selectedLevel]);
                    return true;
                }
            }
            catch(LayoutError ex){error=ex.Message;}
            if(levels.Length==1) return false;
            bool only=EditorGUILayout.ToggleLeft("只显示当前层",isolate);
            if(only!=isolate) ViewOneStorey(only);
            if(!target.above) return false;
            if(GUILayout.Button(mode==Mode.Void?"结束挑空":"拖框挑空 · 同时切开楼上地板"))
            {
                if(mode==Mode.Void) ChangeMode(Mode.Smart);
                else {ChangeMode(Mode.Void);Frame(true);}
                return true;
            }
            foreach(var r in target.plan.voids)
                if(GUILayout.Button($"填回挑空 {r.id}  ·  {(r.x1-r.x0)*.001f:0.##} × {(r.z1-r.z0)*.001f:0.##} m"))
                {SafeEdit(()=>target.plan.FillVoid(r.id),"填回挑空");return true;}
            return false;
        }
    }
}
