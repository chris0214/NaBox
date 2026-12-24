using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        static readonly Color Blueprint=new Color32(41,62,79,255);
        static readonly Color DimensionInk=new Color32(66,94,110,255);
        static readonly Color PlanPaper=new Color32(255,254,249,255);
        static readonly Color Guide=new Color32(4,154,138,255);

        bool fixedSize;
        int roomWidth=4000,roomDepth=3000,extensionDepth=3000;
        bool FixedRoom=>studio && mode==Mode.Room && fixedSize;
        static int LengthField(string title,int value,int min=Layout.MinRoom)
        {
            var row=U.Row(31);
            U.Label(new Rect(row.x,row.y,88,row.height),title,U.Soft,13,true);
            U.Label(new Rect(row.xMax-34,row.y,34,row.height),"m",U.Soft,12);
            float metres=EditorGUI.DelayedFloatField(new Rect(row.x+88,row.y+4,row.width-125,23),value/1000f);
            if(float.IsNaN(metres) || float.IsInfinity(metres) || metres==value/1000f)return value;
            return Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp(metres,min/1000f,Layout.Limit/1000f)*1000),min,Layout.Limit);
        }

        void DrawRoomGuide()
        {
            var a=Pos(x,z);var b=Pos(x+roomWidth,z+roomDepth);
            Handles.color=Color.white;
            Handles.DrawSolidRectangleWithOutline(new[]{a,Pos(x,z+roomDepth),b,Pos(x+roomWidth,z)},
                new Color(0,.6f,.46f,.09f),Guide);
            Badge((a+b)*.5f,$"{roomWidth*.001f:0.###} × {roomDepth*.001f:0.###} m",Ink);
        }

        // Snap each axis independently. Six screen points stays usable at any zoom.
        Vector3? alignX,alignZ;
        void AlignPlan(Layout plan,int px,int pz,Event e)
        {
            alignX=alignZ=null;
            if(e.control || e.command || !(dragging?gesture==Mode.Room || gesture==Mode.Split:
                mode==Mode.Room || mode==Mode.Split))return;
            float reach=Mathf.Clamp(HandleUtility.GetHandleSize(pointer)*75,10,180);
            float bestX=reach,bestZ=reach;
            foreach(var c in plan.corners)
            {
                float dx=Math.Abs(px-c.x),dz=Math.Abs(pz-c.z);
                if(dx<bestX){bestX=dx;alignX=Pos(c.x,c.z);}
                if(dz<bestZ){bestZ=dz;alignZ=Pos(c.x,c.z);}
            }
            if(alignX.HasValue)x=Mathf.RoundToInt(alignX.Value.x*1000);
            if(alignZ.HasValue)z=Mathf.RoundToInt(alignZ.Value.z*1000);
        }

        void PlanGuides()
        {
            if(!(dragging?gesture==Mode.Room || gesture==Mode.Split:mode==Mode.Room || mode==Mode.Split || chain))return;
            Handles.color=Guide;
            var pt=Pos(x,z);
            void Link(Vector3? at)
            {
                if(!at.HasValue || (at.Value-pt).sqrMagnitude<.001f)return;
                Handles.DrawDottedLine(at.Value,pt,4);
                Handles.DrawWireDisc(at.Value,Vector3.up,HandleUtility.GetHandleSize(pt)*.055f);
            }
            Link(alignX);Link(alignZ);
        }

        bool DrawingOnGround=>mode==Mode.Split || mode==Mode.Box || mode==Mode.Room || blocks.Length==0;
        Color PlanFloor(Layout plan,int id)
        {
            if(mode==Mode.Finish)
            {
                var coating=plan.FinishAt(Part.Floor,id);
                int index=Array.IndexOf(CoatingKeys,coating.material);
                if(coating.repeat>0 && index>=0)return Color.Lerp(PlanPaper,Finishes[index],.6f);
            }
            return id==focusedRoom?new Color32(234,248,244,255):PlanPaper;
        }

        float PlanPixel()
        {
            float span=Vector2.Distance(HandleUtility.WorldToGUIPoint(Vector3.zero),
                HandleUtility.WorldToGUIPoint(Vector3.right));
            return 1/Mathf.Max(.001f,span);
        }

        void PlanStamp(Vector3 at,string title,Color ink,Color back,int size,bool bold)
        {
            var center=HandleUtility.WorldToGUIPoint(at);
            var style=U.Style(ink,size,false,bold);
            var dim=style.CalcSize(new GUIContent(title));
            var rect=new Rect(Mathf.Round(center.x-dim.x*.5f)-4,Mathf.Round(center.y)-10,dim.x+8,20);
            Handles.BeginGUI();
            U.Fill(rect,back);GUI.Label(rect,title,style);
            Handles.EndGUI();
        }

        // Exterior dimension chains use wall axes. The inspector gives the
        // separate clear span inside the walls for a rectangular room.
        void PlanDimensions(Layout p,int left,int right,int bottom,int north)
        {
            if(!showDimensions)return;
            float px=PlanPixel();
            var color=new Color32(104,133,146,255);
            void Chain(bool vertical,int[] points)
            {
                if(points.Length<2)return;
                var corner=HandleUtility.WorldToGUIPoint(Pos(left,north));
                var opposite=HandleUtility.WorldToGUIPoint(Pos(right,bottom));
                var cam=SceneView.currentDrawingSceneView.camera;
                float w=cam.pixelWidth/EditorGUIUtility.pixelsPerPoint;
                float h=cam.pixelHeight/EditorGUIUtility.pixelsPerPoint;
                float reserved=h>=492 && !minimizedRooms?110:48;
                bool flip=vertical?corner.x-96<Mathf.Min(140,w-opposite.x):corner.y-90<Mathf.Min(65,h-reserved-opposite.y);
                float margin=vertical?(flip?w-opposite.x:corner.x-96):(flip?h-reserved-opposite.y:corner.y-90);
                var normal=(vertical?Vector3.left:Vector3.forward)*(flip?-1:1);
                var along=vertical?Vector3.forward:Vector3.right;
                float gap=vertical?Mathf.Clamp(margin-26,32,47):22;
                if(margin<gap+(vertical?20:9))return;
                Vector3 Base(int mm)=>vertical?Pos(flip?right:left,mm):Pos(mm,flip?bottom:north);
                void Mark(int mm,float offset,bool extension)
                {
                    var v=Base(mm)+normal*offset*px;
                    Handles.color=color;
                    Handles.DrawLine(extension?Base(mm)+normal*px*8:v-normal*px*4,v+normal*px*5);
                    Handles.DrawAAPolyLine(1.8f,v-(normal+along)*3*px,v+(normal+along)*3*px);
                }
                void Span(int a,int b,float offset,bool overall)
                {
                    var from=Base(a)+normal*offset*px;var to=Base(b)+normal*offset*px;
                    Handles.color=color;
                    Handles.DrawLine(from,to);
                    float available=(to-from).magnitude/px;
                    string title=$"{(b-a)*.001f:0.###} m";
                    if(available<(vertical?26:U.Style(DimensionInk,12).CalcSize(new GUIContent(title)).x+14))return;
                    PlanStamp((from+to)*.5f,title,overall?U.Text:DimensionInk,U.Canvas,overall?13:12,overall);
                }
                int last=points.Length-1;
                if(last>1 && margin>=gap+(vertical?89:39))
                {
                    for(int i=0;i<last;i++)Span(points[i],points[i+1],gap,false);
                    foreach(var at in points)Mark(at,gap,true);
                    gap+=vertical?64:27;
                }
                Span(points[0],points[last],gap,true);
                Mark(points[0],gap,true);Mark(points[last],gap,true);
            }
            var joints=new HashSet<int>(p.walls.Where(w=>w.Exterior).SelectMany(w=>new[]{w.start,w.end}));
            var ends=p.corners.Where(c=>joints.Contains(c.id)).ToArray();
            Chain(false,ends.Select(c=>c.x).Append(left).Append(right).Distinct().OrderBy(x=>x).ToArray());
            Chain(true,ends.Select(c=>c.z).Append(bottom).Append(north).Distinct().OrderBy(z=>z).ToArray());
        }

        // Footprints use the same dimensions, local centre and yaw as the mesh.
        // A few strokes distinguish a seat from a bed even without textures.
        void FurnitureSymbol(Furnishing f,bool active)
        {
            var card=FurnitureCard.Get(f.model);
            var bounds=card.mesh.bounds;
            var m=FurnitureCard.Matrix(f);
            var half=bounds.extents;
            Color fill=active?U.Light:card.kind==4?new Color32(240,243,240,255):
                card.kind==0 || card.kind==5?new Color32(222,235,233,255):new Color32(242,234,219,255);
            Color stroke=active?U.Teal:new Color32(111,134,136,255);
            if(active && error!=null)stroke=Bad;
            Vector3 Pt(float a,float b)=>m.MultiplyPoint3x4(bounds.center+new Vector3(half.x*a,0,half.z*b));
            void Box(float x0,float z0,float x1,float z1)
            {
                Handles.color=Color.white;
                Handles.DrawSolidRectangleWithOutline(new[]{Pt(x0,z0),Pt(x0,z1),Pt(x1,z1),Pt(x1,z0)},fill,stroke);
            }
            void Line(float x0,float z0,float x1,float z1)
            {
                Handles.color=stroke;Handles.DrawLine(Pt(x0,z0),Pt(x1,z1));
            }
            if(card.key=="chabudai" || card.key=="chinese_stool" || card.key=="pedestal")
            {
                Handles.color=fill;Handles.DrawSolidDisc(Pt(0,0),Vector3.up,half.x*m.lossyScale.x);
                Handles.color=stroke;Handles.DrawWireDisc(Pt(0,0),Vector3.up,half.x*m.lossyScale.x);
                return;
            }
            Box(-1,-1,1,1);
            if(Mathf.Min(half.x,half.z)*m.lossyScale.x/PlanPixel()<7)return;
            if(card.kind==0)
            {
                float inset=Mathf.Clamp(.11f/half.x,.06f,.26f);
                Box(-1,.6f,1,1);
                Box(-1,-1,-1+inset,.6f);Box(1-inset,-1,1,.6f);
                int count=Mathf.Clamp(Mathf.RoundToInt(half.x*2/.76f),1,4);
                for(int i=1;i<count;i++)
                {
                    float x=Mathf.Lerp(-1+inset,1-inset,(float)i/count);
                    Line(x,-1,x,.6f);
                }
            }
            else if(card.kind==5)
            {
                Box(-.87f,.48f,-.07f,.90f);Box(.07f,.48f,.87f,.90f);
                Line(-1,.32f,1,.32f);Line(-1,.18f,1,.18f);
            }
            else if(card.kind==2)
            {
                Line(-1,-1,1,1);Line(-1,1,1,-1);
            }
            else if(card.kind==1 || card.kind==4)Box(-.91f,-.88f,.91f,.88f);
        }
    }
}
