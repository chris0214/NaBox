using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        // Own text and background as a pair. In particular, don't inherit a
        // light-skin text colour when a tool is active or the cursor is over it.
        static readonly Color Paper=new Color32(248,250,253,255);
        static readonly Color HoverFill=new Color32(219,235,244,255);
        static readonly Color SelectedFill=new Color32(0,95,91,255);
        static readonly Color WarningFill=new Color32(139,39,40,255);
        static readonly Color Divider=new Color32(174,193,205,255);
        const int PartsTool=10,BatchTool=11,FinishTool=12,DecorTool=13;
        static string CommandName(int i)=>i==DecorTool?"家具":i==FinishTool?"装修":i==BatchTool?"多选":i==PartsTool?"构件":Commands[i];
        static readonly int[] PlanTools={0,BatchTool,1,2,3,4,5,PartsTool,DecorTool,FinishTool,6,7,8};
        static readonly int[] ModelTools={0,BatchTool,1,2,3,4,5,PartsTool,DecorTool,FinishTool,6,7,8};
        const int More=9;
        static readonly int[] WalkTools={8};
        static readonly int[] CompactPlan={0,1,2,3,PartsTool,7,More};
        static readonly int[] CompactModel={0,4,5,PartsTool,6,More};
        static readonly int[] Basics={0,1,More};
        static readonly int[] Minimal={0,More};
        static readonly int[] MenuOnly={More};
        GUIStyle darkText,tipText;
        GUIStyle Caption => label ?? (label=MakeText(Color.white));
        GUIStyle ToolText => darkText ?? (darkText=MakeText(Ink));
        GUIStyle TipText => tipText ?? (tipText=MakeText(Color.white,true));

        static GUIStyle MakeText(Color foreground,bool wrap=false)
        {
            var style=new GUIStyle {
                fontSize=14, fontStyle=wrap?FontStyle.Normal:FontStyle.Bold, alignment=TextAnchor.MiddleCenter,
                wordWrap=wrap,clipping=TextClipping.Clip
            };
            foreach(var state in new[]{style.normal,style.active,style.hover,style.focused,
                style.onNormal,style.onActive,style.onHover,style.onFocused})
                state.textColor=foreground;
            return style;
        }

        static void DrawText(Rect rect,string text,GUIStyle style)
        {
            Color color=GUI.color, content=GUI.contentColor;
            GUI.color=GUI.contentColor=Color.white;
            try { GUI.Label(rect,text,style); }
            finally { GUI.contentColor=content; GUI.color=color; }
        }

        static string WallName(Wall w)=>w.bow!=0?"弧墙":w.free?"斜墙":w.Shared?"共用墙":w.Exterior?"外墙":"墙段";

        // Keep a single row so tools don't intercept drags in the middle of a small view.
        internal readonly struct Bar
        {
            public readonly int[] tools;
            public readonly Rect bounds;
            readonly float unit;
            public Bar(float width,bool plan,bool walk)
            {
                // Reserve space for the stock Unity tools on the left and the orientation gizmo on the right.
                const float left=44, right=114;
                float available=Mathf.Max(44,width-left-right);
                int capacity=Math.Max(1,(int)((available-8)/36));
                var full=plan?PlanTools:ModelTools;
                var compact=plan?CompactPlan:CompactModel;
                tools=walk?WalkTools:capacity>=full.Length?full:capacity>=compact.Length?compact:
                    capacity>=3?Basics:capacity==2?Minimal:MenuOnly;
                unit=Mathf.Min(walk?116:70,Mathf.Floor((available-8)/tools.Length));
                float bw=unit*tools.Length+8;
                float x=Mathf.Max(left,Mathf.Min((width-bw)*.5f,width-right-bw));
                bounds=new Rect(Mathf.Floor(x),10,bw,46);
            }
            public Rect Cell(int index)
            {
                return new Rect(bounds.x+6+index*unit,bounds.y+6,unit-4,34);
            }
            public Rect Selection(float width,float height)
            {
                float w=Mathf.Min(width-60,336);
                return new Rect(Mathf.Max(44,Mathf.Floor((width-w)*.5f)),height-50,w,38);
            }
        }

        static void Card(Rect r,Color fill)
        {
            EditorGUI.DrawRect(new Rect(r.x-1,r.y,r.width+2,r.height+2),new Color(0,0,0,.32f));
            EditorGUI.DrawRect(r,fill);
        }

        void ButtonFace(Rect r,string text,bool active,bool over)
        {
            if(active || over) EditorGUI.DrawRect(r,active?SelectedFill:HoverFill);
            DrawText(r,text,active?Caption:ToolText);
            if(active) EditorGUI.DrawRect(new Rect(r.center.x-11,r.yMax-4,22,2),Accent);
        }

        void PaintBar(Bar bar, bool top, float width,float height,Vector2 mouse,Wall selection)
        {
            Color tint=GUI.color;
            GUI.color=Color.white;
            try
            {
                Card(bar.bounds,Paper);
                for(int j=0;j<bar.tools.Length;j++)
                {
                    int i=bar.tools[j];
                    Rect r=bar.Cell(j);
                    if((i==4 || i==6 || i==7 && top) && j>0 && bar.tools[j-1]<6)
                        EditorGUI.DrawRect(new Rect(r.x-2,r.y+6,1,22),Divider);
                    bool on=i!=More && IsActive(i,top);
                    string title=roam?(r.width<68?"退出":"退出漫游"):i==More?"更多":CommandName(i);
                    ButtonFace(r,title,on,r.Contains(mouse));
                }
                if(selection.id!=0)
                {
                    Rect strip=bar.Selection(width,height);
                    Card(strip,Ink);
                    Rect action=ActionRect(strip);
                    string title=WallName(selection)+"   "+(selection.Length*.001f).ToString("0.##")+" m";
                    DrawText(new Rect(strip.x,strip.y,action.x-strip.x,strip.height),title,Caption);
                    EditorGUI.DrawRect(action,action.Contains(mouse)?HoverFill:Paper);
                    DrawText(action,selection.Exterior?"+  加一间":target.plan.openings.Any(o=>o.wall==selection.id)?"调整门洞":"居中开门",ToolText);
                    if(error==null) return;
                }
                if(cutSelection!=0 && (!dragging || depthSliding) && error==null && !roam) return;
                string tip=error??Advice(top);
                GUIContent content=new GUIContent(tip);
                float bw=Mathf.Min(width-56,TipText.CalcSize(content).x+38);
                float bh=Mathf.Max(34,TipText.CalcHeight(content,Mathf.Max(1,bw-20))+14);
                var foot=new Rect(Mathf.Max(44,Mathf.Floor((width-bw)*.5f)),height-bh-(selection.id!=0?56:14),bw,bh);
                if(foot.y>bar.bounds.yMax+8)
                {
                    Card(foot,error==null?Ink:WarningFill);
                    foot.xMin+=10; foot.xMax-=10;
                    DrawText(foot,tip,TipText);
                }
            }
            finally { GUI.color=tint; }
        }

        static Rect ActionRect(Rect strip)
        {
            float w=Mathf.Min(strip.width*.46f,116);
            return new Rect(strip.xMax-w-4,strip.y+4,w,strip.height-8);
        }

        bool IsActive(int i,bool top) => i==DecorTool?mode==Mode.Furniture:i==FinishTool?mode==Mode.Finish:i==BatchTool?mode==Mode.Batch:i==PartsTool?mode==Mode.Parts:i<6?mode==Palette[i]:i==8?roam:top==(i==6);

        void ChooseTool(SceneView view,int i)
        {
            if(i==More)
            {
                var menu=new GenericMenu();
                foreach(int item in ModelTools)
                    menu.AddItem(new GUIContent(CommandName(item)),IsActive(item,Top(view)),()=>ChooseTool(view,item));
                menu.ShowAsContext();
            }
            else if(i==DecorTool) ChangeMode(Mode.Furniture);
            else if(i==FinishTool) ChangeMode(Mode.Finish);
            else if(i==BatchTool) StartBatch(mode==Mode.Parts?partID:mode==Mode.Furniture?decorId:solidId);
            else if(i==PartsTool) ChangeMode(Mode.Parts);
            else if(i<6) ChangeMode(Palette[i]);
            else if(i==8) ToggleRoam(view);
            else { if(mode==Mode.Select) ChangeMode(Mode.Smart); Frame(i==6); }
        }

        bool DrawBar(SceneView view,Event e,int id)
        {
            float width=view.position.width;
            bool top=Top(view);
            var bar=new Bar(width,top,roam);
            var mouse=e.mousePosition;
            Wall selection=selected!=0 && !dragging && !roam && mode==Mode.Smart
                ? target.plan.walls.Find(w=>w.id==selected) : default;
            if(e.type==EventType.Repaint)
            {
                Handles.BeginGUI();
                try { PaintBar(bar,top,width,view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint,mouse,selection); }
                finally { Handles.EndGUI(); }
            }
            if(LevelBar(view,e,bar.bounds)) return true;
            if(mode==Mode.Box && BoxBar(view,e)) return true;
            if(mode==Mode.Parts && PartBar(view,e)) return true;
            if(CutBar(width,view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint,e,id)) return true;
            if(dragging || looking) return false;
            var strip=bar.Selection(width,view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint);
            bool context=selection.id!=0 && strip.Contains(mouse);
            if(!bar.bounds.Contains(mouse) && !context) return false;
            if(e.type==EventType.MouseMove)
            {
                hover=default; wall=0; view.Repaint(); return true;
            }
            if(e.type!=EventType.MouseDown || e.button!=0) return false;
            if(context)
            {
                if(ActionRect(strip).Contains(mouse))
                {
                    if(selection.Exterior) AddRoom(selection);
                    else if(target.plan.openings.Any(o=>o.wall==selection.id)) ChangeMode(Mode.Door);
                    else CenterDoor(selection);
                }
            }
            else for(int j=0;j<bar.tools.Length;j++)
            {
                if(!bar.Cell(j).Contains(mouse)) continue;
                ChooseTool(view,bar.tools[j]);
                break;
            }
            e.Use(); Repaint(); view.Repaint();
            return true;
        }
    }
}
