using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        readonly HashSet<int> picked=new HashSet<int>();
        bool marquee,cloning;
        int shiftX=1000,shiftZ;
        Vector2 sweep;
        string guide;
        Bounds ItemBounds(int key)
        {
            var p=target.plan;
            var b=p.solids.Find(s=>s.source==key);
            if(b.source!=0)
            {
                var aabb=BoundsOf(b);
                if(b.yaw==0) return aabb;
                float c=Mathf.Abs(Mathf.Cos(b.yaw*Mathf.Deg2Rad)),s=Mathf.Abs(Mathf.Sin(b.yaw*Mathf.Deg2Rad));
                var size=aabb.size;
                aabb.size=new Vector3(c*size.x+s*size.z,size.y,s*size.x+c*size.z);
                return aabb;
            }
            var deco=p.decor.Find(m=>m.id==key);
            if(deco.id!=0) return FurnitureCard.BoundsOf(deco);
            int index=p.fixtures.FindIndex(f=>f.id==key);
            if(index<0 || index>=target.architecture.Count || !target.architecture[index]) return default;
            return LocalBounds(target.architecture[index].GetComponent<Renderer>());
        }
        IEnumerable<int> Selectable()
        {
            foreach(var item in target.plan.decor) yield return item.id;
            foreach(var b in target.plan.solids) yield return b.source;
            foreach(var f in target.plan.fixtures)
                if(f.kind!=FixtureKind.Skirt && f.roofScope==0 && (!hideRoof || f.kind!=FixtureKind.Roof)) yield return f.id;
        }
        Bounds Envelope()
        {
            var bounds=ItemBounds(picked.First());
            foreach(int key in picked) bounds.Encapsulate(ItemBounds(key));
            return bounds;
        }
        int HitItem(Ray ray,bool top)=>ResolveHit(ray,top,out _);
        int ResolveHit(Ray ray,bool top,out float y)
        {
            var surface=Surface(ray,top);
            int hit=PartAt(ray,top,out y,out float partDistance);
            var f=target.plan.fixtures.Find(v=>v.id==hit);
            bool explicitPick=mode==Mode.Parts && partTool<0 && partID==0;
            if(top && f.Frame && hit!=0)return hit;
            if(top && !explicitPick && mode!=Mode.Batch && new Plane(Vector3.up,0).Raycast(ray,out float t))
            {
                var point=ray.GetPoint(t);
                bool trim=f.kind==FixtureKind.Beam || f.kind==FixtureKind.Skirt || f.kind==FixtureKind.Column ||
                    f.kind==FixtureKind.Roof || hit==0;
                if(trim && PlanWall(point).id!=0)return 0;
            }
            // In 3D, only the nearest visible object can win. In plan view the
            // dashed roof outline must never take a click from the room below.
            float wallDistance=surface.Valid?Vector3.Distance(surface.point,ray.origin):float.PositiveInfinity;
            int decor=PickFurniture(ray,top,visibleUntil:top?float.PositiveInfinity:Mathf.Min(wallDistance,partDistance));
            if(decor!=0)return decor;
            if(hit!=0)
            {
                if(top && f.kind==FixtureKind.Roof && !explicitPick && (mode!=Mode.Batch || f.roofScope!=0)) hit=0;
                if(hit!=0 && (top? !surface.Solid || y>=surface.point.y:partDistance<=wallDistance+.01f))return hit;
            }
            return surface.Solid?surface.block.source:0;
        }
        void StartBatch(int key)
        {
            ChangeMode(Mode.Batch);
            if(key!=0 && Selectable().Contains(key)) picked.Add(key);
        }
        Layout ShiftWithFurniture(int dx,int dz,bool copy,out int[] chosen)
        {
            var ids=FurniturePlacement.IncludingTops(target.plan,picked);
            var next=target.plan.ShiftSet(ids,dx,dz,copy,out chosen);
            var moved=new HashSet<int>(chosen);
            var items=next.decor.Where(f=>moved.Contains(f.id)).ToArray();
            FurniturePlacement.Check(items,OnlyFurniture()?blocks:Block.Build(next).ToArray());
            FurniturePlacement.CheckFloor(next,items);
            return next;
        }
        void SubmitBatch(int dx,int dz,bool copy)
        {
            int[] chosen=null;
            if(!SafeEdit(()=>ShiftWithFurniture(dx,dz,copy,out chosen),copy?"复制所选":"移动所选",OnlyFurniture())) return;
            picked.Clear();picked.UnionWith(chosen);
            shiftX=dx;shiftZ=dz;
        }
        void DuplicateSet()
        {
            if(picked.Count==0) {error="先选白盒、梁柱、楼梯、自由屋顶或墙上门窗。";return;}
            var b=Envelope();
            var portal=target.plan.fixtures.Find(f=>f.Frame && picked.Contains(f.id));
            bool z=portal.id!=0 && target.plan.PortalAt(portal.anchor).vertical;
            int step=Mathf.CeilToInt((z?b.size.z:b.size.x)*1000/grid-.0001f)*grid+grid;
            SubmitBatch(z?0:step,z?step:0,true);
        }
        void BatchPanel()
        {
            GUILayout.Label("已选 "+picked.Count+" 件",EditorStyles.boldLabel);
            using(new EditorGUI.DisabledScope(picked.Count==0))
            {
                if(GUILayout.Button("紧邻复制    Ctrl + D",GUILayout.Height(26))) DuplicateSet();
                shiftX=EditorGUILayout.IntField("左右偏移 (mm)",shiftX);
                shiftZ=EditorGUILayout.IntField("前后偏移 (mm)",shiftZ);
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("移动")) SubmitBatch(shiftX,shiftZ,false);
                if(GUILayout.Button("按偏移复制")) SubmitBatch(shiftX,shiftZ,true);
                if(GUILayout.Button("清空选择")) picked.Clear();
                GUILayout.EndHorizontal();
            }
            if(OnlyFurniture()) ModulePanel();
            if(GUILayout.Button("回到编辑    Esc")) ChangeMode(Mode.Smart);
        }
        // Match edges and centres in screen-sized bands. Control keeps the
        // source in place, so it also acts as an alignment reference.
        int Align(Bounds bounds,int axis,int offset,float reach)
        {
            float best=reach;
            int adjustment=0;
            foreach(int other in Selectable())
            {
                if(!cloning && picked.Contains(other)) continue;
                var goal=ItemBounds(other);
                for(int i=-1;i<=1;i++)
                for(int j=-1;j<=1;j++)
                {
                    if((i==0)!=(j==0)) continue;
                    float d=(goal.center[axis]+goal.extents[axis]*i-bounds.center[axis]-bounds.extents[axis]*j)*1000-offset;
                    if(Mathf.Abs(d)>=best) continue;
                    best=Mathf.Abs(d);adjustment=Mathf.RoundToInt(d);
                    guide=i==0?"中心对齐":"边缘对齐";
                }
            }
            return offset+adjustment;
        }
        bool SelectionInput(SceneView view,Event e,int id)
        {
            if(mode==Mode.Select || roam || lifting || EditorGUIUtility.editingTextField) return false;
            bool batch=mode==Mode.Batch;
            bool duplicate=e.type==EventType.KeyDown && e.keyCode==KeyCode.D && (e.control||e.command) ||
                (e.type==EventType.ValidateCommand || e.type==EventType.ExecuteCommand) && e.commandName=="Duplicate";
            int key=mode==Mode.Parts?partID:mode==Mode.Furniture?decorId:solidId;
            if(duplicate && !dragging && (batch || key!=0))
            {
                if(e.type!=EventType.ValidateCommand)
                {
                    if(!batch) StartBatch(key);
                    DuplicateSet();
                }
                e.Use();view.Repaint();return true;
            }
            if(!batch)
            {
                // Resolve the visible object once, before switching tools. The same
                // hit starts a drag in either panel. Grips and active brushes win.
                bool selecting=mode==Mode.Smart || mode==Mode.Parts && partTool<0 || mode==Mode.Furniture && !brush;
                if(!selecting || dragging || chain || e.type!=EventType.MouseDown || e.button!=0 || e.alt ||
                    GUIUtility.hotControl!=0 || HandleUtility.nearestControl!=id || Tools.viewToolActive)return false;
                bool top=Top(view);
                if(partID!=0 && PickGrip(top,e.mousePosition).kind!=GripKind.None)return false;
                int item=ResolveHit(SheetRay(e.mousePosition),top,out float height);
                bool box=target.plan.solids.Any(b=>b.source==item);
                if(studio && mode==Mode.Smart && e.shift && !e.control && item==0 &&
                   Locate(view,e,out var targetWall) && targetWall.Exterior && !hover.Solid && cutHover==0)
                    return false;
                if(e.control || e.shift && (!box || top || mode==Mode.Parts))
                {
                    if(item==0 && e.control)return false;
                    StartBatch(key);
                }
                else if(item==0 || box)
                {
                    if(mode!=Mode.Smart)ChangeMode(Mode.Smart);
                    return false;
                }
                else if(target.plan.decor.Exists(m=>m.id==item))
                {
                    if(mode!=Mode.Furniture) ChangeMode(Mode.Furniture);
                    FurnitureInput(view,e,id,item);return true;
                }
                else
                {
                    if(mode!=Mode.Parts) ChangeMode(Mode.Parts);
                    PartInput(view,e,id,item,height);return true;
                }
            }
            if(e.type==EventType.Layout) HandleUtility.AddDefaultControl(id);
            var rect=Rect.MinMaxRect(Mathf.Min(down.x,sweep.x),Mathf.Min(down.y,sweep.y),Mathf.Max(down.x,sweep.x),Mathf.Max(down.y,sweep.y));
            if(e.type==EventType.Repaint)
            {
                var tint=Handles.color;
                foreach(int item in picked)
                {
                    var b=ItemBounds(item);
                    Handles.color=Warm;Handles.DrawWireCube(b.center,b.size);
                    if(!dragging || marquee) continue;
                    Handles.color=error==null?Accent:Bad;
                    Handles.DrawWireCube(b.center+Pos(x,z),b.size);
                }
                Handles.color=tint;
                if(dragging && marquee)
                {
                    Handles.BeginGUI(); EditorGUI.DrawRect(rect,new Color(.06f,.82f,.75f,.24f)); Handles.EndGUI();
                }
            }
            if(e.type==EventType.Ignore || dragging && origin!=target.plan) {Cancel(); return true;}
            if(e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape)
            {
                if(dragging) Release();else ChangeMode(Mode.Smart);
                error=null;e.Use();view.Repaint();return true;
            }
            if(e.alt && !dragging || e.button!=0) return true;
            if(e.type!=EventType.MouseDown && e.type!=EventType.MouseDrag && e.type!=EventType.MouseUp) return true;
            var ray=SheetRay(e.mousePosition);
            if(e.type==EventType.MouseDown && !dragging && GUIUtility.hotControl==0 && HandleUtility.nearestControl==id)
            {
                int hit=HitItem(ray,Top(view));
                error=null;guide=null;
                if(hit!=0 && !Selectable().Contains(hit)) {error="跟随房间的构件请单独调整。";e.Use();return true;}
                if(!e.shift && !picked.Contains(hit)) picked.Clear();
                if(hit!=0)
                {
                    if(e.shift && picked.Contains(hit)) {picked.Remove(hit);e.Use();Repaint();view.Repaint();return true;}
                    picked.Add(hit);
                }
                gesture=Mode.Batch;marquee=hit==0;cloning=e.control || e.command;
                down=sweep=e.mousePosition; origin=target.plan;x=z=0;
                partY=marquee?0:ItemBounds(hit).center.y;
                if(!new Plane(Vector3.up,Vector3.up*partY).Raycast(ray,out float t) && !marquee)
                {origin=null;error="请稍微俯视再拖动。";e.Use();return true;}
                pressed.point=ray.GetPoint(t);
                dragging=true;hot=GUIUtility.hotControl=id;
            }
            if(!dragging || hot!=id) return true;
            sweep=e.mousePosition;
            bool finish=e.type==EventType.MouseUp;
            if(marquee && finish)
            {
                foreach(int k in Selectable())
                {
                    if(Top(view) && target.plan.solids.Any(b=>b.source==k && b.y1<0)) continue;
                    var pos=ItemBounds(k).center;
                    if(view.camera.WorldToViewportPoint(pos+StoreyOffset).z>0 && rect.Contains(HandleUtility.WorldToGUIPoint(pos))) picked.Add(k);
                }
            }
            if(!marquee && (down-sweep).sqrMagnitude>=16 && new Plane(Vector3.up,Vector3.up*partY).Raycast(ray,out float at))
            {
                var delta=ray.GetPoint(at)-pressed.point;
                var b=Envelope();guide=null;error=null;
                x=Snap(delta.x);z=Snap(delta.z);
                if(!e.shift)
                {
                    float reach=Mathf.Clamp(HandleUtility.GetHandleSize(b.center)*60,15,grid*.65f);
                    x=Align(b,0,x,reach);z=Align(b,2,z,reach);
                }
                var f=origin.fixtures.Find(v=>v.Frame && picked.Contains(v.id));
                if(f.id!=0) {var port=origin.PortalAt(f.anchor);if(!port.path.free){if(port.vertical)x=0;else z=0;}}
                try
                {
                    if(OnlyFurniture() && !cloning)
                        FurniturePlacement.Fit(GroupPieces(),blocks,wallSnap && !e.shift,true,ref x,ref z);
                    if(x!=0 || z!=0)
                    {
                        if(finish) SubmitBatch(x,z,cloning);
                        else ShiftWithFurniture(x,z,cloning,out _);
                    }
                }
                catch(LayoutError ex){error=ex.Message;}
            }
            if(finish) Release();
            e.Use();Repaint();view.Repaint();return true;
        }
    }
}
