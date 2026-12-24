using System;
using UnityEditor;
using UnityEngine;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        // Only hold immutable plans. No mesh, undo record or room is created
        // until one of the two results has been chosen.
        sealed class WallOffer
        {
            public Layout original,expanded,separate;
            public Wall edge;
            public string unavailable;
            public int distance;
            public bool showPartition;
        }
        WallOffer wallOffer;
        bool OfferWallChoice(SceneView view)
        {
            if(!studio || !Top(view) || gesture!=Mode.Push || pressed.Solid || keepPartition ||
               mode!=Mode.Smart || delta==0)return false;
            var edge=origin.GetWall(wall);
            if(!edge.Exterior || !(edge.breakStart || edge.breakEnd) ||
               (delta<0?edge.minus:edge.plus)!=0)return false;
            var choice=new WallOffer{original=origin,expanded=preview,edge=edge,distance=delta};
            if(Math.Abs(delta)<Layout.MinRoom)choice.unavailable="独立房间至少要拉出 0.5 m";
            else try {choice.separate=preview.KeepPartition(edge);}
            catch(LayoutError ex){choice.unavailable=ex.Message;}
            wallOffer=choice;
            return true;
        }

        void ChooseWall(int option)
        {
            var choice=wallOffer;
            if(choice==null)return;
            if(option==2 && choice.separate==null)return;
            wallOffer=null;
            if(option!=0 && target && choice.original==target.plan)
            {
                var next=option==2?choice.separate:choice.expanded;
                if(SafeEdit(()=>next,option==2?"保留原墙建隔间":"扩大房间"))
                {
                    var edge=choice.edge;
                    selected=edge.free?edge.id:next.walls.Find(w=>w.vertical==edge.vertical && w.line==edge.line+choice.distance &&
                        w.a<=edge.a && w.b>=edge.b).id;
                }
            }
            Repaint(); SceneView.RepaintAll();
        }

        void WallChoiceGUI(SceneView view,Event e,int id)
        {
            var choice=wallOffer;
            if(choice.original!=target.plan || !studio){ChooseWall(0);return;}
            if(e.type==EventType.Layout)HandleUtility.AddDefaultControl(id);
            if(e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape ||
               e.type==EventType.MouseDown && e.button==1 && !e.alt)
            {e.Use();ChooseWall(0);return;}
            float w=Mathf.Min(view.position.width-16,400);
            float left=(view.position.width-w)*.5f;
            float y=Mathf.Max(16,view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint-98);
            float part=(w-78)*.5f;
            var first=new Rect(left+6,y+35,part,34);
            var second=new Rect(first.xMax+4,y+35,part,34);
            var cancel=new Rect(second.xMax+4,y+35,58,34);
            if(e.type==EventType.Repaint)
            {
                Handles.BeginGUI();
                U.Fill(new Rect(left,y,w,75),U.Navy);
                U.Label(new Rect(left+5,y+1,w-10,32),choice.unavailable??"虚线是原墙，想保留它吗？",Color.white);
                void Draw(Rect r,string caption,bool enabled)
                {
                    bool on=enabled && r.Contains(e.mousePosition);
                    U.Fill(r,on?U.Mint:U.Panel);
                    U.Label(r,caption,!enabled?U.Soft:on?U.Text:Color.white,12);
                }
                Draw(first,"打通，扩大房间",true);
                Draw(second,"留墙，独立房间",choice.separate!=null);
                Draw(cancel,"取消",true);
                Handles.EndGUI();
            }
            if(e.type==EventType.MouseMove)
            {
                choice.showPartition=choice.separate!=null && second.Contains(e.mousePosition);
                view.Repaint();
            }
            if(e.type==EventType.MouseDown && !e.alt && e.button==0)
            {
                int option=first.Contains(e.mousePosition)?1:second.Contains(e.mousePosition)?2:cancel.Contains(e.mousePosition)?0:-1;
                e.Use();if(option>=0)ChooseWall(option);
            }
        }

        int conflictId;
        string conflictText;
        void ExplainConflict(LayoutError ex)
        {
            error=ex.Message;
            conflictId=0;
            if(!studio || ex.opening==0 || !target)return;
            var plan=target.plan;
            if(!plan.openings.Exists(d=>d.id==ex.opening) &&
               !plan.cuts.Exists(c=>c.wall && c.id==ex.opening))return;
            conflictId=ex.opening;
            conflictText=error;
        }

        void DrawEditFeedback(bool top)
        {
            if(wallOffer!=null && !wallOffer.showPartition && wallOffer.original==target.plan)
            {
                Wall w=wallOffer.edge;
                Handles.color=Active;
                var line=WallLine(w);
                for(int i=1;i<line.Length;i++)Handles.DrawDottedLine(line[i-1],line[i],4);
            }
            if(conflictId==0 || error!=conflictText || !target)return;
            var plan=target.plan;
            var door=plan.openings.Find(d=>d.id==conflictId);
            var cut=plan.cuts.Find(c=>c.id==conflictId && c.wall);
            if(door.id==0 && cut.id==0)return;
            var host=plan.walls.Find(w=>w.id==(door.id!=0?door.wall:cut.host));
            if(host.id==0)return;
            var f=plan.fixtures.Find(m=>m.Frame && m.anchor==conflictId);
            string name=f.id==0?"洞口":f.kind==FixtureKind.Window?"窗":"门";
            var a=At(host,door.id!=0?host.a+door.Left:cut.left);
            var b=At(host,door.id!=0?host.a+door.Right:cut.right);
            if(!top){var offset=Vector3.up*((door.id!=0?door.height:cut.bottom+cut.top)*.0005f);a+=offset;b+=offset;}
            Handles.color=Bad;
            Handles.DrawAAPolyLine(8,a,b);
            var center=(a+b)*.5f;
            var camera=SceneView.currentDrawingSceneView.camera;
            Badge(center+camera.transform.up*(HandleUtility.GetHandleSize(center)*.36f),
                $"{target.level+1} 楼 · 这处{name}挡住了",WarningFill);
        }
    }
}
