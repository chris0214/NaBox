using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        enum BoxTool { Free, Patch, Brush }
        static readonly string[] BoxNames={"自由推拉","面上加块","积木笔"};
        static readonly int[] BrushSizes={250,500,1000,2000};
        BoxTool boxTool;
        int brushSize=1000,remembered=1000;
        bool useDepth;
        int facePlane,boxU,boxV;
        Vector2Int uvStart,uvEnd,brushLast;
        Vector3 depthOrigin;
        Block? cursorBox;
        readonly List<Block> paint=new List<Block>();
        readonly HashSet<Vector2Int> visited=new HashSet<Vector2Int>();

        void ClearBoxStroke()
        {
            paint.Clear();visited.Clear();cursorBox=null;
        }
        void BoxPanel()
        {
            int choice=GUILayout.Toolbar((int)boxTool,BoxNames,GUILayout.Height(27));
            if(choice!=(int)boxTool) SelectBoxTool(choice);
            if(boxTool==BoxTool.Brush)
            {
                int picked=GUILayout.Toolbar(Array.IndexOf(BrushSizes,brushSize),new[]{"25 cm","50 cm","1 m","2 m"});
                if(picked>=0 && brushSize!=BrushSizes[picked]) SetPen(BrushSizes[picked]);
            }
            else
            {
                useDepth=EditorGUILayout.ToggleLeft("同高连画，松手直接完成",useDepth);
                remembered=Mathf.Clamp(EditorGUILayout.DelayedIntField("高度或厚度 (mm)",remembered),10,50000);
            }
        }
        bool RoomCandidate()=>solidId!=0 && target.plan.solids.Any(b=>b.source==solidId && !b.Shaped && b.y0==0 &&
            b.x1-b.x0>=500 && b.z1-b.z0>=500);
        void MakeBoxRoom()
        {
            if(!SafeEdit(()=>target.plan.RoomFromBox(solidId),"白盒转为房间")) return;
            ChangeMode(Mode.Smart);
            hint="房间已建好  ·  点「开门」或「构件」继续搭建";
        }
        internal static Rect RoomFromBoxButton(float width)=>
            new Rect(BoxCell(width,3).xMax+8,61,148,32);

        void SelectBoxTool(int index)
        {
            Cancel();boxTool=(BoxTool)index;error=hint=null;
            SceneView.RepaintAll();Repaint();
        }
        void SetPen(int size)
        {
            Cancel();brushSize=size;error=null;
            SceneView.RepaintAll();Repaint();
        }
        internal static Rect BoxCell(float width,int index,int count=4)
        {
            float unit=Mathf.Min(104,Mathf.Floor((width-96)/count));
            return new Rect(Mathf.Floor((width-unit*count)/2)+unit*index,61,unit-2,32);
        }
        bool BoxBar(SceneView view,Event e)
        {
            if(view.position.width<406) return false;
            bool brush=boxTool==BoxTool.Brush;
            if(!brush && !dragging && !lifting && view.position.width>=824 && RoomCandidate())
            {
                Rect convert=RoomFromBoxButton(view.position.width);
                bool inside=convert.Contains(e.mousePosition);
                if(e.type==EventType.Repaint)
                {
                    Handles.BeginGUI();
                    EditorGUI.DrawRect(convert,Paper);
                    ButtonFace(convert,"转为房间 · 2.8 m",false,inside);
                    Handles.EndGUI();
                }
                if(inside && e.type==EventType.MouseMove) {cursorBox=null;hover=default;view.Repaint();return true;}
                if(inside && e.type==EventType.MouseDown && e.button==0)
                {
                    MakeBoxRoom();e.Use();view.Repaint();return true;
                }
            }
            int n=brush && view.position.width>=690?7:4;
            for(int i=0;i<n;i++)
            {
                var rect=BoxCell(view.position.width,i,n);
                bool over=rect.Contains(e.mousePosition);
                string name=i<3?BoxNames[i]:brush?(n==4?brushSize:BrushSizes[i-3])*.001f+" m":"同高连画";
                bool on=i<3?i==(int)boxTool:brush?n==4 || brushSize==BrushSizes[i-3]:useDepth;
                if(e.type==EventType.Repaint)
                {
                    Handles.BeginGUI();
                    EditorGUI.DrawRect(rect,Paper);ButtonFace(rect,name,on,over);
                    Handles.EndGUI();
                }
                if(!over || dragging || lifting) continue;
                if(e.type==EventType.MouseMove) {cursorBox=null;hover=default;view.Repaint();return true;}
                if(e.type!=EventType.MouseDown || e.button!=0) continue;
                if(i<3) SelectBoxTool(i);
                else if(brush) SetPen(BrushSizes[n==4?(Array.IndexOf(BrushSizes,brushSize)+1)%4:i-3]);
                else {useDepth=!useDepth;Repaint();view.Repaint();}
                e.Use();return true;
            }
            return false;
        }
        string BoxAdvice(bool top)
        {
            if(lifting) return $"向外 {boxHeight*.001f:0.###} m  ·  移动鼠标调尺寸，单击确定，右键取消";
            if(dragging && gesture==Mode.Push) return top?"移动白盒  ·  Esc 取消":extrude?"向外拖出独立白盒":"拖动改尺寸  ·  Esc 取消";
            if(boxTool==BoxTool.Brush) return dragging?$"松手放置 {paint.Count} 格  ·  Esc 取消整笔":
                "点放或按住连刷  ·  顶面堆叠，侧面接长  ·  Shift 点已刷的积木移除";
            if(boxTool==BoxTool.Patch) return "在顶面、侧面或墙上框出一块，松手后向外拉";
            if(hover.Solid) return top?"拖白盒移动  ·  Tab 切到三维拉面":"拖面伸缩  ·  Shift 拖出新块  ·  局部凸起用「面上加块」";
            return useDepth || top?$"拖框直接成块  ·  当前厚度 {remembered*.001f:0.###} m":"拖框后移动鼠标定高，单击完成  ·  按住 Shift 可沿用上次高度";
        }

        // The support plane is frozen on mouse-down. New geometry is previewed
        // only, so a stroke never jumps onto the cell it has just drawn.
        bool BoxInput(SceneView view,Event e,int id)
        {
            bool top=Top(view),brush=boxTool==BoxTool.Brush;
            bool click=e.type==EventType.MouseDown && e.button==0;
            if(lifting)
            {
                if(e.type==EventType.MouseMove || click)
                {
                    int change=AxisDrag(depthOrigin,pressed.Axis,e.mousePosition)*(pressed.positive?1:-1);
                    boxHeight=Mathf.Max(grid,remembered+change);
                    BoxProposal();
                    if(click && preview!=null) FinishBox();
                    e.Use();view.Repaint();Repaint();
                }
                return true;
            }
            var ray=SheetRay(e.mousePosition);
            if(!dragging)
            {
                if(e.type!=EventType.MouseMove && !click) return true;
                hover=Surface(ray,top);
                cursorBox=null;wall=0;
                if(brush && e.shift)
                {
                    bool placed=hover.Solid && target.plan.Solid(hover.block.source).painted;
                    if(placed) cursorBox=target.plan.Solid(hover.block.source);
                    if(click && GUIUtility.hotControl==0 && !Tools.viewToolActive && HandleUtility.nearestControl==id)
                    {
                        if(!placed) error="只能移除用积木笔刷出的方块。";
                        else if(target.plan.cuts.Any(c=>!c.wall && c.Affects(hover.block.source)))
                            error="方块带有切洞，请先填回洞口。";
                        else SafeEdit(()=>target.plan.RemoveSolid(hover.block.source),"移除积木");
                        e.Use();
                    }
                    view.Repaint();return true;
                }
                if(hover.Solid && (boxTool==BoxTool.Free || e.shift && !brush))
                {
                    if(click) return false; // use the very same push/pull as the edit tool
                    view.Repaint();return true;
                }
                if(click && (GUIUtility.hotControl!=0 || Tools.viewToolActive || HandleUtility.nearestControl!=id)) return true;
                pressed=hover;
                if(!pressed.Valid)
                {
                    pressed.axis=1;pressed.positive=true;facePlane=0;
                }
                else facePlane=pressed.positive?pressed.block.Max(pressed.axis):pressed.block.Min(pressed.axis);
                boxU=pressed.axis==0?2:0;
                boxV=pressed.axis==1?2:1;
            }
            else if(hot!=id || GUIUtility.hotControl!=id || e.button!=0) return true;
            var plane=new Plane(pressed.Axis,pressed.Axis*(facePlane*.001f));
            if(!plane.Raycast(ray,out float hit) || hit>1000)
            {
                if(dragging && e.type==EventType.MouseUp) {Cancel();view.Repaint();}
                return true;
            }
            pointer=ray.GetPoint(hit);
            int Coordinate(int axis)
            {
                int mm=Mathf.RoundToInt(pointer[axis]*1000);
                int lo=pressed.Valid?pressed.block.Min(axis):0;
                if(brush) return lo+Mathf.FloorToInt((mm-lo)/(float)brushSize)*brushSize;
                int snap=lo+Mathf.RoundToInt((mm-lo)/(float)grid)*grid;
                if(!pressed.Valid) return snap;
                int high=pressed.block.Max(axis);
                if(Mathf.Abs(mm-high)<grid*.55f) return high;
                return Mathf.Clamp(snap,lo,high);
            }
            var point=new Vector2Int(Coordinate(boxU),Coordinate(boxV));
            x=Snap(pointer.x);z=Snap(pointer.z);
            if(!dragging && !click)
            {
                if(brush && Mathf.Abs(point.x)+brushSize<Layout.Limit && Mathf.Abs(point.y)+brushSize<Layout.Limit)
                    cursorBox=Cell(point);
                view.Repaint();return true;
            }
            if(click)
            {
                ClearBoxStroke();
                gesture=Mode.Box;origin=target.plan;preview=null;error=hint=null;
                selected=solidId=cutSelection=cutHover=0;
                uvStart=brushLast=point;boxHeight=remembered;down=e.mousePosition;
                dragging=true;GUIUtility.hotControl=hot=id;
            }
            if(!dragging) return true;
            bool end=e.type==EventType.MouseUp;
            uvEnd=point;depthOrigin=pointer;
            if(brush)
            {
                if(error==null)
                {
                    try { AddLine(point); }
                    catch(LayoutError ex) {paint.Clear();error=ex.Message;}
                }
                if(end)
                {
                    if(error==null && paint.Count>0)
                        SafeEdit(()=>origin.PaintBoxes(paint),"连续铺积木");
                    Release();
                }
            }
            else
            {
                BoxProposal();
                if(end)
                {
                    if(preview==null) Release();
                    else if(top || useDepth || e.shift) FinishBox();
                    else { dragging=false;GUIUtility.hotControl=hot=0;lifting=true;down=e.mousePosition; }
                }
            }
            e.Use();view.Repaint();Repaint();
            return true;
        }

        void BoxProposal()
        {
            preview=null;cursorBox=null;error=null;
            if(uvStart.x==uvEnd.x || uvStart.y==uvEnd.y) return;
            try
            {
                cursorBox=Layout.FaceBox(pressed.axis,pressed.positive,facePlane,uvStart.x,uvStart.y,uvEnd.x,uvEnd.y,boxHeight);
                preview=origin.OnFace(pressed.axis,pressed.positive,facePlane,uvStart.x,uvStart.y,uvEnd.x,uvEnd.y,boxHeight);
            }
            catch(LayoutError ex) {error=ex.Message;}
        }
        void FinishBox()
        {
            if(SafeEdit(()=>preview,"新建白盒"))
            {
                remembered=boxHeight;solidId=target.plan.solids.Last().source;
            }
            lifting=false;Release();
        }
        Block Cell(Vector2Int p)=>Layout.FaceBox(pressed.axis,pressed.positive,facePlane,
            p.x,p.y,p.x+brushSize,p.y+brushSize,brushSize);
        void AddLine(Vector2Int cell)
        {
            // Advance one grid crossing at a time, including skipped mouse events.
            // A diagonal stroke always has edge-connected cells.
            int dx=(cell.x-brushLast.x)/brushSize,dy=(cell.y-brushLast.y)/brushSize;
            int nx=Math.Abs(dx),ny=Math.Abs(dy),i=0,j=0;
            var p=brushLast;
            while(true)
            {
                if(visited.Add(p))
                {
                    var b=Cell(p);
                    if(!Conflicts(b)) paint.Add(b);
                }
                if(i==nx && j==ny) break;
                if((2*i+1)*ny<=(2*j+1)*nx) {p.x+=Math.Sign(dx)*brushSize;i++;}
                else {p.y+=Math.Sign(dy)*brushSize;j++;}
            }
            brushLast=cell;
        }
        bool Conflicts(Block cell)
        {
            foreach(var b in target.plan.solids)
                if(b.x0<cell.x1 && b.x1>cell.x0 && b.y0<cell.y1 && b.y1>cell.y0 && b.z0<cell.z1 && b.z1>cell.z0) return true;
            foreach(var b in blocks)
                if(b.kind!=Part.Solid && b.kind!=Part.Ceiling && b.kind!=Part.Floor && b.x0<cell.x1 && b.x1>cell.x0 &&
                    b.y0<cell.y1 && b.y1>cell.y0 && b.z0<cell.z1 && b.z1>cell.z0) return true;
            return false;
        }
        void DrawBoxCursor(SceneView view)
        {
            void Outline(Block b,bool blocked)
            {
                var bounds=BoundsOf(b);
                Color c=blocked?Bad:Accent;
                Handles.color=c;Handles.DrawWireCube(bounds.center,bounds.size);
                PaintFace(b,pressed.axis,pressed.positive,c);
                if(!Top(view))
                {
                    c.a=.28f;
                    for(int axis=0;axis<3;axis++) if(axis!=pressed.axis)
                    {
                        bool positive=SiteLocal(view.camera.transform.position)[axis]>bounds.center[axis];
                        var point=bounds.min;
                        if(positive) point[axis]=bounds.max[axis];
                        int u=(axis+1)%3,v=(axis+2)%3;
                        Vector3 a=Vector3.zero,d=Vector3.zero;
                        a[u]=bounds.size[u];d[v]=bounds.size[v];
                        Handles.DrawSolidRectangleWithOutline(new[]{point,point+a,point+a+d,point+d},
                            new Color(c.r,c.g,c.b,axis==0?.105f:.19f),c);
                    }
                }
            }
            if(cursorBox.HasValue)
            {
                var b=cursorBox.Value;
                Outline(b,error!=null || boxTool==BoxTool.Brush && Conflicts(b));
                if(boxTool!=BoxTool.Brush) Badge(BoundsOf(b).center,BoxSize(b),Ink);
            }
            foreach(var b in paint) Outline(b,false);
            if(!dragging && !lifting && !cursorBox.HasValue && !hover.Solid)
            {
                Handles.color=Accent;Handles.DrawSolidDisc(pointer,pressed.Axis,HandleUtility.GetHandleSize(pointer)*.057f);
            }
        }
    }
}
