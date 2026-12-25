using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        struct FaceHit
        {
            public Block block;
            public Vector3 point;
            public int axis;
            public bool positive;
            public bool Valid => block.source!=0;
            public bool Solid => block.kind==Part.Solid;
            public Vector3 Axis => axis==0?Vector3.right:axis==1?Vector3.up:Vector3.forward;
        }

        static Bounds BoundsOf(Block b)
        {
            var min = new Vector3(b.x0,b.y0,b.z0)*.001f;
            var max = new Vector3(b.x1,b.y1,b.z1)*.001f;
            return new Bounds((min+max)*.5f,max-min);
        }

        // Only pick geometry owned by this document. The ray and the visible solids
        // use the same coordinates, including the gaps where doors were cut.
        FaceHit Surface(Ray ray,bool top)
        {
            float nearest=float.PositiveInfinity;
            FaceHit result=default;
            for(int index=0;index<blocks.Length;index++)
            {
                var b=blocks[index];
                if(b.kind==Part.Infill || b.kind==Part.Ceiling || b.kind==Part.Floor || !top && SectionBlock(b))continue;
                if(top && (b.kind!=Part.Solid || b.y1<0 || b.y1==0 && mode!=Mode.Box && solidId!=b.source))continue;
                if(b.Shaped)
                {
                    if(index>=target.owned.Count || !target.owned[index]) continue;
                    var body=target.owned[index].GetComponent<MeshCollider>();
                    if(body && body.Raycast(SiteRay(ray),out var hit,nearest))
                    {
                        nearest=hit.distance;
                        result=new FaceHit{block=b,point=SiteLocal(hit.point),axis=1,positive=true};
                        if(b.kind==Part.Wall && Mathf.Abs(hit.normal.y)<.5f)
                        {
                            var w=target.plan.GetWall(b.source);
                            var q=new PlanPoint(result.point.x*1000,result.point.z*1000);
                            var n=w.vertical?w.NormalDir:w.Direction(w.Project(q)).Left;
                            var normal=SheetDir(hit.normal);double dot=normal.x*n.x+normal.z*n.z;
                            if(Math.Abs(dot)>.9){result.axis=w.vertical?0:2;result.positive=dot>0;}
                        }
                    }
                    continue;
                }
                var bounds=BoundsOf(b);
                if (!bounds.IntersectRay(ray,out float t) || t<=0 || t>=nearest) continue;
                Vector3 p=ray.GetPoint(t), d=p-bounds.center;
                Vector3 local=new Vector3(Mathf.Abs(d.x)/bounds.extents.x,Mathf.Abs(d.y)/bounds.extents.y,
                    Mathf.Abs(d.z)/bounds.extents.z);
                int axis=local.x>local.y ? 0:1;
                if (local.z>local[axis]) axis=2;
                nearest=t;
                result=new FaceHit {block=b,point=p,axis=axis,positive=d[axis]>0};
            }
            // When editing doors, pick the empty portal before a wall across the room.
            if(!top && mode==Mode.Door)
            foreach(var d in target.plan.openings)
            {
                if(openFrames.Contains(d.id))continue;
                var w=target.plan.GetWall(d.wall);
                if(w.free)
                {
                    if(HitCourse(ray,w,d.Left,d.Right,0,d.height,0,Layout.Thickness*.001f,out var len) && len<nearest)
                    {
                        nearest=len;
                        result=new FaceHit{block=new Block{kind=Part.Wall,source=w.id,form=Form.Polygon},point=ray.GetPoint(len),axis=2};
                    }
                    continue;
                }
                var normal=w.vertical?Vector3.right:Vector3.forward;
                if(!new Plane(normal,At(w,w.a)).Raycast(ray,out float t) || t>=nearest) continue;
                Vector3 p=ray.GetPoint(t);
                float along=(w.vertical?p.z:p.x)*1000f-w.a;
                if(along<d.Left || along>d.Right || p.y<0 || p.y*1000f>d.height) continue;
                int a=w.a+d.Left, b=w.a+d.Right;
                var portal=w.vertical
                    ? new Block(Part.Wall,w.id,w.line-1,0,a,w.line+1,d.height,b)
                    : new Block(Part.Wall,w.id,a,0,w.line-1,b,d.height,w.line+1);
                nearest=t;
                result=new FaceHit {block=portal,point=p,axis=w.vertical?0:2,positive=Vector3.Dot(ray.direction,normal)<0};
            }
            return result;
        }


        static bool Top(SceneView view) => view.orthographic && (view.rotation*Vector3.forward).y<-.999f;

        // Measure displacement on the projected normal. End-on faces use vertical
        // screen movement so the drag remains controllable when the axis projects to a dot.
        int AxisDrag(Vector3 position, Vector3 axis, Vector2 mouse)
        {
            Vector2 vector=HandleUtility.WorldToGUIPoint(position+axis)-HandleUtility.WorldToGUIPoint(position);
            if (vector.sqrMagnitude<36)
                return Snap((down.y-mouse.y)*HandleUtility.GetHandleSize(position)/80f);
            if(mode==Mode.Box || studio && gesture==Mode.Push && !pressed.Solid)
            {
                // Project both rays onto the same plane through the grabbed axis.
                // Pixels per metre change with depth in a perspective camera.
                var from=SheetRay(down);
                var to=SheetRay(mouse);
                var n=from.direction-axis*Vector3.Dot(from.direction,axis);
                if(n.sqrMagnitude>.001f)
                {
                    var plane=new Plane(n,position);
                    if(plane.Raycast(from,out float a) && plane.Raycast(to,out float b) && b<1000)
                        return Snap(Vector3.Dot(to.GetPoint(b)-from.GetPoint(a),axis));
                }
            }
            return Snap(HandleUtility.CalcLineTranslation(down,mouse,position,axis));
        }

        Wall PlanWall(Vector3 pt)=>Pick(target.plan,Mathf.RoundToInt(pt.x*1000),Mathf.RoundToInt(pt.z*1000),Layout.Half);

        bool Locate(SceneView view, Event e, out Wall near)
        {
            near=default;
            var plan=target.plan;
            var ray=SheetRay(e.mousePosition);
            bool top=Top(view);
            if (!dragging)
            {
                hover=mode==Mode.Split || mode==Mode.Room ? default : Surface(ray,top);
                if(hover.Solid && (mode==Mode.Door || top && mode==Mode.Smart && PlanWall(hover.point).id!=0)) hover=default;
                PickCut(ray,top,e.mousePosition);
            }
            if (dragging && gesture==Mode.Push)
            {
                Vector3 axis=pressed.Solid?pressed.Axis:WallAxis(plan.GetWall(wall));
                delta=(e.mousePosition-down).sqrMagnitude<16 ? 0 : AxisDrag(pressed.point,axis,e.mousePosition);
                // A tiny movement at a pinned junction cannot make a valid return wall.
                // Hold the junction in place until the pointer clears one wall thickness.
                if(!pressed.Solid)delta=plan.SnapWallDelta(wall,delta);
                if(top && pressed.Solid && pressed.axis==1)
                {
                    // In plan view slide the footprint rather than pulling its invisible height.
                    if (!new Plane(Vector3.up,Vector3.zero).Raycast(ray,out float t)) return false;
                    var q=ray.GetPoint(t);
                    x=Snap(q.x); z=Snap(q.z);
                }
                return true;
            }
            if (dragging && gesture==Mode.Cut)
            {
                if(cutDrag==CutDrag.Depth) return true;
                var plane=new Plane(pressed.Axis,pressed.point);
                if (!plane.Raycast(ray,out float hit)) return false;
                pointer=ray.GetPoint(hit);
                return true;
            }
            if (dragging && gesture==Mode.Door && !top)
            {
                var w=plan.GetWall(wall);
                var plane=w.free?new Plane(Vector3.up,pressed.point):new Plane(w.vertical?Vector3.right:Vector3.forward,pressed.point);
                if(!plane.Raycast(ray,out float hit)) return false;
                pointer=ray.GetPoint(hit);
            }
            else if (!dragging && hover.Valid && !top) pointer=hover.point;
            else
            {
                if (!new Plane(Vector3.up,Vector3.zero).Raycast(ray,out float t) || t>5000) return false;
                pointer=ray.GetPoint(t);
            }
            int px=Mathf.RoundToInt(pointer.x*1000), pz=Mathf.RoundToInt(pointer.z*1000);
            x=Snap(pointer.x); z=Snap(pointer.z);
            int reach=Mathf.Clamp(Mathf.RoundToInt(HandleUtility.GetHandleSize(pointer)*100),80,220);
            if (!dragging && hover.Valid && (hover.block.kind==Part.Wall || hover.block.kind==Part.Lintel))
                near=plan.GetWall(hover.block.source);
            else if (!hover.Solid || dragging)
                near=Pick(plan,px,pz,reach);
            if(!top && openSides.Contains(near.id))near=default;
            if (mode==Mode.Split || mode==Mode.Room || mode==Mode.Smart || dragging && gesture==Mode.Room)
            {
                if(near.id!=0 && !near.free)
                {
                    if(near.vertical) x=near.line; else z=near.line;
                }
                foreach(var c in plan.corners)
                    if(Math.Abs(px-c.x)<=reach && Math.Abs(pz-c.z)<=reach)
                    { x=c.x; z=c.z; break; }
            }
            if(studio && top)AlignPlan(plan,px,pz,e);
            if(mode==Mode.Split && near.free && !e.control && !e.command)
            {
                var foot=near.At(near.Project(new PlanPoint(px,pz)));
                if((foot-near.P).Length<reach)foot=near.P;
                if((foot-near.Q).Length<reach)foot=near.Q;
                x=foot.X;z=foot.Z;alignX=alignZ=null;
            }
            if(FixedRoom && dragging && gesture==Mode.Room)
            {
                bool click=(e.mousePosition-down).sqrMagnitude<16;
                x=sx+(!click && px<sx-30?-roomWidth:roomWidth);
                z=sz+(!click && pz<sz-30?-roomDepth:roomDepth);
                alignX=alignZ=null;
            }
            return true;
        }

        void SceneGUI(SceneView view)
        {
            if(flyControl!=0 && flyView==view && (Event.current.isKey || Event.current.isMouse || Event.current.type==EventType.Used))return;
            if(SiteInput(view))return;
            if(!target || EditorApplication.isPlayingOrWillChangePlaymode ||
                target.gameObject.scene!=SceneManager.GetActiveScene()) return;
            using(var scope=new Handles.DrawingScope(SheetMatrix)) SheetGUI(view);
        }

        void SheetGUI(SceneView view)
        {
            Event e=Event.current;
            if(wallOffer==null && SaveShortcut(e))return;
            if(e.type==EventType.Repaint && mode!=Mode.Select && !roam) DrawScene(view);
            int id=GUIUtility.GetControlID("NaRoomPlan".GetHashCode(),FocusType.Passive);
            if(wallOffer!=null){WallChoiceGUI(view,e,id);return;}
            if(studio && !roam ? StudioBar(view,e,id) : DrawBar(view,e,id)) return;
            if(!roam && mode!=Mode.Select && EditKeys(view,e))return;
            if(mode==Mode.Divide && !roam){DivideInput(view,e,id);return;}
            if(!roam && SwapInput(view,e,id))return;
            if(roam) { RoamKeys(view,e); return; }
            if(mode==Mode.Select) return;
            if(studio && CurveInput(view,e,id))return;
            if(CoatingInput(view,e,id) || SelectionInput(view,e,id)) return;
            if(mode==Mode.Furniture) {FurnitureInput(view,e,id);return;}
            if(mode==Mode.Parts) { PartInput(view,e,id); return; }
            if ((dragging || lifting) && (origin!=target.plan || e.type==EventType.Ignore))
            { Cancel(); view.Repaint(); return; }
            if(e.type==EventType.KeyDown && !EditorGUIUtility.editingTextField)
            {
                if(e.keyCode==KeyCode.Escape)
                {
                    bool active=dragging||lifting||chain;
                    Cancel(); error=hint=null; selected=solidId=cutSelection=0;
                    if(!active) ChangeMode(Mode.Smart);
                }
                else if(dragging || lifting) return;
                else if(e.keyCode==KeyCode.Delete && (solidId!=0 || selected!=0 || cutSelection!=0)) DeleteSelection();
                else return;
                e.Use(); view.Repaint(); Repaint(); return;
            }
            if(e.alt && !dragging) return;
            if(e.type==EventType.Layout) { HandleUtility.AddDefaultControl(id); return; }
            if(e.type!=EventType.MouseDown && e.type!=EventType.MouseMove &&
                e.type!=EventType.MouseDrag && e.type!=EventType.MouseUp) return;
            if(e.type==EventType.MouseDown && e.button==1 && (chain || lifting || dragging && mode==Mode.Box))
            {
                if(mode==Mode.Box) {Cancel();error=null;} else ChangeMode(Mode.Smart);
                e.Use();view.Repaint();return;
            }
            if(mode==Mode.Box && (!dragging || gesture==Mode.Box) && BoxInput(view,e,id)) return;
            if(!Locate(view,e,out var near))
            {
                if(dragging && e.type==EventType.MouseUp) Cancel();
                return;
            }
            if(e.type==EventType.MouseMove && !dragging)
            {
                wall=near.id;
                if(chain) PreviewStroke();
                view.Repaint();
                return;
            }
            if(e.type==EventType.MouseDown && GUIUtility.hotControl==0 && HandleUtility.nearestControl==id)
            {
                if(e.button==1 && mode==Mode.Door && near.id!=0)
                {
                    int key=DoorAt(target.plan,near,x,z);
                    if(key!=0)
                    {
                        SafeEdit(()=>target.plan.CloseDoor(key),"封闭门洞");
                        e.Use();
                    }
                    return;
                }
                if(e.button!=0 || Tools.viewToolActive) return;
                if(chain)
                {
                    PreviewStroke();
                    if(preview!=null && preview!=origin)
                    {
                        var end=StrokeEnd();
                        int before=target.plan.rooms.Count;
                        if(SafeEdit(()=>preview,"画墙"))
                        {
                            sx=end.x; sz=end.y;
                            origin=target.plan; preview=null;
                            if(origin.rooms.Count>before) ChangeMode(Mode.Smart);
                        }
                    }
                    e.Use(); view.Repaint(); return;
                }
                int priorWall=selected;
                wall=near.id; selected=solidId=door=cutSelection=0;
                error=hint=null;
                gesture=mode;
                if(studio && mode==Mode.Smart && cutHover==0 && !hover.Solid && (wall==0 || priorWall!=wall && !e.shift))
                {
                    // Blank drags never author geometry. First press only arms this wall.
                    selected=wall;
                    partitionWall=0;
                    e.Use();Repaint();view.Repaint();return;
                }
                if(mode==Mode.Smart) gesture=cutHover!=0?Mode.Cut:hover.Solid || wall!=0 ? Mode.Push : Mode.Room;
                if(mode==Mode.Box) gesture=Mode.Push;
                if((gesture==Mode.Push && !hover.Solid || gesture==Mode.Door) && wall==0)
                { error="请点在墙面上。"; Repaint(); return; }
                if(gesture==Mode.Cut && !BeginCut(Top(view),e.control))
                { e.Use(); Repaint(); view.Repaint(); return; }
                pressed=hover;
                if(!pressed.Valid || Top(view) && gesture!=Mode.Cut) pressed.point=pointer;
                if(gesture==Mode.Door) door=DoorAt(target.plan,near,x,z);
                if(gesture==Mode.Push)
                {
                    if(pressed.Solid) solidId=pressed.block.source;
                    else selected=wall;
                    keepPartition=studio && !pressed.Solid && near.Exterior && (e.shift || near.id==partitionWall);
                }
                extrude=e.shift && pressed.Solid;
                delta=0; sx=x; sz=z; down=e.mousePosition;
                origin=target.plan; dragging=true; hot=id; GUIUtility.hotControl=id;
                if(FixedRoom){x=sx+roomWidth;z=sz+roomDepth;}
            }
            if(!dragging || hot!=id || GUIUtility.hotControl!=id || e.button!=0) return;
            bool finish=e.type==EventType.MouseUp;
            if(finish && gesture==Mode.Split && sx==x && sz==z)
            {
                Release(); chain=true; origin=target.plan; hint="继续点击落墙，右键结束";
            }
            else Attempt(finish,view);
            e.Use(); view.Repaint(); Repaint();
        }

        bool SafeEdit(Func<Layout> edit,string action,bool decorOnly=false)
        {
            try { Commit(edit(),action,decorOnly); Repaint(); return true; }
            catch(LayoutError ex) { ExplainConflict(ex); Repaint(); SceneView.RepaintAll(); return false; }
        }

        void DeleteSelection()
        {
            if(cutSelection!=0)
            {
                if(SafeEdit(()=>target.plan.RemoveCut(cutSelection),"填回洞口")) cutSelection=cutHover=0;
                return;
            }
            if(solidId==0 && selected==0) return;
            if(SafeEdit(()=>solidId!=0 ? target.plan.RemoveSolid(solidId) : target.plan.RemoveWall(selected),
                solidId!=0?"删除白盒":"拆墙")) selected=solidId=0;
        }

        Vector2Int StrokeEnd()
        {
            int dx=x-sx,dz=z-sz;
            bool fine=Event.current!=null && (Event.current.control || Event.current.command);
            if(!fine && origin!=null && !origin.walls.Exists(w=>w.Distance(new PlanPoint(x,z))<1))
            {
                int tolerance=Math.Min(160,Math.Max(Math.Abs(dx),Math.Abs(dz))/16);
                if(Math.Abs(dx)<=tolerance)return new Vector2Int(sx,z);
                if(Math.Abs(dz)<=tolerance)return new Vector2Int(x,sz);
                if(Math.Abs(Math.Abs(dx)-Math.Abs(dz))<tolerance)return new Vector2Int(x,sz+Math.Sign(dz)*Math.Abs(dx));
            }
            return new Vector2Int(x,z);
        }
        Layout Stroke()
        {
            var end=StrokeEnd();
            return origin.DrawSegment(sx,sz,end.x,end.y);
        }
        void PreviewStroke()
        {
            preview=null; error=null;
            if(sx==x && sz==z) return;
            try { preview=Stroke(); } catch(LayoutError ex) { ExplainConflict(ex); }
        }

        void Attempt(bool finish,SceneView view)
        {
            error=null; preview=null;wallItems=null;
            try
            {
                preview=Propose(Top(view));
                if(!finish) return;
                if (preview!=null && preview!=origin)
                {
                    if(OfferWallChoice(view))return;
                    int cutId=gesture==Mode.Cut ? (initialCut.id!=0?initialCut.id:preview.cuts.Last().id) : 0;
                    Commit(preview,Names[(int)gesture]);
                    if(gesture==Mode.Cut) { cutSelection=cutId; cutHover=0; }
                    else if(mode==Mode.Box)
                    {
                        if(extrude) solidId=preview.solids.Last().source;
                    }
                    else if(mode!=Mode.Smart && mode!=Mode.Push && !(mode==Mode.Door && door!=0)) ChangeMode(Mode.Smart);
                }
            }
            catch(LayoutError ex) { ExplainConflict(ex); }
            finally
            {
                if(finish) { lifting=false; Release(); }
                Repaint(); view.Repaint();
            }
        }

        int DoorCenter(Wall w,Opening existing)
        {
            if(existing.id==0) return w.Along(x,z);
            return w.a+existing.offset+(dragging?w.Along(x,z)-w.Along(sx,sz):0);
        }

        Layout Propose(bool top)
        {
            if(gesture==Mode.Push)
            {
                if(!pressed.Solid)
                {
                    var next=studio && !origin.HasShapes?FurniturePlacement.MoveWall(origin,wall,delta,out wallItems):origin.Push(wall,delta);
                    if(!keepPartition || delta==0)return next;
                    var edge=origin.GetWall(wall);
                    if(delta<0?edge.minus!=0:edge.plus!=0)throw new LayoutError("请向房间外侧拖动，向内缩请先选「扩大原房间」。");
                    if(Math.Abs(delta)<Layout.MinRoom)throw new LayoutError("隔间进深至少 50 厘米，请再向外拖一点。");
                    return next.KeepPartition(edge);
                }
                if(top) return origin.Slide(solidId,x-sx,z-sz);
                return origin.Face(solidId,pressed.axis,pressed.positive,delta,extrude);
            }
            if(gesture==Mode.Cut) return ProposeCut();
            if(gesture==Mode.Door)
            {
                var w=origin.GetWall(wall);
                var existing=origin.openings.Find(d=>d.id==door);
                int center=DoorCenter(w,existing);
                if(door!=0 && center==w.a+existing.offset) return origin;
                return origin.Door(wall,center,door==0?width:existing.width,door==0?2100:existing.height,door);
            }
            if (sx==x && sz==z) return origin;
            if(gesture==Mode.Split) return Stroke();
            if(CircleRoom)return origin.CircleRoom(sx,sz,CircleRadius);
            if(sx==x || sz==z) return origin;
            return gesture==Mode.Void?origin.Void(sx,sz,x,z):origin.Add(sx,sz,x,z);
        }
    }
}
