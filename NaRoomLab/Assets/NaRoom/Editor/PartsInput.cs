using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        void DrawPartView(bool top)
        {
            if(!top && SectionFixture(draft))return;
            if(partID!=0 && ((!dragging && !stagingPart) || partEdit==null))
            {
                // Plan silhouettes already follow the exact flight or beam.
                if(top && CanRotate)return;
                int index=target.plan.fixtures.FindIndex(v=>v.id==partID);
                if(index>=0 && index<target.architecture.Count && target.architecture[index])
                {
                    var b=LocalBounds(target.architecture[index].GetComponent<Renderer>());
                    Handles.color=Warm;
                    var item=target.plan.fixtures[index];
                    var port=item.Frame?target.plan.PortalAt(item.anchor):default;
                    if(port.path.free)
                    {
                        var bottom=Course(port.path,port.left,port.right,0,port.bottom*.001f);
                        var upper=Course(port.path,port.left,port.right,0,port.top*.001f);
                        Handles.DrawAAPolyLine(3,upper);
                        if(!top)
                        {
                            Handles.DrawAAPolyLine(3,bottom);
                            Handles.DrawLine(bottom[0],upper[0],3);
                            Handles.DrawLine(bottom[bottom.Length-1],upper[upper.Length-1],3);
                        }
                    }
                    else if(item.kind==FixtureKind.Roof && target.plan.UsesRoofContour(item))
                    {
                        foreach(var loop in target.plan.RoofContours(item,FixtureMesh.Eaves(item)))
                            Handles.DrawAAPolyLine(3,loop.Concat(loop.Take(1)).Select(q=>ToScene(q)+UpOffset(item)).ToArray());
                    }
                    else Handles.DrawWireCube(b.center,b.size+Vector3.one*.016f);
                }
                return;
            }
            if(top && partEdit!=null) DrawFixturePlan(partEdit,partEdit.fixtures.Find(k=>k.id==proposedID),Accent);
            else if((!previewMesh || previewLayout!=partEdit) && (curveSnapshot==null || curveSnapshot!=partEdit)) ghost?.Outline(error!=null?Bad:Accent);
            if(!dragging || partEdit==null || draft.anchor!=0 || pulled.kind!=GripKind.None) return;
            var f=partEdit.fixtures.Find(k=>k.id==proposedID);
            string label=f.kind==FixtureKind.Roof?$"{Math.Abs(f.x-f.endX)*.001f:0.##} × {Math.Abs(f.z-f.endZ)*.001f:0.##} m":
                f.kind==FixtureKind.Stairs?$"{f.Steps} 步   ·   {f.Run*.001f:0.##} m":$"{f.Run*.001f:0.##} m";
            if(f.kind==FixtureKind.Stairs || f.kind==FixtureKind.Roof || f.kind==FixtureKind.Beam)
                Badge(Pos(f.endX,f.endZ)+UpOffset(f),label,Ink);
        }
        static Vector3 UpOffset(Fixture f)=>Vector3.up*(f.elevation*.001f);
        int PartAt(Ray ray,bool top,out float y,out float nearest)
        {
            y=0;int id=0,roof=0;
            nearest=float.PositiveInfinity;
            if(target.architecture==null || target.plan.fixtures==null) return 0;
            Physics.SyncTransforms();
            for(int i=0;i<target.architecture.Count && i<target.plan.fixtures.Count;i++)
            {
                var go=target.architecture[i]; var f=target.plan.fixtures[i];
                if(!go || f.kind==FixtureKind.Roof && hideRoof || !top && SectionFixture(f)) continue;
                if(studio && top && (f.kind==FixtureKind.Beam || f.kind==FixtureKind.Column) &&
                   f.elevation+f.height<=0 && partID!=f.id)continue;
                if(f.Frame)
                {
                    // The fitted component owns the clear aperture as a selection target.
                    // This also makes an open door or unglazed window easy to pick.
                    var port=target.plan.PortalAt(f.anchor);
                    if(port.path.free)
                    {
                        if(HitCourse(ray,port.path,port.left,port.right,port.bottom,port.top,0,port.thickness*.001f,out var dist))
                        {
                            if(top){nearest=dist;y=ray.GetPoint(dist).y;return f.id;}
                            if(dist<nearest){nearest=dist;id=f.id;y=ray.GetPoint(dist).y;}
                        }
                    }
                    else
                    {
                    var across=port.vertical?Vector3.forward:Vector3.right;
                    var normal=port.vertical?Vector3.right:Vector3.forward;
                    var middle=across*((port.left+port.right)*.0005f)+normal*(port.line*.001f)+
                        Vector3.up*((port.top+port.bottom)*.0005f);
                    var size=across*((port.right-port.left)*.001f)+normal*(port.thickness*.001f)+
                        Vector3.up*((port.top-port.bottom)*.001f);
                    if(new Bounds(middle,size).IntersectRay(ray,out float t))
                    {
                        // A beam above the door must not steal a plan-view click on the cut.
                        if(top) {nearest=t;y=ray.GetPoint(t).y;return f.id;}
                        if(t<nearest) {nearest=t;id=f.id;y=ray.GetPoint(t).y;}
                    }
                    }
                }
                if(f.kind==FixtureKind.Skirt)
                {
                    // Pick the actual strips without blocking the walking controller.
                    foreach(var s in target.plan.Skirting(f))
                    {
                        if(s.wall.free)
                        {
                            if(HitCourse(ray,s.wall,s.a,s.b,0,f.height,s.side*(Layout.Half+f.width*.5f)*.001f,
                                Mathf.Max(.044f,f.width*.001f),out float strip) && strip<nearest)
                                {nearest=strip;id=f.id;y=ray.GetPoint(strip).y;}
                            continue;
                        }
                        Vector3 n=s.wall.vertical?Vector3.right:Vector3.forward;
                        var u=At(s.wall,s.a);var v=At(s.wall,s.b);
                        var center=(u+v)*.5f+n*(s.side*(Layout.Half+f.width*.5f)*.001f)+Vector3.up*(f.height*.0005f);
                        var bounds=new Bounds(center,v-u+n*Mathf.Max(.044f,f.width*.001f)+Vector3.up*(f.height*.001f));
                        if(bounds.IntersectRay(ray,out float t) && t<nearest)
                        {nearest=t;id=f.id;y=ray.GetPoint(t).y;}
                    }
                }
                var collider=go.GetComponent<MeshCollider>();
                if(collider && collider.Raycast(new Ray(ray.origin+StoreyOffset,ray.direction),out RaycastHit hit,nearest))
                {
                    if(top && f.kind==FixtureKind.Roof) {roof=f.id;continue;}
                    nearest=hit.distance;id=f.id;y=hit.point.y-StoreyOffset.y;
                }
            }
            return id!=0?id:roof;
        }

        Layout FrameProposal(Ray ray,bool top,Vector3 ground,ref Fixture f)
        {
            var p=target.plan;
            int px=Mathf.RoundToInt(ground.x*1000),pz=Mathf.RoundToInt(ground.z*1000);
            Wall w=default;
            if(top) w=Pick(p,px,pz,200);
            else
            {
                var face=Surface(ray,false);
                float nearest=face.Valid?Vector3.Distance(ray.origin,face.point)+.002f:float.PositiveInfinity;
                int best=0;
                void TryPortal(int key)
                {
                    if(openFrames.Contains(key))return;
                    var portal=p.PortalAt(key);
                    if(portal.path.free)
                    {
                        if(HitCourse(ray,portal.path,portal.left,portal.right,portal.bottom,portal.top,0,
                            portal.thickness*.001f,out float dist) && dist<nearest){nearest=dist;best=key;}
                        return;
                    }
                    int axis=portal.vertical?0:2;
                    if(Mathf.Abs(ray.direction[axis])<.0001f) return;
                    float coord=(portal.line-Mathf.Sign(ray.direction[axis])*portal.thickness*.5f)*.001f;
                    float t=(coord-ray.origin[axis])/ray.direction[axis];
                    if(t<0 || t>=nearest) return;
                    Vector3 q=ray.GetPoint(t)*1000;
                    if(q[2-axis]<portal.left || q[2-axis]>portal.right || q.y<portal.bottom || q.y>portal.top) return;
                    nearest=t;best=key;
                }
                foreach(var d in p.openings) TryPortal(d.id);
                if(p.cuts!=null) foreach(var c in p.cuts) if(c.axis!=1 && c.depth==0 && c.shape==Aperture.Rectangle) TryPortal(c.id);
                if(best!=0) { f.anchor=best; return p.SetFixture(f); }
                if(face.Valid && (face.block.kind==Part.Wall || face.block.kind==Part.Lintel))
                {
                    w=p.GetWall(face.block.source);
                    px=w.free?Mathf.RoundToInt(face.point.x*1000):Snap(face.point.x);
                    pz=w.free?Mathf.RoundToInt(face.point.z*1000):Snap(face.point.z);
                }
            }
            if(w.id==0) throw new LayoutError("把鼠标移到墙面或已有洞口上。");
            int along=w.Along(px,pz);
            int doorID=DoorAt(p,w,px,pz);
            if(doorID!=0) f.anchor=doorID;
            if(top && p.cuts!=null)
            {
                var c=p.cuts.Find(k=>k.wall && k.host==w.id && k.depth==0 && k.shape==Aperture.Rectangle && k.left<=along && k.right>=along);
                if(c.id!=0) f.anchor=c.id;
            }
            if(f.anchor!=0) return p.SetFixture(f);
            int opening=GlassSpan(p,w,ref along,span,ref f);
            return p.PlaceFrame(f,w.id,along,opening,rise,sill);
        }

        void SnapColumn(Ray ray,ref int a,ref int b)
        {
            if(target.plan.fixtures==null) return;
            float best=float.PositiveInfinity;
            int ax=a,az=b;
            foreach(var f in target.plan.fixtures)
            {
                if(f.kind!=FixtureKind.Column) continue;
                var center=Pos(f.x,f.z)+Vector3.up*((f.elevation+f.height*.5f)*.001f);
                float w=f.width*.001f*(f.detail?1.28f:1);
                var bounds=new Bounds(center,new Vector3(w,f.height*.001f,w));
                float dist;
                if(!bounds.IntersectRay(ray,out dist))
                {
                    var delta=new Vector2(ax-f.x,az-f.z);
                    if(delta.sqrMagnitude>220*220) continue;
                    dist=10000+delta.sqrMagnitude;
                }
                if(dist>=best) continue;
                best=dist;a=f.x;b=f.z;
            }
        }
        // The floor union (or chosen room) defines the geometry. Moving the
        // cursor inside that footprint does not change the fitted roof.
        Layout previewRoofSource;
        void PreviewFittedRoof(Layout p,int room,bool top)
        {
            int scope=roomRoof?room:-1;
            if(room!=0 && p==previewRoofSource && partEdit!=null && (top || ghost!=null) &&
                partEdit.fixtures.Last().roofScope==scope)return;

            ghost=null;partEdit=null;proposedID=0;previewRoofSource=null;
            if(room==0)
            {
                if(dragging)error="点房间自动贴合，或在空地拖出屋顶。";
                return;
            }
            // Re-select the existing cover instead of stacking copies.
            var existing=p.fixtures.Find(k=>k.kind==FixtureKind.Roof &&
                (k.roofScope<0 || k.roofScope==room));
            if(existing.id!=0){proposedID=existing.id;return;}
            if(scope<0 && p.fixtures.Exists(k=>k.kind==FixtureKind.Roof && k.roofScope>0))
                throw new LayoutError("请先选中已有的单间屋顶，再点「贴合整层」。");
            partEdit=p.FitRoof(draft,scope<0?0:room);
            var fitted=partEdit.fixtures.Last();
            proposedID=fitted.id;
            if(!top)ghost=FixtureMesh.Build(partEdit,fitted,true,FixtureMesh.Clearance(target));
            previewRoofSource=p;
        }

        void ProposePart(Ray ray,bool top,Vector3 pt,bool moved)
        {
            error=null;
            var p=target.plan;
            var f=draft;
            int a=Snap(pt.x),b=Snap(pt.z);
            try
            {
                if(partID==0 && f.kind==FixtureKind.Roof && !moved)
                {
                    var cell=p.Floors.Find(r=>r.Profiled?r.ContainsPoint(a,b):a>=r.x0 && a<=r.x1 && b>=r.z0 && b<=r.z1);
                    int room=cell.id;
                    // At eye level a click on the facade can project past the back wall.
                    // Accept a visible wall or the top of the house as well as its floor.
                    if(!top && room==0)
                    {
                        var hit=Surface(ray,false);
                        if(hit.Valid && (hit.block.kind==Part.Wall || hit.block.kind==Part.Lintel))
                        {
                            var wall=p.GetWall(hit.block.source);
                            room=wall.minus!=0?wall.minus:wall.plus;
                        }
                        if(room==0 && new Plane(Vector3.up,Vector3.up*(Layout.Height*.001f)).Raycast(ray,out float t))
                        {
                            var pos=ray.GetPoint(t);
                            room=p.Floors.Find(r=>r.ContainsPoint(Snap(pos.x),Snap(pos.z))).id;
                        }
                    }
                    PreviewFittedRoof(p,room,top);
                    return;
                }
                ghost=null;partEdit=null;proposedID=0;previewRoofSource=null;
                if(partID!=0)
                {
                    if(!moved || f.anchor!=0) return;
                    if(f.kind==FixtureKind.Roof && p.UsesRoofContour(f))
                    throw new LayoutError("屋顶跟着墙走。拖边缘箭头调出檐，或在详细参数里解除贴合。");
                int dx=a-sx,dz=b-sz;
                    if(dx==0 && dz==0) return;
                    f.x+=dx; f.z+=dz; f.endX+=dx; f.endZ+=dz;
                    partEdit=p.SetFixture(f);
                }
                else if(f.Frame) partEdit=FrameProposal(ray,top,pt,ref f);
                else
                {
                    var room=p.Floors.Find(r=>r.Profiled?r.ContainsPoint(a,b):a>=r.x0 && a<=r.x1 && b>=r.z0 && b<=r.z1);
                    if(f.kind==FixtureKind.Skirt) f.anchor=room.id;
                    f.x=dragging?sx:a;f.z=dragging?sz:b; f.endX=a;f.endZ=b;
                    if(f.kind==FixtureKind.Beam || f.kind==FixtureKind.Stairs)
                    {
                        if(!dragging) return;
                        if(f.kind==FixtureKind.Beam) SnapColumn(ray,ref f.endX,ref f.endZ);
                        if(!moved) return;
                    }
                    proposedID=p.SameSupport(f);
                    if(proposedID!=0)return;
                    partEdit=p.SetFixture(f);
                }
                CheckStairPreview(partEdit);
                proposedID=partID!=0?partID:partEdit.fixtures.Count>(p.fixtures?.Count??0)?partEdit.fixtures.Last().id:
                    f.anchor!=0?partEdit.fixtures.Find(k=>k.anchor==f.anchor).id:
                    partEdit.fixtures.FirstOrDefault(k=>!p.fixtures.Contains(k)).id;
                if(proposedID==0) {partEdit=null;return;}
                if(!top) ghost=FixtureMesh.Build(partEdit,partEdit.fixtures.Find(k=>k.id==proposedID),true,
                        f.kind==FixtureKind.Roof?FixtureMesh.Clearance(target):null);
            }
            catch(LayoutError ex) {partEdit=null;proposedID=0; if(dragging) ExplainConflict(ex);}
        }

        void PartInput(SceneView view,Event e,int id,int hit=0,float height=0)
        {
            if(dragging && (origin!=target.plan || e.type==EventType.Ignore))
            {Cancel();view.Repaint();return;}
            if(e.type==EventType.KeyDown && !EditorGUIUtility.editingTextField)
            {
                if(e.keyCode==KeyCode.Escape)
                {
                    if(dragging) {int key=partID;Release();FocusPart(key);} else ChangeMode(Mode.Smart);
                }
                else if(e.keyCode==KeyCode.Delete && !dragging && partID!=0) ErasePart();
                else if(e.keyCode==KeyCode.R && !e.alt && !e.control && !e.command && !dragging &&
                    CanRotate)RotatePart();
                else return;
                e.Use();view.Repaint();return;
            }
            if(e.alt && !dragging) return;
            if(e.type==EventType.Layout) {HandleUtility.AddDefaultControl(id);return;}
            if(e.type!=EventType.MouseMove && e.type!=EventType.MouseDown &&
                e.type!=EventType.MouseDrag && e.type!=EventType.MouseUp) return;
            bool begin=e.type==EventType.MouseDown, finish=e.type==EventType.MouseUp;
            if(begin && e.button==1 && !dragging) {ChoosePart(-1);e.Use();return;}
            if(e.button!=0 || begin && (GUIUtility.hotControl!=0 || Tools.viewToolActive || HandleUtility.nearestControl!=id)) return;
            var ray=SheetRay(e.mousePosition);
            bool top=Top(view);
            if(GripInput(view,e,id,top)) return;
            if(!dragging && e.type==EventType.MouseMove && partID!=0) view.Repaint();
            if(begin)
            {
                partY=0;
                if(partTool<0)
                {
                    partY=height;
                    FocusPart(hit);
                    if(hit==0 || draft.anchor!=0) {e.Use();return;}
                }
            }
            if(!dragging && !begin && (partTool<0 || e.type!=EventType.MouseMove)) return;
            var plane=new Plane(Vector3.up,Vector3.up*(partID!=0?partY:0));
            bool projected=plane.Raycast(ray,out float t) && t<5000;
            bool faceTool=!top && (draft.Frame || partID==0 && draft.kind==FixtureKind.Roof);
            if(!projected && !faceTool)
            {
                if(finish && dragging) Release();
                ghost=null;return;
            }
            var pt=projected?ray.GetPoint(t):ray.origin;
            if(begin)
            {
                down=e.mousePosition; sx=Snap(pt.x);sz=Snap(pt.z);
                if(partID==0 && draft.kind==FixtureKind.Beam) SnapColumn(ray,ref sx,ref sz);
                gesture=Mode.Parts; origin=target.plan; dragging=true; hot=id;GUIUtility.hotControl=id;
            }
            if(dragging && (hot!=id || GUIUtility.hotControl!=id)) return;
            bool moved=dragging && (down-e.mousePosition).sqrMagnitude>=16;
            ProposePart(ray,top,pt,moved);
            if(!dragging) {view.Repaint();return;}
            if(finish)
            {
                var next=partEdit;
                int key=proposedID;
                Release(); partEdit=null;
                if(next==null && key!=0 && partID==0)
                    FocusPart(key);
                else if(next!=null && SafeEdit(()=>next,"编辑"+PartNames[(int)draft.kind]))
                {
                    bool repeat=draft.kind==FixtureKind.Roof && roomRoof && !moved;
                    if((e.shift || repeat) && partID==0) ghost=null;
                    else FocusPart(key);
                }
                else if(next==null && partID==0 && error==null) error="请按住左键拖出长度后松手。";
            }
            e.Use();Repaint();view.Repaint();
        }
    }
}
