using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        Aperture nextAperture;
        readonly List<Vector2Int> loop=new List<Vector2Int>();
        int drawing;
        int chamfer=80;
        bool FormPanel(Block b)
        {
            int kind=GUILayout.Toolbar((int)b.form,new[]{"方块","斜坡","圆柱","切角","描边"},GUILayout.Height(25));
            int angle=EditorGUILayout.DelayedIntField("水平旋转 (°)",b.yaw);
            int bevel=b.form==Form.Chamfer?EditorGUILayout.DelayedIntField("倒角 (mm)",b.bevel):
                Mathf.Min(chamfer,(Mathf.Min(b.x1-b.x0,b.z1-b.z0)-1)/2);
            if(kind==(int)Form.Polygon && b.form!=Form.Polygon) BeginPath(b.source);
            else if(kind>=0 && (kind!=(int)b.form || angle!=b.yaw || b.form==Form.Chamfer && bevel!=b.bevel))
            {
                if(SafeEdit(()=>target.plan.ShapeBox(b.source,(Form)kind,angle,bevel,b.path),"白盒造型"))
                {drawing=0;if(kind==(int)Form.Chamfer) chamfer=bevel;}
                return true;
            }
            if(b.form==Form.Polygon && GUILayout.Button("重画轮廓")) BeginPath(b.source);
            if(drawing==b.source) return PathPanel(points=>target.plan.ShapeBox(b.source,Form.Polygon,angle,0,points));
            if(b.Shaped) GUILayout.Label("拖顶面调高，平面拖动位置。宽度和进深按旋转前计算。",EditorStyles.wordWrappedLabel);
            return false;
        }
        bool CutShapePanel(Cutout c)
        {
            int kind=GUILayout.Toolbar((int)c.shape,new[]{"矩形","圆形","拱形","描边"},GUILayout.Height(26));
            if(kind==(int)Aperture.Polygon && c.shape!=Aperture.Polygon) BeginPath(c.id);
            else if(kind>=0 && kind!=(int)c.shape)
            {
                c.shape=(Aperture)kind;c.path=null;
                if(c.shape!=Aperture.Rectangle) c.depth=0;
                drawing=0;SafeEdit(()=>target.plan.SetCut(c),"更换洞形");return true;
            }
            if(c.shape==Aperture.Polygon && GUILayout.Button("重画洞口")) BeginPath(c.id);
            if(drawing==c.id) return PathPanel(points=>
            {
                c.shape=Aperture.Polygon;c.path=points;c.depth=0;
                return target.plan.SetCut(c);
            });
            return false;
        }
        void BeginPath(int key) {drawing=key;loop.Clear();}
        bool PathPanel(System.Func<int[],Layout> change)
        {
            GUILayout.Label("沿轮廓依次点角，自动闭合。右键退一点。",EditorStyles.wordWrappedLabel);
            Rect r=GUILayoutUtility.GetRect(100,180,GUILayout.ExpandWidth(true));
            Vector2 Screen(Vector2Int a)=>new Vector2(r.x+a.x*r.width/20,r.yMax-a.y*r.height/20);
            var e=Event.current;
            var cursor=new Vector2Int(Mathf.RoundToInt(20*(e.mousePosition.x-r.x)/r.width),
                Mathf.RoundToInt(20*(r.yMax-e.mousePosition.y)/r.height));
            if(e.type==EventType.Repaint)
            {
                EditorGUI.DrawRect(r,Ink);
                for(int i=0;i<=20;i++)
                {
                    var tint=new Color(1,1,1,i%5==0?.20f:.06f);
                    EditorGUI.DrawRect(new Rect(r.x+i*r.width/20,r.y,1,r.height),tint);
                    EditorGUI.DrawRect(new Rect(r.x,r.y+i*r.height/20,r.width,1),tint);
                }
                var old=Handles.color;Handles.color=Accent;
                for(int i=0;i<loop.Count;i++)
                {
                    var p=Screen(loop[i]);EditorGUI.DrawRect(new Rect(p.x-3,p.y-3,6,6),Warm);
                    Handles.DrawAAPolyLine(3,p,Screen(loop[(i+1)%loop.Count]));
                }
                Handles.color=old;
            }
            if(e.type==EventType.MouseDown && r.Contains(e.mousePosition))
            {
                if(e.button==0 && loop.Count<64 && !loop.Contains(cursor)) loop.Add(cursor);
                else if(e.button==1 && loop.Count>0) loop.RemoveAt(loop.Count-1);
                e.Use();Repaint();
            }
            GUILayout.BeginHorizontal();
            bool apply=GUILayout.Button("应用轮廓 ("+loop.Count+")");
            if(GUILayout.Button("重画")) loop.Clear();
            if(GUILayout.Button("取消")) drawing=0;
            GUILayout.EndHorizontal();
            if(apply && SafeEdit(()=>change(loop.SelectMany(v=>new[]{v.x*500,v.y*500}).ToArray()),"应用轮廓")) drawing=0;
            return true;
        }
    }
}
