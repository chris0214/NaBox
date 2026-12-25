using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        static readonly Color Ink=new Color32(23,38,55,255);
        static readonly Color Active=new Color(.015f,.42f,.39f);
        static readonly Mode[] Palette={Mode.Smart,Mode.Room,Mode.Split,Mode.Door,Mode.Box,Mode.Cut};
        static readonly string[] Commands={"编辑","建房","画墙","开门","白盒","切洞","平面","三维","漫游"};
        static readonly int[] Grids={10,50,100,250,500,1000};
        static readonly string[] GridNames={"0.01 m","0.05 m","0.1 m","0.25 m","0.5 m","1 m"};
        bool details;
        int moveKeys;
        double lastTime;
        SceneView eyeView;
        Vector3 eye;
        float yaw,pitch;
        bool looking;

        string Advice(bool top)
        {
            if(roam) return "WASD 移动   ·   右键环视   ·   Esc 返回";
            if(curveGrip.tool!=CurveTool.None)return (curveReadout??"拖动预览")+"   ·   松手确认   ·   Esc 取消";
            if(CircleRoom)return "按住圆心向外拖，松手建圆房。";
            if(studio && mode==Mode.Smart && selected!=0 && !dragging && !HasRigidCuts(selected))
                return top?"拖墙身移动   ·   拖白方块移墙角   ·   拖「拉弧」改变弧度":"拖墙身移动   ·   拖墙顶的「拉弧」改变弧度";
            if(mode==Mode.Divide)return "点墙分成两段，或沿墙拖选一段。松手后直接拉墙。";
            if(mode==Mode.Void) return "在下层拖框划出挑空  ·  同时打开上层地板  ·  Esc 退出";
            if(mode==Mode.Furniture) return FurnitureAdvice();
            if(PaintingCeiling)return top?"点房间铺天花板  ·  右侧可查看效果":"抬头点天花板，或点地面选整间房";
            if(mode==Mode.Finish) return finishPart==2?"在三维点墙的这一面  ·  Tab 换视角  ·  Esc 返回":
                "点房间地面"+(eraseCoat?"恢复":"铺设")+Coats[finishPart]+"  ·  Tab 换视角  ·  Esc 返回";
            if(mode==Mode.Batch) return dragging && !marquee?$"{(cloning?"复制":"移动")}  {x} / {z} mm  ·  {guide}  ·  Shift 暂停对齐":
                "拖框多选  ·  Shift 加减选  ·  拖动移动  ·  Ctrl 拖复制  ·  Esc 返回";
            if(studio && mode==Mode.Parts && !dragging && partID!=0 && top && draft.Frame)
            {
                if(draft.kind==FixtureKind.Window)return "沿墙拖窗，拖两端改宽度。切到室内可调窗台高度。";
                if(draft.style>0)return draft.craft==Craft.Kyoto?"推拉门沿墙打开，两旁请留出位置。":"橙色扇形是开门范围。碰到家具时试试「反向开门」。";
            }
            if(mode==Mode.Parts) return PartAdvice();
            if(mode==Mode.Box) return BoxAdvice(top);
            if(chain) return "点下一个拐角，围一圈自动铺地板。右键结束。";
            if(mode==Mode.Split) return "直接拖出直墙或斜墙，也可逐点画。右键结束。";
            if(mode==Mode.Door) return "点墙开门。拖门连续调整，右键封回。Esc 退出。";
            if(dragging && gesture==Mode.Cut && preview!=null && preview!=origin)
            {
                var tool=initialCut.id==0?preview.cuts.Last():preview.cuts.Find(c=>c.id==initialCut.id);
                return CutSize(tool)+"   ·   Esc 取消";
            }
            if(cutSelection!=0 || cutHover!=0)
            {
                var c=target.plan.cuts.Find(v=>v.id==(cutHover!=0?cutHover:cutSelection));
                return c.shape==Aperture.Rectangle?"拖中心移动   ·   拖白点改大小   ·   Ctrl 上下拖调深度":
                    "拖中心移动   ·   拖白点改大小   ·   异形洞始终贯穿";
            }
            if(mode==Mode.Cut) return top?"在白盒顶面拖出矩形，开窗请切到三维。":"在墙或白盒上拖框挖穿，可连续画。Esc 退出。";
            if(mode==Mode.Room) return FixedRoom?"点左下角建房，或拖动指定朝向。Esc 退出。":"从空地或墙边拖到对角，松手建房。";
            if(mode==Mode.Select) return "正在选择 Unity 物件。点「编辑」返回。";
            if(dragging && gesture==Mode.Room) return "松手建房   ·   Esc 取消";
            if(dragging && gesture==Mode.Push && !pressed.Solid)
            {
                if(delta==0) return "继续拖动高亮墙段   ·   Esc 取消";
                return origin.GetWall(wall).Shared ? "共用墙两边的房间会一起变大小   ·   Esc 取消" : "只移动高亮墙段，两端自动接好   ·   Esc 取消";
            }
            if(studio && !top && !isolate)return $"整栋外观  ·  正在编辑 {target.level+1} 楼  ·  改内部请点「室内」";
            if(studio && top && selected!=0 && target.plan.walls.Exists(w=>w.id==selected && w.Exterior && (w.breakStart || w.breakEnd)))
                return "已选墙段   ·   拖动高亮部分   ·   Esc 取消选择";
            if(studio && top && target.below && mode==Mode.Smart && !dragging && selected==0 && wall==0 &&
                target.below.plan.CeilingGaps(true).Any(g=>g.ContainsPoint(x,z)))
                return $"楼板开口由 {target.level} 楼控制。请点「下楼」后移动楼梯或修改挑空。";
            if(studio && partitionWall!=0 && partitionWall==selected)return "向外拉出隔间，原处保留隔墙。";
            if(selected!=0 && target.plan.walls.Exists(w=>w.id==selected && w.Exterior))
                return studio?"拖动已选墙。沿墙选一段再往外拉，可选择保留原墙。":"「加一间」向外建 3 米，自动留门。拖外墙调大小。";
            if(hover.Solid) return top?"拖动白盒移动位置，切到三维拉面。":"拖动高亮面改大小，Shift 拖动向外挤出。";
            if(wall!=0 && target.plan.walls.Exists(w=>w.id==wall))
            {
                Wall w=target.plan.GetWall(wall);
                if(w.Exterior) return "先点墙，再拖动高亮段。按 K 可只选一段。";
                if(w.Shared) return "点选后拖动共用墙，两边房间会一起调整。";
                return "拖动高亮墙段，松手确定。";
            }
            if(studio && target.plan.rooms.Count==0 && mode==Mode.Smart)return "点「房间」后拖出第一间。中键平移，滚轮缩放。";
            if(target.plan.rooms.Count==0) return "按住鼠标左键拖一个矩形，松手建第一间房。";
            if(studio)return top?"点选后拖墙   ·   中键平移   ·   滚轮缩放":sectionView?"近侧外墙暂时隐藏   ·   点「补回墙」恢复":"右键环视   ·   按住右键 + WASD 移动";
            return top?"空地拖出房间   ·   点外墙加一间   ·   拖墙改大小":"直接拖墙面或白盒   ·   Tab 回平面";
        }

        void AddRoom(Wall w,int depth=3000)
        {
            if(!SafeEdit(()=>target.plan.AttachRoom(w.id,depth),"加房间")) return;
            selected=0;
            Frame(SceneView.lastActiveSceneView && Top(SceneView.lastActiveSceneView));
            hint="已向外加一间，门已连通。拖动新外墙调整大小。";
        }

        void CenterDoor(Wall w)
        {
            if(SafeEdit(()=>target.plan.Door(w.id,w.a+w.Length/2,width),"开门洞"))
                selected=0;
        }

        void OnGUI()
        {
            if(wallOffer!=null)
            {
                var input=Event.current;
                EditorGUILayout.HelpBox(wallOffer.unavailable??"请在平面下方选择要不要保留原墙。虚线表示原墙位置。",MessageType.Info);
                if(GUILayout.Button("取消这次拖动") || input.type==EventType.KeyDown && input.keyCode==KeyCode.Escape)
                {ChooseWall(0);if(input.type==EventType.KeyDown)input.Use();}
                return;
            }
            if(SaveShortcut(Event.current))return;
            if(Event.current.type==EventType.ValidateCommand && !EditorGUIUtility.editingTextField) return;
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("点入 Game 视图，WASD 移动，右键环视，E 开关门窗，Esc 结束。",MessageType.Info);
                return;
            }
            if(sceneId!=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle || !target && SceneBuilder.Active()) Refresh();
            if(positioning){PlacementPanel();return;}
            if(studio && (projectPicker || !target)){ProjectPanel();return;}
            if(studio && target){StudioInspector();return;}
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var header=GUILayoutUtility.GetRect(1,44,GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(header,Ink);
            EditorGUI.DrawRect(new Rect(header.x,header.y,4,header.height),Accent);
            DrawText(new Rect(header.x+14,header.y+8,180,28),"NaRoom    /    空间设计",Caption);
            GUILayout.BeginVertical(EditorStyles.inspectorDefaultMargins);
            if(!studio)
            {
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("‹ 返回设计工作台",GUILayout.Height(32))) SwitchPanel(true);
                if(GUILayout.Button("退出设计",GUILayout.Height(32),GUILayout.Width(76))) ExitDesign();
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8);
            if(!target)
            {
                GUILayout.Label("开始设计",EditorStyles.boldLabel);
                if(GUILayout.Button("新建空白户型",GUILayout.Height(36))) StartPlan(false);
                if(GUILayout.Button("从一室一厅开始",GUILayout.Height(32))) StartPlan(true);
                GUILayout.Label("在当前场景创建图纸。用 Ctrl+S 保存。",EditorStyles.wordWrappedLabel);
            }
            else DrawPanel();
            if(!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error,MessageType.Warning);
            else if(!string.IsNullOrEmpty(hint)) EditorGUILayout.HelpBox(hint,MessageType.None);
            GUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }

        void DrawPanel()
        {
            if(!studio && GUILayout.Button("保存设计")) SaveStudio();
            if(LevelPanel()) return;
            var p=target.plan;
            var view=SceneView.lastActiveSceneView;
            bool top=view && Top(view);
            GUILayout.Label($"{p.rooms.Count} 间房     {p.rooms.Sum(p.FloorArea)/1e6:0.##} m²",EditorStyles.boldLabel);
            GUILayout.Space(5);
            GUILayout.Label(Advice(top),EditorStyles.wordWrappedLabel);
            GUILayout.Space(8);
            if(mode==Mode.Furniture) {FurniturePanel();return;}
            if(mode==Mode.Finish) {FinishPanel();return;}
            if(mode==Mode.Batch) {BatchPanel();return;}
            if(mode==Mode.Cut && cutSelection==0)
                nextAperture=(Aperture)GUILayout.Toolbar((int)nextAperture,new[]{"矩形洞","圆形洞","拱形洞"},GUILayout.Height(27));
            if(mode==Mode.Box) BoxPanel();
            if(mode==Mode.Parts) PartsPanel(p);
            else if(!roam && GUILayout.Button("建筑构件",GUILayout.Height(28))) ChangeMode(Mode.Parts);
            if(selected!=0 && p.walls.Exists(s=>s.id==selected))
            {
                var w=p.GetWall(selected);
                GUILayout.Label($"{WallName(w)}    {w.Length*.001f:0.###} m",EditorStyles.boldLabel);
                if(w.Shared || w.Exterior)
                foreach(var key in new[]{w.minus,w.plus})
                {
                    if(!p.TryClearSpan(w.id,key,out int span)) continue;
                    string side=w.Shared?(w.vertical?(key==w.minus?"左室":"右室"):(key==w.minus?"下室":"上室")):"房间";
                    int goal=EditorGUILayout.DelayedIntField(side+(w.vertical?"净宽 (mm)":"净深 (mm)"),span);
                    if(goal!=span) {SafeEdit(()=>p.ResizeRoom(w.id,key,goal),"调整房间净尺寸");return;}
                }
                if(w.Exterior && GUILayout.Button("加一间房并连通",GUILayout.Height(32))) AddRoom(w);
                if(selected!=0 && !p.openings.Any(d=>d.wall==w.id) && GUILayout.Button("在墙中间开门",GUILayout.Height(30))) CenterDoor(w);
                if(selected!=0 && GUILayout.Button("拆掉这段墙")) DeleteSelection();
                GUILayout.Space(8);
            }
            if(cutSelection!=0 && p.cuts.Exists(c=>c.id==cutSelection)) CutPanel(p.cuts.Find(c=>c.id==cutSelection));
            if(mode==Mode.Door) width=Mathf.Clamp(EditorGUILayout.IntField("门洞宽度 (mm)",width),100,100000);
            if(solidId!=0 && p.solids.Exists(b=>b.source==solidId))
            {
                var b=p.Solid(solidId);
                GUILayout.Label(BoxSize(b),EditorStyles.boldLabel);
                if(FormPanel(b)) return;
                EditorGUI.BeginChangeCheck();
                int bw=EditorGUILayout.DelayedIntField("宽度 (mm)",b.x1-b.x0);
                int bd=EditorGUILayout.DelayedIntField("进深 (mm)",b.z1-b.z0);
                int bh=EditorGUILayout.DelayedIntField("高度 (mm)",b.y1-b.y0);
                if(EditorGUI.EndChangeCheck()) SafeEdit(()=>p.SizeBox(solidId,bw,bh,bd),"调整白盒尺寸");
                if(!dragging && !lifting && RoomCandidate() && GUILayout.Button("转为房间 · 层高 2.8 m",GUILayout.Height(28)))
                {MakeBoxRoom();return;}
                distance=EditorGUILayout.FloatField("增减高度 (m)",distance);
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("调整高度")) SafeEdit(()=>p.Face(solidId,1,true,Mathf.RoundToInt(distance*1000),false),"调整高度");
                if(GUILayout.Button("删除白盒")) DeleteSelection();
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("撤销")) Undo.PerformUndo();
            if(GUILayout.Button("重做")) Undo.PerformRedo();
            if(GUILayout.Button(mode==Mode.Select?"返回设计":"Unity 选择")) ChangeMode(mode==Mode.Select?Mode.Smart:Mode.Select);
            GUILayout.EndHorizontal();
            GUILayout.Space(9);
            if(top && !roam && mode!=Mode.Parts)
            {
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("放白盒",GUILayout.Height(26))) ChangeMode(Mode.Box);
                if(GUILayout.Button("白盒切洞",GUILayout.Height(26))) ChangeMode(Mode.Cut);
                GUILayout.EndHorizontal();
            }
            details=EditorGUILayout.Foldout(details,"精确调整、天花板与碰撞试走",true);
            if(!details) return;
            if(selected!=0 && p.walls.Exists(s=>s.id==selected))
            {
                var w=p.GetWall(selected);
                distance=EditorGUILayout.FloatField(w.vertical?"左右移动 (m)":"前后移动 (m)",distance);
                if(GUILayout.Button("按距离推墙")) SafeEdit(()=>p.Push(w.id,Mathf.RoundToInt(distance*1000)),"推墙");
            }
            grid=EditorGUILayout.IntPopup("网格吸附",grid,GridNames,Grids);
            bool hide=EditorGUILayout.ToggleLeft("剖开天花板",cutaway);
            if(hide!=cutaway) {cutaway=hide;SetCeilings(target,hide);}
            if(GUILayout.Button("重新生成模型 · 更新当前层")) SafeEdit(()=>target.plan,"重新生成");
            using(new EditorGUI.DisabledScope(p.rooms.Count==0))
                if(GUILayout.Button("播放模式 · 碰撞试走")) Walk();
        }

        static string BoxSize(Block b) => $"{(b.x1-b.x0)*.001f:0.##} × {(b.z1-b.z0)*.001f:0.##} × {(b.y1-b.y0)*.001f:0.##} m";


        internal void ToggleRoam(SceneView view)
        {
            if(!view) return;
            if(roam) { Frame(false); return; }
            if(target.plan.rooms.Count==0) { error="先围出一间房，再进入漫游。"; Repaint(); return; }
            ChangeMode(Mode.Smart);
            var r=SpawnPoint(target);
            eye=SiteWorld(Pos((r.x0+r.x1)/2,(r.z0+r.z1)/2))+Vector3.up*1.62f;
            yaw=90+target.siteYaw; pitch=0;
            eyeView=view; roam=true; looking=false;
            cutaway=false; SetCeilings(target,false);
            view.in2DMode=false; view.orthographic=false;
            lastTime=EditorApplication.timeSinceStartup;
            view.Focus(); PlaceEye();
        }

        void PlaceEye()
        {
            Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
            eyeView.LookAtDirect(eye,rotation,.5f);
            eyeView.LookAtDirect(eye+rotation*Vector3.forward*eyeView.cameraDistance,rotation,.5f);
            eyeView.Repaint();
        }

        void Tick()
        {
            FlyTick();
            if(!roam || !eyeView) return;
            double now=EditorApplication.timeSinceStartup;
            float dt=Mathf.Min(.05f,(float)(now-lastTime));
            lastTime=now;
            if(focusedWindow!=eyeView) {moveKeys=0; looking=false; return;}
            if(moveKeys==0) return;
            var dir=new Vector3(((moveKeys&8)>0?1:0)-((moveKeys&2)>0?1:0),0,
                ((moveKeys&1)>0?1:0)-((moveKeys&4)>0?1:0));
            eye+=Quaternion.Euler(0,yaw,0)*dir.normalized*(dt*2.5f);
            PlaceEye();
        }

        void RoamKeys(SceneView view,Event e)
        {
            if(view!=eyeView) return;
            if(e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape) { Frame(false);e.Use();return; }
            if(e.type==EventType.KeyDown || e.type==EventType.KeyUp)
            {
                int key=e.keyCode==KeyCode.W?1:e.keyCode==KeyCode.A?2:e.keyCode==KeyCode.S?4:e.keyCode==KeyCode.D?8:0;
                if(key!=0) {if(e.type==EventType.KeyDown) moveKeys|=key; else moveKeys &= ~key; e.Use();}
            }
            if(e.type==EventType.MouseDown && e.button==1) {looking=true;e.Use();}
            if(e.type==EventType.MouseUp && looking) {looking=false;e.Use();}
            if(looking && e.type==EventType.MouseDrag)
            {
                yaw+=e.delta.x*.25f; pitch=Mathf.Clamp(pitch+e.delta.y*.25f,-80,80);
                PlaceEye(); e.Use();
            }
        }
    }
}
