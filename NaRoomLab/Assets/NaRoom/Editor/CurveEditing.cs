using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        enum CurveTool { None,Bend,Corner,Round }
        struct CurveGrip
        {
            public CurveTool tool;
            public int corner;
            public Vector3 anchor;
            public Vector2 center;
            public Rect rect;
            public PlanPoint axis;
        }
        CurveGrip curveGrip;
        string curveReadout;
        bool circleRoom;
        bool CircleRoom=>mode==Mode.Room && studio && circleRoom;
        int CircleRadius=>Snap((float)new PlanPoint(x-sx,z-sz).Length*.001f);
        static Vector3 World(PlanPoint p)=>Pos(p.X,p.Z);
        static Vector3 WallAxis(Wall w)=>new Vector3((float)w.NormalDir.x,0,(float)w.NormalDir.z);
        static Vector3[] WallLine(Wall w,float height=0)=>w.Samples().Select(p=>World(p)+Vector3.up*height).ToArray();
        bool HasRigidCuts(int id)=>target.plan.cuts.Any(c=>c.wall && c.host==id && (c.shape!=Aperture.Rectangle || c.depth!=0));

        // Compute the grips in screen points. The wall itself remains an uninterrupted push target.
        IEnumerable<CurveGrip> CurveGrips(bool top)
        {
            var plan=target.plan;
            var w=plan.walls.Find(a=>a.id==selected);
            if(w.id==0 || !top && openSides.Contains(w.id))yield break;
            Vector3 up=Vector3.up*(top?0:2.8f);
            Vector2 GUIAt(PlanPoint p)=>HandleUtility.WorldToGUIPoint(World(p)+up);
            CurveGrip Grip(CurveTool tool,int corner,PlanPoint at,PlanPoint axis,float gap,float width)
            {
                var pt=GUIAt(at);
                var dir=(GUIAt(at+axis*1000)-pt).normalized;
                var centre=pt+dir*gap;
                if(tool==CurveTool.Bend)
                {
                    float max=SceneView.currentDrawingSceneView.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint;
                    if(centre.y<106 || centre.y>max-92 || centre.x<58 || centre.x>SceneView.currentDrawingSceneView.position.width-58)
                        centre=pt-dir*gap;
                }
                return new CurveGrip{tool=tool,corner=corner,anchor=World(at)+up,axis=axis,center=centre,
                    rect=new Rect(centre.x-width/2,centre.y-12,width,24)};
            }
            var n=(w.Q-w.P).Unit.Left;
            if(!HasRigidCuts(w.id))
                yield return Grip(CurveTool.Bend,0,w.At(.5),n*((w.vertical?w.minus:w.plus)!=0?1:-1),42,52);
            if(!top)yield break;
            foreach(int key in new[]{w.start,w.end})
            {
                var at=key==w.start?w.P:w.Q;
                if(plan.walls.Count(a=>a.start==key || a.end==key)>2)continue;
                yield return Grip(CurveTool.Corner,key,at,default,0,24);
                if(!plan.CanRound(key))continue;
                var adjacent=plan.walls.First(a=>a.id!=w.id && (a.start==key || a.end==key));
                var bisector=(w.Away(key)+adjacent.Away(key)).Unit;
                var grip=Grip(CurveTool.Round,key,at,bisector,54,46);
                var bend=Grip(CurveTool.Bend,0,w.At(.5),n*((w.vertical?w.minus:w.plus)!=0?1:-1),42,52);
                if(grip.rect.Overlaps(bend.rect))grip=Grip(CurveTool.Round,key,at,bisector,32,36);
                if(!grip.rect.Overlaps(bend.rect) && (GUIAt(at)-GUIAt(w.At(.5))).magnitude>44)
                    yield return grip;
            }
        }
        void DrawCurveGrips(bool top)
        {
            if(mode!=Mode.Smart || selected==0 || dragging || lifting || wallOffer!=null || swapCard || stagingPart)return;
            var grips=CurveGrips(top).ToList();
            foreach(var g in grips)
            {
                if(g.tool==CurveTool.Corner)continue;
                var a=HandleUtility.WorldToGUIPoint(g.anchor);
                Handles.BeginGUI();
                Handles.color=U.Teal;Handles.DrawAAPolyLine(2,a,g.center);
                Handles.EndGUI();
            }
            Handles.BeginGUI();
            foreach(var g in grips)
            {
                bool over=g.rect.Contains(Event.current.mousePosition);
                EditorGUIUtility.AddCursorRect(g.rect,MouseCursor.MoveArrow);
                var at=g.center;
                if(g.tool==CurveTool.Corner)
                {
                    U.Fill(new Rect(at.x-8,at.y-8,16,16),over?U.Teal:U.Navy);
                    U.Fill(new Rect(at.x-5,at.y-5,10,10),Color.white);
                }
                else
                {
                    bool bend=g.tool==CurveTool.Bend;
                    U.Fill(new Rect(g.rect.x-1,g.rect.y-1,g.rect.width+2,g.rect.height+2),Color.white);
                    U.Fill(g.rect,over?U.Navy:bend?U.Teal:U.Light);
                    U.Label(g.rect,bend?"拉弧":"圆角",bend || over?Color.white:U.Teal,13,false);
                }
            }
            Handles.EndGUI();
        }

        Layout CurvePreview(Event e)
        {
            var w=origin.GetWall(selected);
            if((e.mousePosition-down).sqrMagnitude<9)return origin;
            var ray=SheetRay(e.mousePosition);var before=SheetRay(down);
            var plane=new Plane(Vector3.up,curveGrip.anchor);
            if(!plane.Raycast(ray,out float a) || !plane.Raycast(before,out float b))
                throw new LayoutError("请稍微俯视墙顶再拖动。");
            var motion=ray.GetPoint(a)-before.GetPoint(b);
            var diff=new PlanPoint(motion.x*1000,motion.z*1000);
            bool fine=e.control || e.command;
            int Step(double mm)=>fine?(int)Math.Round(mm):Snap((float)mm*.001f);
            if(curveGrip.tool==CurveTool.Bend)
            {
                double half=(w.Q-w.P).Length*.5;
                double rise=Step(w.bow+diff.Dot((w.Q-w.P).Unit.Left));
                rise=Math.Max(-half,Math.Min(half,rise));
                if(!fine && Math.Abs(rise)<grid*.55)rise=0;
                curveReadout=rise==0?"拉直":$"弯出 {Math.Abs(rise)*.001:0.###} m";
                return origin.Bend(w.id,rise);
            }
            int key=curveGrip.corner;
            if(curveGrip.tool==CurveTool.Round)
            {
                int radius=Step(diff.Dot(curveGrip.axis));
                if(radius<=0)return origin;
                curveReadout=$"圆角半径 {radius*.001:0.###} m";
                return origin.RoundCorner(key,radius);
            }
            var desired=(key==w.start?w.P:w.Q)+diff;
            int px=Step(desired.x),pz=Step(desired.z);
            if(!fine)
            {
                double reach=Math.Max(12,Math.Min(160,PlanPixel()*7000));
                var nodes=origin.corners.Where(c=>c.id!=key);
                var cx=nodes.OrderBy(c=>Math.Abs(c.x-desired.x)).FirstOrDefault();
                var cz=nodes.OrderBy(c=>Math.Abs(c.z-desired.z)).FirstOrDefault();
                if(Math.Abs(cx.x-desired.x)<=reach)px=cx.x;
                if(Math.Abs(cz.z-desired.z)<=reach)pz=cz.z;
            }
            curveReadout=$"墙角  {px*.001:0.###}，{pz*.001:0.###} m";
            return origin.MoveCorner(key,px,pz);
        }
        bool CurveInput(SceneView view,Event e,int id)
        {
            if(mode!=Mode.Smart || selected==0 || lifting || stagingPart || swapCard)return false;
            if(curveGrip.tool==CurveTool.None)
            {
                if(dragging || e.alt || GUIUtility.hotControl!=0 ||
                   e.type!=EventType.MouseMove && (e.type!=EventType.MouseDown || e.button!=0))return false;
                var hit=CurveGrips(Top(view)).FirstOrDefault(g=>g.rect.Contains(e.mousePosition));
                if(hit.tool==CurveTool.None)return false;
                hover=default;wall=selected;cutHover=0;
                if(e.type==EventType.MouseDown)
                {
                    curveGrip=hit;hot=GUIUtility.hotControl=id;
                    dragging=true;origin=preview=target.plan;gesture=Mode.Smart;
                    error=hint=null;down=e.mousePosition;
                }
                e.Use();view.Repaint();return true;
            }
            if(origin!=target.plan || GUIUtility.hotControl!=id || e.type==EventType.Ignore ||
               e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape || e.type==EventType.MouseDown && e.button==1)
            {
                Release();error=null;
                if(e.type!=EventType.Ignore)e.Use();
                view.Repaint();Repaint();return true;
            }
            if(e.type!=EventType.MouseDrag && e.type!=EventType.MouseUp)return true;
            bool finish=e.type==EventType.MouseUp;
            try
            {
                error=null;preview=null;
                preview=CurvePreview(e);
                if(finish && preview!=origin)
                {
                    var kind=curveGrip.tool;
                    Commit(preview,kind==CurveTool.Round?"倒圆角":kind==CurveTool.Bend?"调整弧度":"移动墙角");
                    if(kind==CurveTool.Round)selected=target.plan.walls.Last().id;
                }
            }
            catch(LayoutError ex){ExplainConflict(ex);}
            finally{if(finish)Release();}
            e.Use();view.Repaint();Repaint();return true;
        }
    }
}
