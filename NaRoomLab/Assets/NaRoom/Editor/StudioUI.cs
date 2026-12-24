using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace NaRoom
{
    // Explicit foregrounds keep the same contrast under both Unity skins.
    internal static class StudioUI
    {
        public static readonly Color Canvas=new Color32(244,248,248,255), Navy=new Color32(27,39,53,255),
            Panel=new Color32(39,55,73,255), Light=new Color32(214,247,240,255),
            Teal=new Color32(0,117,106,255), Mint=new Color32(133,233,213,255),
            Soft=new Color32(193,211,224,255), Text=new Color32(18,46,61,255);
        static readonly Dictionary<(Color,int,bool,bool),GUIStyle> styles=new Dictionary<(Color,int,bool,bool),GUIStyle>();
        public static GUIStyle Style(Color color,int size=13,bool left=false,bool bold=true)
        {
            var key=(color,size,left,bold);
            if(styles.TryGetValue(key,out var style)) return style;
            style=new GUIStyle{fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,
                alignment=left?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter,
                clipping=TextClipping.Clip,wordWrap=left};
            style.normal.textColor=style.hover.textColor=style.active.textColor=color;
            return styles[key]=style;
        }
        public static void Fill(Rect r,Color c)
        {
            if(Event.current.type==EventType.Repaint) EditorGUI.DrawRect(r,c);
        }
        public static void Label(Rect r,string text,Color c,int size=13,bool left=false,bool bold=true)
        {
            if(Event.current.type==EventType.Repaint) GUI.Label(r,text,Style(c,size,left,bold));
        }
        public static void Paper(Rect r)
        {
            Fill(new Rect(r.x-1,r.y-1,r.width+2,r.height+3),new Color(.14f,.25f,.31f,.14f));
            Fill(r,Color.white);
        }
        public static bool Button(Rect r,string title,bool on=false,bool dark=true)
        {
            bool click=GUI.Button(r,GUIContent.none,GUIStyle.none);
            bool hover=r.Contains(Event.current.mousePosition);
            Fill(r,dark?(on?Mint:hover?new Color32(60,84,102,255):Panel):(on?Light:hover?Canvas:Color.white));
            Label(r,title,dark?(on?Text:Color.white):(on?Teal:Text));
            if(hover) EditorGUIUtility.AddCursorRect(r,MouseCursor.Link);
            return click;
        }
        public static Rect Row(float h=32)=>GUILayoutUtility.GetRect(1,h,GUILayout.ExpandWidth(true));
        public static bool Action(string text,bool on=false,float h=32)
        {
            bool result=Button(Row(h),text,on); GUILayout.Space(4);return result;
        }
        public static int Options(string[] labels,int selected,int cols=3)
        {
            int index=-1;
            for(int i=0;i<labels.Length;i+=cols)
            {
                var row=Row(31);float w=(row.width+4)/cols;
                for(int j=0;j<cols && i+j<labels.Length;j++)
                    if(Button(new Rect(row.x+w*j,row.y,w-4,row.height),labels[i+j],selected==i+j)) index=i+j;
                GUILayout.Space(4);
            }
            return index;
        }
        public static void Title(string text)=>Label(Row(36),text,Color.white,16,true);
        public static void Note(string text)
        {
            var style=Style(Soft,13,true,false);
            float w=Mathf.Max(140,EditorGUIUtility.currentViewWidth-48);
            float height=Mathf.Max(24,style.CalcHeight(new GUIContent(text),w)+3);
            GUILayout.Label(text,style,GUILayout.Height(height));GUILayout.Space(5);
        }
        public static void Line()
        {
            GUILayout.Space(7);Fill(Row(1),new Color(.54f,.65f,.72f,.26f));GUILayout.Space(7);
        }
        public static void Icon(Rect rect,int glyph,Color color)
        {
            if(Event.current.type!=EventType.Repaint) return;
            var old=Handles.color;
            Handles.color=color;
            void Stroke(params int[] coords)
            {
                var pts=new Vector3[coords.Length/2];
                for(int i=0;i<pts.Length;i++) pts[i]=new Vector3(rect.center.x-11+coords[2*i],rect.y+coords[2*i+1],0);
                Handles.DrawAAPolyLine(2.2f,pts);
            }
            switch(glyph)
            {
                case 0: Stroke(3,2,19,10,12,12,9,20,3,2); Stroke(12,12,18,19);break;
                case 1: Stroke(1,7,11,2,21,7,21,15,11,20,1,15,1,7,11,12,21,7);Stroke(11,12,11,20);break;
                case 2: Stroke(1,19,1,9,12,3,21,8,21,18,12,13,1,19);Stroke(12,3,12,13);break;
                case 3: Stroke(3,20,3,2,18,2,18,20,6,17,6,3);Stroke(14,11,16,11);break;
                case 4: Stroke(2,18,2,3,20,3,20,18,2,18);Stroke(11,3,11,18);Stroke(0,21,22,21);Stroke(4,11,8,7);break;
                case 5: Stroke(1,20,1,15,6,15,6,10,12,10,12,5,18,5,18,20,1,20);break;
                case 6: Stroke(1,15,9,4,14,4,21,15,1,15);Stroke(14,4,7,15);Stroke(5,16,5,20,18,20,18,16);break;
                case 8: Stroke(3,5,3,17,19,17,19,5,3,5);Stroke(9,5,9,17);Stroke(9,9,19,9);break;
                case 9: Stroke(2,5,11,1,20,5,20,17,11,21,2,17,2,5,11,9,20,5);Stroke(11,9,11,21);break;
                case 10: Stroke(2,5,5,2,16,2,20,5,20,17,16,20,5,20,2,17,2,5,5,8,16,8,20,5);break;
                case 11: Stroke(8,6,1,6,1,16,8,16);Stroke(14,6,21,6,21,16,14,16);Stroke(11,1,11,21);break;
                default: for(int j=3;j<=19;j+=8) Fill(new Rect(rect.center.x-12+j,rect.y+9,3,3),color);break;
            }
            Handles.color=old;
        }
    }
}
