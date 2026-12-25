using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        internal enum GripKind { None, Left, Right, Near, Far, Height, Sill, Slide, Length, Tail, Width, Lift, Rotate }
        internal readonly struct PartGrip
        {
            public readonly GripKind kind;
            public readonly Vector3 anchor,axis;
            public PartGrip(GripKind kind,Vector3 anchor,Vector3 axis)
            {this.kind=kind;this.anchor=anchor;this.axis=axis;}
            public Vector2 Base=>HandleUtility.WorldToGUIPoint(anchor);
            public Vector2 Direction
            {
                get
                {
                    var v=HandleUtility.WorldToGUIPoint(anchor+axis*.15f)-Base;
                    return v.sqrMagnitude<.08f?Vector2.up*-1:v.normalized;
                }
            }
            public Vector2 Button=>kind==GripKind.Slide?Base:Base+Direction*(kind==GripKind.Rotate?68:30);
        }

        // Only the scene camera uses this temporary rendering. The document,
        // shared scene meshes, colliders and undo history stay intact until mouse-up.
        Mesh previewMesh;
        Layout previewLayout;
        Material[] previewMaterials;
        Renderer mutedRenderer;
        Camera previewCamera;

        void FinishPreviewCamera(Camera cam)
        {
            if(cam!=previewCamera) return;
            if(mutedRenderer) mutedRenderer.forceRenderingOff=false;
            foreach(var r in movingProps) if(r) r.forceRenderingOff=false;
            movingProps.Clear();
            mutedRenderer=null;previewCamera=null;
        }
        void ClearModulePreview()
        {
            FinishPreviewCamera(previewCamera);
            DiscardPreviewMesh();
        }
        void DiscardPreviewMesh()
        {
            if(previewMesh) DestroyImmediate(previewMesh);
            previewMesh=null;previewMaterials=null;previewLayout=null;
        }
        void PreviewModule(SceneView view)
        {
            SyncPlanLock(view);
            UpdateCeilingView(view);
            UpdateSection(view);
            if(Event.current.type!=EventType.Repaint) return;
            FinishPreviewCamera(previewCamera);
            if(studio && target && !roam && mode!=Mode.Select && !EditorApplication.isPlayingOrWillChangePlaymode)
                PreviewArchitecture(view);
            if(mode==Mode.Furniture) {PreviewFurniture(view,cursor,decorMoving && decorId!=0);return;}
            if(wallItems!=null){PreviewFurniture(view,wallItems,true);return;}
            if((!dragging && !stagingPart) || mode!=Mode.Parts || !target || Top(view) || SectionFixture(draft) || partID==0 || partEdit==null ||
               (draft.anchor!=0 && !stagingPart) || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline) return;
            int index=target.plan.fixtures.FindIndex(k=>k.id==partID);
            if(index<0 || index>=target.architecture.Count || !target.architecture[index]) return;
            var renderer=target.architecture[index].GetComponent<Renderer>();
            if(!renderer || renderer.forceRenderingOff) return;
            if(previewLayout!=partEdit)
            {
                DiscardPreviewMesh();
                var f=partEdit.fixtures.Find(k=>k.id==partID);
                var palette=SceneBuilder.Palette(target);
                var shape=FixtureMesh.Build(partEdit,f,above:f.kind==FixtureKind.Roof?FixtureMesh.Clearance(target):null);
                previewMaterials=shape.Slots.Select(s=>palette[s]).ToArray();
                if(previewMaterials.Any(m=>!m)) return;
                previewMesh=shape.Bake("NaRoom preview");
                previewMesh.hideFlags=HideFlags.HideAndDontSave;
                previewLayout=partEdit;
            }
            for(int i=0;i<previewMaterials.Length;i++)
                Graphics.DrawMesh(previewMesh,SheetMatrix,previewMaterials[i],0,view.camera,i);
            previewCamera=view.camera;
            mutedRenderer=renderer;
            mutedRenderer.forceRenderingOff=true;
            if(draft.Frame)
                foreach(var child in renderer.GetComponentsInChildren<Renderer>())
                    if(child!=renderer && !child.forceRenderingOff){child.forceRenderingOff=true;movingProps.Add(child);}
        }

        PartGrip pulled;
        string dragMeasure;
        internal static IEnumerable<PartGrip> Grips(Layout plan,Fixture f,bool top)
        {
            Vector3 x=Vector3.right,z=Vector3.forward,y=Vector3.up;
            var a=Pos(f.x,f.z)+UpOffset(f);var b=Pos(f.endX,f.endZ)+UpOffset(f);
            var mid=(a+b)*.5f;float w=f.width*.001f,h=f.height*.001f;
            if(f.kind==FixtureKind.Roof)
            {
                var edge=mid+y*(f.style==0?h:.09f);
                float rx=Mathf.Abs(a.x-b.x)/2+FixtureMesh.Eaves(f)*.001f,rz=Mathf.Abs(a.z-b.z)/2+FixtureMesh.Eaves(f)*.001f;
                yield return new PartGrip(GripKind.Left,edge-x*rx,-x);
                yield return new PartGrip(GripKind.Right,edge+x*rx,x);
                yield return new PartGrip(GripKind.Near,edge-z*rz,-z);
                yield return new PartGrip(GripKind.Far,edge+z*rz,z);
                if(!top)
                {
                    var peak=f.style==1?(f.RidgeAlongZ?x*rx:z*rz):Vector3.zero;
                    yield return new PartGrip(GripKind.Height,edge+y*(f.style==0?0:h)+peak,y);
                    if(!plan.UsesRoofContour(f))yield return new PartGrip(GripKind.Lift,mid+x*rx-z*rz,-y);
                }
                yield break;
            }
            if(f.Frame)
            {
                var p=plan.PortalAt(f.anchor);
                if(p.path.free)
                {
                    int middle=(p.left+p.right)/2;
                    var lift=y*((p.top+p.bottom)*.0005f);
                    yield return new PartGrip(GripKind.Left,At(p.path,p.left)+lift,-AlongWall(p.path,p.left));
                    yield return new PartGrip(GripKind.Right,At(p.path,p.right)+lift,AlongWall(p.path,p.right));
                    yield return new PartGrip(GripKind.Slide,At(p.path,middle)+lift,AlongWall(p.path,middle));
                    if(!top)
                    {
                        yield return new PartGrip(GripKind.Height,At(p.path,middle)+y*(p.top*.001f),y);
                        if(f.kind==FixtureKind.Window && plan.cuts.Exists(c=>c.id==f.anchor))
                            yield return new PartGrip(GripKind.Sill,At(p.path,middle)+y*(p.bottom*.001f),-y);
                    }
                    yield break;
                }
                var axis=p.vertical?z:x;
                var basePt=(p.vertical?x:z)*(p.line*.001f);
                float center=(p.left+p.right)*.0005f;
                var line=basePt+y*((p.top+p.bottom)*.0005f);
                yield return new PartGrip(GripKind.Left,line+axis*(p.left*.001f),-axis);
                yield return new PartGrip(GripKind.Right,line+axis*(p.right*.001f),axis);
                yield return new PartGrip(GripKind.Slide,line+axis*center,axis);
                if(!top)
                {
                    yield return new PartGrip(GripKind.Height,basePt+axis*center+y*(p.top*.001f),y);
                    if(f.kind==FixtureKind.Window && plan.cuts.Exists(c=>c.id==f.anchor))
                        yield return new PartGrip(GripKind.Sill,basePt+axis*center+y*(p.bottom*.001f),-y);
                }
                yield break;
            }
            if(f.kind==FixtureKind.Skirt)
            {
                var s=plan.Skirting(f).OrderByDescending(v=>v.b-v.a).FirstOrDefault();
                if(s.wall.id==0) yield break;
                var n=WallNormal(s.wall,(s.a+s.b)*.5f)*s.side;
                var pt=At(s.wall,(s.a+s.b)/2)+n*(Layout.Half*.001f+w);
                if(!top) yield return new PartGrip(GripKind.Height,pt+y*h,y);
                yield return new PartGrip(GripKind.Width,pt,n);
                yield break;
            }
            bool column=f.kind==FixtureKind.Column,beam=f.kind==FixtureKind.Beam;
            bool spiral=f.kind==FixtureKind.Stairs && f.style==3;
            var forward=(b-a).normalized;
            var across=column?x:Vector3.Cross(y,forward);
            if(!column)
            {
                float offset=beam?.5f*h:spiral?0:f.style==0?h:h*(f.Steps/2)/f.Steps;
                yield return new PartGrip(GripKind.Length,b+y*offset,forward);
                yield return new PartGrip(GripKind.Rotate,b+y*offset,forward);
                if(beam) yield return new PartGrip(GripKind.Tail,a+y*offset,-forward);
            }
            if(!spiral)
            {
                var center=column?a:mid;
                yield return new PartGrip(GripKind.Width,center+across*w*.5f+y*h*(beam||column?.5f:.25f),across);
            }
            if(!top)
            {
                var high=column||spiral?a:beam?mid:b;
                var right=across*(f.reverse?-1:1);
                if(!column && !beam && f.style==1) high+=(forward+right)*w*.5f+right*(a-b).magnitude;
                if(!column && !beam && f.style==2) high=a+right*(w+.12f);
                yield return new PartGrip(GripKind.Height,high+y*h,y);
                yield return new PartGrip(GripKind.Lift,column?a:beam?mid:a,-y);
            }
        }

        static float DistanceToGrip(PartGrip g,Vector2 mouse)
        {
            if(g.kind==GripKind.Slide || g.kind==GripKind.Rotate)return Vector2.Distance(mouse,g.Button);
            var u=g.Direction;
            float along=Mathf.Clamp(Vector2.Dot(mouse-g.Base,u),8,42);
            return Vector2.Distance(mouse,g.Base+u*along);
        }
        PartGrip PickGrip(bool top,Vector2 mouse)
        {
            if(!top && SectionFixture(draft))return default;
            PartGrip hit=default; float dist=13;
            foreach(var g in Grips(target.plan,draft,top))
            {
                float d=DistanceToGrip(g,mouse);
                if(g.kind==GripKind.Rotate && d<16)return g;
                if(d<dist) {hit=g;dist=d;}
            }
            return hit;
        }

        void DrawGrips(bool top)
        {
            if(partID==0 || dragging && pulled.kind==GripKind.None) return;
            var p=partEdit??target.plan;
            var f=p.fixtures.Find(k=>k.id==partID);
            if(f.id==0 || !top && SectionFixture(f) || hideRoof && f.kind==FixtureKind.Roof) return;
            var mouse=Event.current.mousePosition;
            var hotGrip=dragging?pulled:PickGrip(top,mouse);
            Handles.BeginGUI();
            try
            {
                foreach(var g in Grips(p,f,top))
                {
                    if(dragging && g.kind!=pulled.kind) continue;
                    bool focus=hotGrip.kind==g.kind;
                    bool slide=g.kind==GripKind.Slide;
                    var color=error!=null && dragging?Bad:focus?Warm:
                        g.kind==GripKind.Lift?new Color(.44f,.8f,1):new Color(.66f,.95f,.32f);
                    Vector2 u=g.Direction,v=new Vector2(-u.y,u.x),c=g.Button;
                    void Arrow(Color tint,float pad)
                    {
                        Handles.color=tint;
                        var tail=slide?c-u*9:g.Base;
                        Handles.DrawAAPolyLine(5+pad*2,tail,c+u*2);
                        void Head(Vector2 dir)
                        {
                            Handles.DrawAAConvexPolygon(c+dir*(13+pad*1.6f),c-dir*pad+v*(8+pad*1.45f),c-dir*pad-v*(8+pad*1.45f));
                        }
                        Head(u);
                        if(slide) Head(-u);
                        else Handles.DrawSolidDisc(tail,Vector3.forward,5+pad*.6f);
                    }
                    if(g.kind==GripKind.Rotate)
                    {
                        if(dragging)c=turnCursor;
                        DrawTurn(c,focus,dragging && error!=null);
                    }
                    else {Arrow(Ink,2);Arrow(color,0);}
                    if(!focus) continue;
                    string label=dragging?dragMeasure:GripLabel(p,f,g.kind);
                    if(string.IsNullOrEmpty(label)) continue;
                    float width=Caption.CalcSize(new GUIContent(label)).x+20;
                    var rect=new Rect(c.x-width*.5f,c.y-44,width,27);
                    if(g.kind==GripKind.Rotate)
                    {
                        // Keep the readout away from the flight and the view tabs.
                        if(u.y>0 || rect.y<96)rect.y=c.y+20;
                        rect.x=Mathf.Clamp(rect.x,0,Mathf.Max(0,EditorGUIUtility.currentViewWidth-width));
                    }
                    else if(Mathf.Abs(u.y)>.6f) rect.x+=width*.5f+20;
                    Handles.color=Color.white;
                    EditorGUI.DrawRect(rect,Ink);DrawText(rect,label,Caption);
                }
            }
            finally {Handles.EndGUI();}
        }

        string GripLabel(Layout p,Fixture f,GripKind kind)
        {
            if(kind==GripKind.Rotate)return $"旋转  {Heading(f):0.#}°   ·   Shift 每 15°";
            if(kind==GripKind.Slide) return "沿墙移动";
            int value;string label;
            if(f.Frame)
            {
                var r=p.PortalAt(f.anchor);
                bool x=kind==GripKind.Left || kind==GripKind.Right;
                label=x?"洞宽":kind==GripKind.Sill?"窗台":"洞高";
                value=x?r.right-r.left:kind==GripKind.Sill?r.bottom:r.top-r.bottom;
            }
            else if(kind==GripKind.Height) {label="高度";value=f.height;}
            else if(kind==GripKind.Lift) {label="离地";value=f.elevation;}
            else if(kind==GripKind.Width) {label=f.kind==FixtureKind.Skirt?"厚度":"宽度";value=f.width;}
            else if(f.kind==FixtureKind.Roof)
            {
                bool x=kind==GripKind.Left || kind==GripKind.Right;
                if(p.UsesRoofContour(f))return $"出檐  {f.overhang*.001:0.###} m";
                label=x?"宽度":"进深";value=Math.Abs(x?f.endX-f.x:f.endZ-f.z);
            }
            else {label=f.kind==FixtureKind.Beam?"梁长":f.style==3?"半径":"首段";value=f.Run;}
            return !studio && value<1000 && value>0?$"{label}  {value} mm":$"{label}  {value*.001:0.###} m";
        }

        internal static Layout ResizePart(Layout p,Fixture f,PartGrip g,int amount,bool both)
        {
            if(f.Frame)
            {
                var s=p.PortalAt(f.anchor);
                switch(g.kind)
                {
                    case GripKind.Left:s.left-=amount;if(both)s.right+=amount;break;
                    case GripKind.Right:s.right+=amount;if(both)s.left-=amount;break;
                    case GripKind.Slide:s.left+=amount;s.right+=amount;break;
                    case GripKind.Height:s.top+=amount;break;
                    case GripKind.Sill:s.bottom-=amount;break;
                }
                return p.ResizePortal(f,s.left,s.right,s.bottom,s.top);
            }
            if(g.kind==GripKind.Height) f.height+=amount;
            else if(g.kind==GripKind.Lift) f.elevation-=amount;
            else if(g.kind==GripKind.Width)
            {
                f.width+=amount*(f.kind==FixtureKind.Skirt?1:2);
                if(f.kind==FixtureKind.Skirt && f.width>100) throw new LayoutError("踢脚线厚度上限为 10 厘米。");
            }
            else if(f.kind==FixtureKind.Roof)
            {
                if(p.UsesRoofContour(f))
                {
                    f.overhang=Mathf.Clamp(f.overhang+amount,0,3000);
                    return p.SetFixture(f);
                }
                int minX=Math.Min(f.x,f.endX),maxX=Math.Max(f.x,f.endX);
                int minZ=Math.Min(f.z,f.endZ),maxZ=Math.Max(f.z,f.endZ);
                switch(g.kind)
                {
                    case GripKind.Left:minX-=amount;if(both) maxX+=amount;break;
                    case GripKind.Right:maxX+=amount;if(both) minX-=amount;break;
                    case GripKind.Near:minZ-=amount;if(both) maxZ+=amount;break;
                    case GripKind.Far:maxZ+=amount;if(both) minZ-=amount;break;
                }
                if(maxX-minX<500 || maxZ-minZ<500) throw new LayoutError("屋顶至少半米宽，不能穿过对边。");
                f.x=minX;f.endX=maxX;f.z=minZ;f.endZ=maxZ;
            }
            else
            {
                if(f.Run+amount<100) throw new LayoutError("不能越过另一端。");
                int dx=Mathf.RoundToInt(g.axis.x*amount),dz=Mathf.RoundToInt(g.axis.z*amount);
                if(g.kind==GripKind.Tail) {f.x+=dx;f.z+=dz;}
                else {f.endX+=dx;f.endZ+=dz;}
            }
            if(f.kind==FixtureKind.Skirt && f.height>500) throw new LayoutError("踢脚线最高 50 厘米。");
            return p.SetFixture(f);
        }

        bool GripInput(SceneView view,Event e,int id,bool top)
        {
            if(!dragging && partID!=0 && e.type==EventType.MouseDown)
            {
                pulled=PickGrip(top,e.mousePosition);
                if(pulled.kind==GripKind.None) return false;
                down=turnCursor=e.mousePosition;gesture=Mode.Parts;origin=target.plan;dragging=true;
                GUIUtility.hotControl=hot=id;
                error=hint=null;dragMeasure=GripLabel(origin,draft,pulled.kind);
                e.Use();view.Repaint();return true;
            }
            if(pulled.kind==GripKind.None || !dragging) return false;
            if(GUIUtility.hotControl!=hot || hot!=id) {Release();return true;}
            bool finish=e.type==EventType.MouseUp;
            ghost=null;partEdit=null;error=null;
            try
            {
                if(pulled.kind==GripKind.Rotate) TurnGrip(e,top);
                else StretchGrip(e,top);
            }
            catch(LayoutError ex)
            {
                ghost=null;partEdit=null;
                ExplainConflict(ex);dragMeasure="已到边界";
            }
            if(finish)
            {
                var next=partEdit;
                int key=partID;
                Release();
                if(next!=null && SafeEdit(()=>next,"拖动"+PartNames[(int)draft.kind])) FocusPart(key);
                else {ghost=null;partEdit=null;}
            }
            e.Use();view.Repaint();Repaint();return true;

        }

        Vector2 turnCursor;
        static readonly Vector3[] turnIcon=Enumerable.Range(0,19).Select(i=>
        {
            float r=(5+i*15)*Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(r),Mathf.Sin(r),0)*8;
        }).ToArray();

        static readonly Vector3[] turnArc=new Vector3[turnIcon.Length];

        static void DrawTurn(Vector2 at,bool hover,bool invalid)
        {
            Vector3 c=at;
            Handles.color=Ink;
            Handles.DrawSolidDisc(c,Vector3.forward,15);
            Handles.color=invalid?Bad:hover?Warm:new Color(.0f,.46f,.48f);
            Handles.DrawSolidDisc(c,Vector3.forward,13.5f);
            Handles.color=Color.white;
            for(int i=0;i<turnArc.Length;i++)turnArc[i]=c+turnIcon[i];
            Handles.DrawAAPolyLine(3,turnArc);
            Handles.DrawAAConvexPolygon(c+new Vector3(6,-8),c+new Vector3(-1,-12),c+new Vector3(-1,-4));
        }

        void CheckStairPreview(Layout proposal)
        {
            if(draft.kind!=FixtureKind.Stairs || !target.above)return;
            proposal.CheckStairLinks(target.above.plan);
            SceneBuilder.LinkedFloor(proposal,target.above.plan);
        }

        void TurnGrip(Event e,bool top)
        {
            var mouse=turnCursor=e.mousePosition;
            dragMeasure=GripLabel(origin,draft,GripKind.Rotate);
            var center=Pos(draft.x,draft.z);
            center.y=pulled.anchor.y;
            Vector2 pivot=HandleUtility.WorldToGUIPoint(center);
            if((mouse-down).sqrMagnitude<4 || (mouse-pivot).sqrMagnitude<36)return;

            // Measure a delta from the actual press, not the handle's centre.
            // Use the horizontal plane at the arrow height, even on upper storeys.
            var plane=new Plane(Vector3.up,center);
            bool DirectionAt(Vector2 pos,out Vector2 dir)
            {
                var ray=SheetRay(pos);
                dir=default;
                if(Mathf.Abs(ray.direction.y)<.015f || !plane.Raycast(ray,out var t))return false;
                var radial=ray.GetPoint(t)-center;
                dir=new Vector2(radial.x,radial.z);
                return dir.sqrMagnitude>.000001f;
            }
            float turn;
            if(DirectionAt(down,out var a) && DirectionAt(mouse,out var b))
                turn=Vector2.SignedAngle(a,b);
            else turn=-Vector2.SignedAngle(down-pivot,mouse-pivot);
            float angle=Heading(draft)+turn;
            if(e.shift)angle=Mathf.Round(angle/15f)*15f;
            var f=AtHeading(draft,angle);
            if(f.Equals(draft))return;
            var next=origin.SetFixture(f);
            CheckStairPreview(next);
            partEdit=next;proposedID=partID;
            dragMeasure=GripLabel(next,f,GripKind.Rotate);
            if(!top)ghost=FixtureMesh.Build(next,f,true);
        }

        void StretchGrip(Event e,bool top)
        {
            // Project the original anchor, not the offset arrow tip, so an
            // oblique perspective drag reaches the point under the mouse.
            var axis=pulled.axis;
            var ray=SheetRay(pulled.Base);
            var normal=Vector3.ProjectOnPlane(ray.direction,axis);
            var moved=SheetRay(pulled.Base+e.mousePosition-down);
            int amount=normal.sqrMagnitude>.02f && new Plane(normal,pulled.anchor).Raycast(moved,out var t)?
                Snap(Vector3.Dot(moved.GetPoint(t)-pulled.anchor,axis)):AxisDrag(pulled.anchor,axis,e.mousePosition);
            if(draft.Frame && (pulled.kind==GripKind.Left || pulled.kind==GripKind.Right || pulled.kind==GripKind.Slide))
            {
                var port=origin.PortalAt(draft.anchor);
                if(port.path.free && new Plane(Vector3.up,pulled.anchor).Raycast(moved,out float at))
                {
                    var pos=moved.GetPoint(at);
                    int start=pulled.kind==GripKind.Left?port.left:pulled.kind==GripKind.Right?port.right:(port.left+port.right)/2;
                    amount=Snap(((float)port.path.Station(new PlanPoint(pos.x*1000,pos.z*1000))-start)*.001f);
                    if(pulled.kind==GripKind.Left)amount=-amount;
                }
            }
            if(draft.kind==FixtureKind.Skirt)
                amount=Mathf.RoundToInt(Vector2.Dot(e.mousePosition-down,pulled.Direction));
            if(amount!=0 && (down-e.mousePosition).sqrMagnitude>=4)
            {
                partEdit=ResizePart(origin,draft,pulled,amount,e.shift);
                CheckStairPreview(partEdit);
                proposedID=partID;
                var f=partEdit.fixtures.Find(k=>k.id==partID);
                dragMeasure=pulled.kind==GripKind.Slide?$"移动  {amount*.001:+0.###;-0.###} m":GripLabel(partEdit,f,pulled.kind);
                if(!top) ghost=FixtureMesh.Build(partEdit,f,true,f.kind==FixtureKind.Roof?FixtureMesh.Clearance(target):null);
            }
            else dragMeasure=GripLabel(origin,draft,pulled.kind);
        }
    }
}
