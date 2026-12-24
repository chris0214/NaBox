using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        void Badge(Vector3 world,string text,Color bg)
        {
            Vector2 point=HandleUtility.WorldToGUIPoint(world);
            if(point.y<73) return;
            Handles.BeginGUI();
            float width=Caption.CalcSize(new GUIContent(text)).x+24;
            var rect=new Rect(point.x-width*.5f,point.y-13,width,26);
            EditorGUI.DrawRect(rect,bg);
            DrawText(rect,text,Caption);
            Handles.EndGUI();
        }

        static void PaintFace(Block b,int axis,bool positive,Color tint)
        {
            var bound=BoundsOf(b);
            var point=bound.min;
            if(positive) point[axis]=bound.max[axis];
            int u=(axis+1)%3,v=(axis+2)%3;
            Vector3 du=Vector3.zero,dv=Vector3.zero;
            du[u]=bound.size[u]; dv[v]=bound.size[v];
            Handles.color=Color.white;
            Handles.DrawSolidRectangleWithOutline(new[]{point,point+du,point+du+dv,point+dv},
                new Color(tint.r,tint.g,tint.b,.32f),tint);
        }

        static void Sheet(int x0,int z0,int x1,int z1,Color tint)
        {
            // Grid and outlines leave a translucent Handles.color behind. Reset it
            // before filling every slab so 3D shadows can't tint the plan.
            Handles.color=Color.white;
            Handles.DrawSolidRectangleWithOutline(new[]{Pos(x0,z0),Pos(x0,z1),Pos(x1,z1),Pos(x1,z0)},tint,Color.clear);
        }

        static void PlanFill(int[] path,Color fill)
        {
            // Concave floor and wall ribbons need more than one convex fill.
            var xs=Enumerable.Range(0,path.Length/2).Select(i=>path[i*2]).Distinct().OrderBy(x=>x).ToArray();
            var pairs=new System.Collections.Generic.List<Vector2>();
            Handles.color=fill;
            for(int k=1;k<xs.Length;k++)
            {
                pairs.Clear();
                int l=xs[k-1],r=xs[k];
                for(int i=0;i<path.Length;i+=2)
                {
                    int j=(i+2)%path.Length;
                    if(Math.Min(path[i],path[j])>l || Math.Max(path[i],path[j])<r)continue;
                    float Z(int x)=>path[i+1]+(path[j+1]-path[i+1])*((x-path[i])/(float)(path[j]-path[i]));
                    pairs.Add(new Vector2(Z(l),Z(r)));
                }
                pairs.Sort((a,b)=>(a.x+a.y).CompareTo(b.x+b.y));
                for(int i=1;i<pairs.Count;i+=2)
                {
                    var a=pairs[i-1];var b=pairs[i];
                    Vector3 V(int x,float z)=>new Vector3(x,0,z)*.001f;
                    Handles.DrawAAConvexPolygon(V(l,a.x),V(l,b.x),V(r,b.y),V(r,a.y));
                }
            }
        }

        // Draw from the very same slab / opening data as the 3D builder. Omit
        // lintels so a doorway stays readable when looking directly down.
        void DrawPlan(Layout plan)
        {
            foreach(var slab in plan.Floors)
            {
                bool even=plan.rooms.FindIndex(r=>r.id==slab.id)%2==0;
                var tint=studio?PlanFloor(plan,slab.id):even
                    ? new Color(.96f,.93f,.86f) : new Color(.85f,.92f,.95f);
                if(slab.Profiled)PlanFill(slab.contour,tint);else Sheet(slab.x0,slab.z0,slab.x1,slab.z1,tint);
            }
            foreach(var b in plan==target.plan?blocks:Block.Build(plan))
            {
                if(b.y0<Layout.Height && (!b.Shaped || b.y0==0) && (b.kind==Part.Wall || b.kind==Part.Joint))
                    {
                    var tint=new Color(.10f,.21f,.31f);
                    if(b.Shaped)PlanFill(b.path,tint);else Sheet(b.x0,b.z0,b.x1,b.z1,tint);
                }
                if(b.kind==Part.Solid && (b.y1>0 || b.source==solidId || mode==Mode.Box && b.y1==0))
                {
                    var t=b.source==solidId?Warm:new Color(.23f,.54f,.56f);
                    if(b.Shaped)
                    {
                        var box=BoundsOf(b);
                        var line=ProfileMesh.Footprint(b).Select(p=>box.center+Quaternion.Euler(0,b.yaw,0)*
                            new Vector3((p.x-.5f)*box.size.x,0,(p.y-.5f)*box.size.z)).ToList();
                        line.Add(line[0]);Handles.color=t;Handles.DrawAAPolyLine(5,line.ToArray());
                        continue;
                    }
                    Sheet(b.x0,b.z0,b.x1,b.z1,t);
                    Handles.color=new Color(.07f,.3f,.34f);
                    Handles.DrawAAPolyLine(2,Pos(b.x0,b.z0),Pos(b.x1,b.z0),Pos(b.x1,b.z1),Pos(b.x0,b.z1),Pos(b.x0,b.z0));
                }
            }
            foreach(var hole in plan.floorGaps.Concat(plan.CeilingGaps()))
            {
                var fill=new Color(.14f,.23f,.31f,.48f);
                if(hole.id==0)
                {
                    // Stair flights share a single fill, even across a landing.
                    // Keep the diagonal cross only for hand-drawn voids.
                    var points=hole.Profiled?Enumerable.Range(0,hole.contour.Length/2)
                        .Select(i=>Pos(hole.contour[i*2],hole.contour[i*2+1])).ToArray():
                        new[]{Pos(hole.x0,hole.z0),Pos(hole.x1,hole.z0),Pos(hole.x1,hole.z1),Pos(hole.x0,hole.z1)};
                    Handles.color=fill;Handles.DrawAAConvexPolygon(points);
                    continue;
                }
                Sheet(hole.x0,hole.z0,hole.x1,hole.z1,fill);
                Handles.color=Warm;
                Handles.DrawLine(Pos(hole.x0,hole.z0),Pos(hole.x1,hole.z1));
                Handles.DrawLine(Pos(hole.x1,hole.z0),Pos(hole.x0,hole.z1));
            }
            if (plan.corners.Count<2) return;
            int l=plan.corners.Min(c=>c.x),r=plan.corners.Max(c=>c.x);
            int tMax=plan.corners.Max(c=>c.z),bottom=plan.corners.Min(c=>c.z);
            foreach(var w in plan.walls.Where(w=>w.bow!=0))
            foreach(var q in w.Samples())
            {
                l=Math.Min(l,q.X);r=Math.Max(r,q.X);bottom=Math.Min(bottom,q.Z);tMax=Math.Max(tMax,q.Z);
            }
            if(studio){PlanDimensions(plan,l,r,bottom,tMax);return;}
            float gap=HandleUtility.GetHandleSize(Pos(l,tMax))*.47f;
            void Measure(Vector3 a,Vector3 b,Vector3 n)
            {
                if((b-a).magnitude<gap*2.6f) return;
                var start=a+gap*n; var end=b+gap*n;
                Handles.color=new Color(.65f,.81f,.86f,.85f);
                Handles.DrawLine(start,end);
                Handles.DrawLine(a+.1f*gap*n,start+.2f*gap*n);
                Handles.DrawLine(b+.1f*gap*n,end+.2f*gap*n);
                Badge((start+end)*.5f,$"{(b-a).magnitude:0.###} m",Ink);
            }
            Measure(Pos(l,tMax),Pos(r,tMax),Vector3.forward);
            Measure(Pos(l,bottom),Pos(l,tMax),Vector3.left);
        }

        // Try the centre, then the two clear bands above and below. Keep a
        // doorway or a small piece of furniture visible in preference to a label.
        void RoomLabel(Layout plan,Room room,int number)
        {
            var r=plan.Interior(room);
            var size=HandleUtility.WorldToGUIPoint(Pos(r.x1,r.z1))-HandleUtility.WorldToGUIPoint(Pos(r.x0,r.z0));
            float sx=Math.Abs(size.x),sz=Math.Abs(size.y);
            if(sx<(studio?54:80) || sz<(studio?30:40)) return;
            string area=$"{plan.FloorArea(room)/1e6:0.##} m²";
            string full=studio?$"房间 {number}   {area}":$"{(r.x1-r.x0)*.001f:0.##} × {(r.z1-r.z0)*.001f:0.##} m    {area}";
            bool TryLabel(string text)
            {
                int cx=(r.x0+r.x1)/2;
                var style=studio?U.Style(U.Text,13):Caption;
                float dx=(style.CalcSize(new GUIContent(text)).x*.5f+(studio?6:17))*(r.x1-r.x0)/sx;
                float dz=(studio?12:18)*(r.z1-r.z0)/sz;
                if(cx-dx<=r.x0+Layout.Half || cx+dx>=r.x1-Layout.Half) return false;
                int middle=(r.z0+r.z1)/2,step=(r.z1-r.z0)/4;
                int inset=Layout.Half+Mathf.CeilToInt(dz*1.5f);
                int side=(r.x1-r.x0)/4;
                var gaps=plan.floorGaps.Concat(plan.CeilingGaps()).ToArray();
                int edge=Layout.Half+Mathf.CeilToInt(dx)+30;
                var candidates=new[]{cx,cx-side,cx+side,cx-side/2,cx+side/2,r.x1-edge,r.x0+edge};
                foreach(int z in new[]{middle,middle-step,middle+step,r.z0+inset,r.z1-inset,middle-step*3/2,middle+step*3/2})
                foreach(int x in candidates)
                {
                    if(z-dz<r.z0+Layout.Half || z+dz>r.z1-Layout.Half) continue;
                    if(x-dx<r.x0+Layout.Half || x+dx>r.x1-Layout.Half)continue;
                    if(r.Profiled && (!r.ContainsPoint((int)(x-dx),(int)(z-dz)) || !r.ContainsPoint((int)(x+dx),(int)(z+dz)) ||
                        !r.ContainsPoint((int)(x-dx),(int)(z+dz)) || !r.ContainsPoint((int)(x+dx),(int)(z-dz))))continue;
                    if(gaps.Any(g=>g.x0<x+dx && g.x1>x-dx && g.z0<z+dz && g.z1>z-dz))continue;
                    if(plan.solids.Any(s=>s.y1>0 && s.x0<x+dx && s.x1>x-dx && s.z0<z+dz && s.z1>z-dz)) continue;
                    if(studio && !HidePlanFurniture && plan.decor.Any(f=>{
                        var b=FurnitureCard.BoundsOf(f);
                        return b.min.x*1000<x+dx && b.max.x*1000>x-dx && b.min.z*1000<z+dz && b.max.z*1000>z-dz;
                    }))continue;
                    bool blocked=false;
                    foreach(var door in plan.openings)
                    {
                        if(studio && plan.fixtures.Any(f=>f.Frame && f.anchor==door.id && (f.style==0 || f.craft==Craft.Kyoto)))continue;
                        var w=plan.GetWall(door.wall);
                        int u=w.Along(x,z),n=w.Normal(x,z);
                        float along=w.vertical?dz:dx,normal=w.vertical?dx:dz;
                        if(u+along>w.a+door.Left && u-along<w.a+door.Right &&
                            n+normal>w.line && n-normal<w.line+door.width)
                        { blocked=true; break; }
                    }
                    if(blocked) continue;
                    if(studio)PlanStamp(Pos(x,z),text,U.Text,PlanFloor(plan,r.id),13,true);
                    else Badge(Pos(x,z),text,Ink);
                    return true;
                }
                return false;
            }
            if(!studio && room.Area!=r.Area || !TryLabel(full)) TryLabel(area);
        }

        void DrawGrid(SceneView view)
        {
            bool drafting=studio && Top(view);
            if(drafting && !showPlanGrid)return;
            float step=grid*.001f;
            float span=Mathf.Clamp(view.size*1.7f,4,100);
            if(drafting)
            {
                float pixel=PlanPixel();
                step=.01f;
                while(step<8*pixel || span/step>180)step*=10;
                if(step>20*pixel && span/step<80)step*=.5f;
            }
            else while(span/step>64) step*=2;
            var p=view.pivot;
            int count=Mathf.CeilToInt(span/step);
            int cx=Mathf.RoundToInt(p.x/step),cz=Mathf.RoundToInt(p.z/step);
            for(int i=-count;i<=count;i++)
            {
                float gx=(cx+i)*step,gz=(cz+i)*step;
                Handles.color=new Color(.48f,.64f,.73f,(cx+i)%5==0?.29f:.095f);
                Handles.DrawLine(new Vector3(gx,0,p.z-span),new Vector3(gx,0,p.z+span));
                Handles.color=new Color(.48f,.64f,.73f,(cz+i)%5==0?.29f:.095f);
                Handles.DrawLine(new Vector3(p.x-span,0,gz),new Vector3(p.x+span,0,gz));
            }
        }

        void DrawScene(SceneView view)
        {
            bool top=Top(view);
            var plan=wallOffer!=null?(wallOffer.showPartition?wallOffer.separate:wallOffer.expanded):preview??target.plan;
            // Preview the stair opening and the stair from the same drawing.
            bool previewPart=top && mode==Mode.Parts && partEdit!=null && (draft.Frame || CanRotate) && (dragging || stagingPart);
            if(previewPart)plan=partEdit;
            var depth=Handles.zTest;
            var color=Handles.color;
            try
            {
                Handles.zTest=top?CompareFunction.Always:CompareFunction.LessEqual;
                // Paper belongs to the plan. In perspective the scene keeps
                // its own background, regardless of the viewing angle.
                if(studio && top)
                {
                    var p=view.pivot-StoreyOffset;
                    int d=Mathf.CeilToInt(view.size*4000+1000);
                    Sheet((int)(1000*p.x)-d,(int)(1000*p.z)-d,(int)(1000*p.x)+d,(int)(1000*p.z)+d,StudioUI.Canvas);
                }
                if(studio && !top && (modelGrid || DrawingOnGround) && (isolate || !target.below))
                {
                    using(var scope=new Handles.DrawingScope(Matrix4x4.Translate(StoreyOffset-Vector3.up*.11f)))DrawGrid(view);
                }
                else if(top || !studio && DrawingOnGround)DrawGrid(view);
                Handles.zTest=CompareFunction.Always;
                var tint=error==null?Accent:Bad;
                bool changing=dragging || chain || lifting;
                if(top)
                {
                    DrawPlan(plan);
                    if(!HidePlanFurniture)DrawFurniturePlan(plan);
                    if(studio)PlanGuides();
                    if(studio && dragging && origin!=null && gesture==Mode.Push && !pressed.Solid && wall!=0)
                    {
                        var old=origin.GetWall(wall);
                        Handles.color=Active;
                        var points=WallLine(old);
                        for(int i=1;i<points.Length;i++)Handles.DrawDottedLine(points[i-1],points[i],5);
                    }
                    foreach(var w in plan.walls)
                    {
                        bool hotWall=(wall!=0?wall:selected)==w.id;
                        Color edge=hotWall?(studio?Guide:Warm):studio?Blueprint:w.Shared?Active:new Color(.10f,.21f,.31f);
                        float weight=studio?(hotWall?6:w.Shared?2:3):hotWall?8:6;
                        if(w.free)
                        {
                            int cursor=w.a;
                            Handles.color=edge;
                            foreach(var d in plan.openings.Where(o=>o.wall==w.id).OrderBy(o=>o.offset))
                            {
                                if(cursor<d.Left)Handles.DrawAAPolyLine(weight,Course(w,cursor,d.Left));
                                cursor=d.Right;
                                if(plan.fixtures.Exists(f=>f.anchor==d.id))continue;
                                var arm=WallNormal(w,d.Left);
                                Handles.DrawLine(At(w,d.Left),At(w,d.Left)+arm*d.width*.001f,2);
                                Handles.DrawWireArc(At(w,d.Left),Vector3.up,arm,90,d.width*.001f);
                            }
                            if(cursor<w.b)Handles.DrawAAPolyLine(weight,Course(w,cursor,w.b));
                            continue;
                        }
                        int start=w.a;
                        foreach(var d in plan.openings.Where(o=>o.wall==w.id).OrderBy(o=>o.offset))
                        {
                            Handles.color=edge;
                            var hinge=At(w,w.a+d.Left);
                            Handles.DrawAAPolyLine(weight,At(w,start),hinge);
                            start=w.a+d.Right;
                            if(plan.fixtures!=null && plan.fixtures.Exists(f=>f.anchor==d.id)) continue;
                            Handles.color=Active;
                            var open=w.vertical?Vector3.right:Vector3.forward;
                            Handles.DrawLine(hinge,hinge+open*d.width*.001f,2);
                            Handles.DrawWireArc(hinge,Vector3.up,open,w.vertical?-90:90,d.width*.001f);
                        }
                        Handles.color=edge;
                        Handles.DrawAAPolyLine(weight,At(w,start),At(w,w.b));
                    }
                    if(!studio || mode==Mode.Split || mode==Mode.Room)foreach(var c in plan.corners)
                    {
                        var pos=Pos(c.x,c.z);
                        Handles.color=Ink;
                        Handles.DrawSolidDisc(pos,Vector3.up,HandleUtility.GetHandleSize(pos)*.043f);
                    }
                }

                else if(studio)DrawSectionEdge(plan);
                if(FixedRoom && !dragging)DrawRoomGuide();
                if(mode==Mode.Box) DrawBoxCursor(view);
                if(mode==Mode.Furniture) DrawFurnitureCursor(top);
                if(!changing && hover.Valid && cutHover==0 && !(mode==Mode.Box && boxTool!=BoxTool.Free))
                {
                    var face=hover.block;
                    if(mode==Mode.Cut && hover.Solid) face=plan.Solid(face.source);
                    if(!face.Shaped || hover.Solid)PaintFace(face,hover.axis,hover.positive,Warm);
                    if(hover.Solid && mode!=Mode.Cut) Badge(hover.point,BoxSize(plan.Solid(hover.block.source)),Ink);
                }
                int highlighted=wall!=0?wall:selected;
                if(!top && !changing && !openSides.Contains(highlighted) && highlighted!=0 && !hover.Solid && mode!=Mode.Cut && cutHover==0 && plan.walls.Exists(k=>k.id==highlighted))
                {
                    var w=plan.GetWall(highlighted);
                    Handles.color=Warm;
                    Handles.DrawAAPolyLine(3,WallLine(w,2.8f));
                    if(w.id!=selected)Badge(At(w,(w.a+w.b)/2)+Vector3.up*3.05f,$"{WallName(w)}   {w.Length*.001f:0.##} m",Ink);
                }
                if(changing && gesture!=Mode.Box && !(dragging && gesture==Mode.Cut) && preview!=null && preview!=origin)
                {
                    foreach(var b in Block.Build(preview))
                    {
                        if(b.kind==Part.Ceiling || b.kind==Part.Floor || b.kind==Part.Joint) continue;
                        if(b.kind==Part.Solid)
                        {
                            if(b.source!=solidId && b.source<origin.nextId) continue;
                        }
                        else if(top || gesture==Mode.Push && b.source!=wall ||
                            b.source!=wall && origin.walls.Any(w=>w.id==b.source && preview.walls.Any(n=>
                            n.id==w.id && n.Equals(w)))) continue;
                        if(b.Shaped && b.kind==Part.Wall)
                        {
                            if(b.y0<Layout.Height)
                            {
                                var host=preview.GetWall(b.source);
                                Handles.color=tint;
                                Handles.DrawAAPolyLine(4,WallLine(host,2.8f));
                                Handles.DrawAAPolyLine(2,WallLine(host));
                                foreach(var pt in new[]{World(host.P),World(host.Q)})Handles.DrawLine(pt,pt+Vector3.up*2.8f);
                            }
                            continue;
                        }
                        var bounds=BoundsOf(b);
                        Handles.color=tint;
                        Handles.DrawWireCube(bounds.center,bounds.size);
                        PaintFace(b,top?1:b.kind==Part.Solid?pressed.axis:b.x1-b.x0==Layout.Thickness?0:2,
                            top || pressed.positive,tint);
                    }
                }
                if(mode==Mode.Door && wall!=0 && target.plan.walls.Any(w=>w.id==wall))
                {
                    Wall w=target.plan.GetWall(wall);
                    int key=dragging?door:DoorAt(target.plan,w,x,z);
                var existing=target.plan.openings.Find(d=>d.id==key);
                int center=DoorCenter(w,existing);
                int size=key==0?width:existing.width;
                Vector3 a=At(w,center-size/2),b=At(w,center+size/2),up=Vector3.up*(key==0?2.1f:existing.height*.001f);
                    Handles.color=tint;
                    if(w.free)
                    {
                        var pts=Course(w,center-size/2,center+size/2);
                        Handles.DrawAAPolyLine(4,pts);Handles.DrawAAPolyLine(4,pts.Select(p=>p+up).ToArray());
                        Handles.DrawLine(a,a+up,3);Handles.DrawLine(b,b+up,3);
                    }
                    else Handles.DrawAAPolyLine(5,a,a+up,b+up,b,a);
                }
                if(chain || dragging && gesture==Mode.Split)
                {
                    var end=StrokeEnd();
                    Handles.color=tint;
                    Handles.DrawAAPolyLine(5,Pos(sx,sz),Pos(end.x,end.y));
                    Badge((Pos(sx,sz)+Pos(end.x,end.y))*.5f,$"{new PlanPoint(end.x-sx,end.y-sz).Length*.001:0.##} m",Ink);
                }
                if(dragging && CircleRoom)
                {
                    Handles.color=tint;
                    Handles.DrawWireDisc(Pos(sx,sz),Vector3.up,CircleRadius*.001f);
                    Handles.DrawLine(Pos(sx,sz),Pos(x,z));
                    Badge(Pos(x,z),$"直径 {CircleRadius*.002:0.###} m",Ink);
                }
                else if(dragging && (gesture==Mode.Room || gesture==Mode.Void))
                {
                    Handles.color=tint;
                    Vector3 baseY=Vector3.zero;
                    Handles.DrawAAPolyLine(4,Pos(sx,sz)+baseY,Pos(x,sz)+baseY,Pos(x,z)+baseY,Pos(sx,z)+baseY,Pos(sx,sz)+baseY);
                    string dims=$"{Math.Abs(x-sx)*.001f:0.###} × {Math.Abs(z-sz)*.001f:0.###}";
                    Badge(Pos(x,z)+baseY,dims+" m",Ink);
                }
                if(dragging && gesture==Mode.Push)
                {
                    var axis=pressed.Solid?pressed.Axis:WallAxis(origin.GetWall(wall));
                    var end=pressed.point+axis*delta*.001f;
                    Handles.color=tint;
                    Handles.DrawAAPolyLine(3,pressed.point,end);
                    if(!top || !pressed.Solid)
                    {
                        var point=end;
                        if(studio && top)point+=(axis==Vector3.right?Vector3.forward:Vector3.right)*PlanPixel()*35;
                        Badge(point,studio && keepPartition?$"进深 {Math.Abs(delta)*.001f:0.##} m":$"{delta*.001f:+0.###;-0.###;0} m",Ink);
                    }
                }
                DrawCuts(view,plan,top);
                if(top)
                {
                    if(plan.fixtures!=null)
                    foreach(var fixture in plan.fixtures.OrderBy(f=>f.Frame?2:f.kind==FixtureKind.Beam?0:1))
                        if((!stagingPart || fixture.id!=partID) && (!previewPart || fixture.id!=proposedID))
                            DrawFixturePlan(plan,fixture,fixture.id==partID?Warm:Ink);
                    if(!studio || showRoomNames)
                    {
                        int number=0;
                        foreach(var room in plan.rooms.OrderBy(r=>r.x0).ThenByDescending(r=>r.z1))RoomLabel(plan,room,++number);
                    }
                    if(studio && target.below)foreach(var g in target.below.plan.CeilingGaps(true))
                    {
                        var center=Pos((g.x0+g.x1)/2,(g.z0+g.z1)/2);
                        var size=HandleUtility.WorldToGUIPoint(Pos(g.x1,g.z1))-HandleUtility.WorldToGUIPoint(Pos(g.x0,g.z0));
                        if(Mathf.Abs(size.x)>50 && Mathf.Abs(size.y)>22)
                            PlanStamp(center,(g.id==0?"楼梯口":"挑空")+(Mathf.Abs(size.x)>144?$" · 在 {target.level} 楼调整":""),Color.white,U.Navy,12,true);
                    }
                }
                if(mode==Mode.Parts) { DrawPartView(top);DrawGrips(top); }
                if(studio){DrawBreaks(plan,top);DrawEditFeedback(top);DrawCurveGrips(top);}
                if(mode!=Mode.Parts && mode!=Mode.Box && !dragging && !lifting && !hover.Valid &&
                    (!studio || mode==Mode.Room || mode==Mode.Split || mode==Mode.Void))
                {
                    Handles.color=tint;
                    Handles.DrawSolidDisc(Pos(x,z),Vector3.up,HandleUtility.GetHandleSize(Pos(x,z))*.052f);
                }
            }
            finally { Handles.zTest=depth; Handles.color=color; }
        }
    }
}
