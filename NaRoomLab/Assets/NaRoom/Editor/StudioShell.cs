using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        [SerializeField] internal bool studio;
        bool minimizedRooms,advanced;
        int roomOffset,focusedRoom;
        static readonly string[] Rail={"选择","房间","画墙","选墙段","门","窗","楼梯","屋顶","更多"};
        static readonly int[] Slots={-1,-1,-1,-1,0,1,3,4,-1};
        internal static Rect AddStoreyButton=>new Rect(164,57,54,32);
        static readonly Color[] Finishes={new Color32(235,209,177,255),new Color32(183,140,108,255),
            new Color32(248,227,190,255),new Color32(231,225,214,255),new Color32(246,246,239,255),
            new Color32(193,188,180,255),new Color32(179,203,179,255),new Color32(124,176,165,255),new Color32(145,158,169,255)};

        [MenuItem("工具/NaRoom/打开编辑器")]
        public static void OpenStudio()
        {
            Open();
            var w=GetWindow<NaRoomWindow>();
            w.studio=true;w.projectPicker=w.advanced=false;
            if(w.target)
            {
                w.isolate=true;w.sectionView=false;w.cutaway=true;
                w.ShowLevels();w.Frame(true);
            }
            w.Repaint(); SceneView.RepaintAll();
        }
        public static void LaunchStudio()
        {
            EditorApplication.delayCall+=Designs;
        }
        void ExitDesign()
        {
            EndPlacement();Cancel();UnlockPlan();
            EditorApplication.delayCall+=()=>{if(this)Close();};
        }
        void SwitchPanel(bool workbench)
        {
            if(dragging || lifting || chain || mode==Mode.Divide)ChangeMode(Mode.Smart);
            if(stagingPart || swapCard)CancelSwap();
            studio=workbench;advanced=false;scroll=Vector2.zero;
            Repaint();SceneView.RepaintAll();
        }
        void StudioMode(Mode m)
        {
            projectPicker=false;
            ChangeMode(m);

        }
        void StudioPart(int i){StudioMode(Mode.Parts);ChoosePart(i);}
        void MoreTools(SceneView v)
        {
            var menu=new GenericMenu();
            void Add(string title,Action run)=>menu.AddItem(new GUIContent(title),false,()=>{run();v.Repaint();Repaint();});
            Add("打开设计或样板",()=>{projectPicker=true;Repaint();});
            Add("多选与组合",()=>ChooseTool(v,BatchTool));
            Add(Top(v)?"平面图层":"空间视图",()=>ViewMenu(v,Top(v)));
            Add("门洞",()=>StudioMode(Mode.Door));
            Add("更新本场景门窗交互",UpdateSceneOpenings);
            foreach(int slot in new[]{2,5,6}) Add(PartNames[slot],()=>StudioPart(slot));
            Add("白盒推拉",()=>{StudioMode(Mode.Box);SelectBoxTool(0);});
            Add("积木笔",()=>{StudioMode(Mode.Box);SelectBoxTool(2);});
            Add("切洞",()=>{StudioMode(Mode.Cut);TurnView(v,false);});
            Add("楼板挑空",()=>{StudioMode(Mode.Void);TurnView(v,true);});
            Add("漫游",()=>ToggleRoam(v));
            Add("交还 Unity 选择",()=>StudioMode(Mode.Select));
            Add("高级 / 经典面板",()=>SwitchPanel(false));
            Add("退出设计",ExitDesign);
            menu.ShowAsContext();
        }
        void FloorsMenu(SceneView view)
        {
            var menu=new GenericMenu();
            foreach(var doc in Levels())
                menu.AddItem(new GUIContent($"{doc.level+1} 楼    +{doc.Offset.y:0.##} m"),target==doc,()=>GoToFloor(doc,view));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("只看本层室内"),isolate && !Top(view),()=>EditingView(view,false));
            menu.AddItem(new GUIContent("查看整栋外观"),!isolate && !Top(view),ExteriorView);
            if(!target.above)menu.AddItem(new GUIContent("新建 "+(target.level+2)+" 楼"),false,()=>AddStorey(view));
            menu.AddItem(new GUIContent("隐藏屋顶"),hideRoof,ToggleRoofVisibility);
            menu.ShowAsContext();
        }
        void AddStorey(SceneView view)
        {
            try
            {
                bool adding=!target.above;
                var next=adding?SceneBuilder.AddLevel(target):target.above;
                GoToFloor(next,view);
                if(adding)hint="已加层，保留室内门和窗。外门留在楼下，楼梯口已按连接情况预留。";
            }
            catch(LayoutError ex){error=ex.Message;}
        }
        // Only shipped examples are templates. A user's own copy may have the
        // same filename in a different folder. Keep protecting a moved sample.
        internal static bool ExamplePath(string path)
        {
            if(string.IsNullOrEmpty(path))return false;
            path=path.Replace('\\','/');
            const string samples="Assets/NaRoom/Samples/";
            if(path.StartsWith(samples,StringComparison.OrdinalIgnoreCase) && Examples.Contains("Assets/"+path.Substring(samples.Length)))return true;
            return Examples.Contains(path) || Examples.Contains(AssetDatabase.AssetPathToGUID(path));
        }
        static readonly System.Collections.Generic.HashSet<string> Examples =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Assets/NaRoomCutStudio.unity", "1091417cf8f8a7b4b8f9709916694d6f",
            "Assets/NaRoomDuplex.unity", "23a444dc0a762e648be12c88973ef440",
            "Assets/NaRoomEaves.unity", "ebd50299ff15ba143b9b0331d0fd90bd",
            "Assets/NaRoomEavesLOD.unity", "46c4017d129e13a41ab90d236bb033d0",
            "Assets/NaRoomFurniture.unity", "48234724b57ba1a41923b993924676a8",
            "Assets/NaRoomGallery.unity", "08fc8bc9ac3f523448b2fcba3883998d",
            "Assets/NaRoomHouse.unity", "cc94020f75eba7a4ca493357808439dd",
            "Assets/NaRoomKyoto.unity", "cca93b3acb837c64b9cc7c14776b6846",
            "Assets/NaRoomKyotoLOD.unity", "75b11fdc9d4fd054fb4836780e9f5bda",
            "Assets/NaRoomModules.unity", "d850dde380d345b4c87f3832e0be876f",
            "Assets/NaRoomModulesGallery.unity", "91b90d2448f763f439e5b2ba33120783",
            "Assets/NaRoomSample.unity", "9df40a4277a3b794fb5b172844ca2d0f",
            "Assets/NaRoomSeats.unity", "6c571ff06f3a9a44d96e9f858ae2be15",
            "Assets/NaRoomStudio.unity", "e799993a7f0e8814d837de7f76e68272",
            "Assets/NaRoomStyles.unity", "2c458c1b37e9b114b8c651924820f9f4",
            "Assets/NaRoomTimberDuplex.unity", "8e94ebfd3f54e44469b62f168c50df0b",
            "Assets/NaRoomAmericanHouse.unity", "98549a276a6b32444ab39b9eba9243c9",
            "Assets/NaRoomModernFlat.unity", "4ca1fa5457939c647a3a7f9eff338397",
            "Assets/NaRoomJiangnanResidence.unity", "7707c6cdeba52414d8af79021ad21824",
            "Assets/NaRoomCurveHouse.unity", "8e9ccd4fb929667419585c2666589d30",
            "Assets/NaRoomCurveGlass.unity", "57b041548eafc7449a5d47e0334bd240",
            "Assets/NaRoomKyotoStep.unity", "9db98dd7808e5384e8365f605c7e9c60",
            "Assets/NaRoomCourtyardDebug.unity", "f75b56e91f2c11b40b58de497f1d0656",
            "Assets/NaRoomDebugVilla.unity", "2f0f36643ba46bc4aa2d66d1360a79e7",
            "Assets/NaRoomWings.unity", "fe14bdac4910ca348a97a07f3afed63d",
        };

        void SaveStudio()=>SaveDesign(PickDesignPath);
        static string PickDesignPath()=>EditorUtility.SaveFilePanelInProject(
            "保存设计副本","我的房间","unity","另存为新场景，保留原样板。");

        internal bool SaveDesign(Func<string> pick)
        {
            if(!target || EditorApplication.isPlayingOrWillChangePlaymode)return false;
            error=hint=null;
            if(target!=SceneBuilder.Active() || dragging || lifting || stagingPart || swapCard || wallOffer!=null)
            {
                error="请先结束拖动或确认换款，再保存当前场景。";
                return false;
            }
            var scene=target.gameObject.scene;
            string path=scene.path;
            if(string.IsNullOrEmpty(path) || ExamplePath(path))path=pick();
            if(string.IsNullOrEmpty(path))return false;
            if(ExamplePath(path))
                error="这是内置样板。请换一个文件名保存副本。";
            else if(EditorSceneManager.SaveScene(scene,path))
            {
                hint="已保存 "+scene.name;
                return true;
            }
            else error="保存失败，请检查场景路径和写入权限。";
            return false;
        }

        bool SaveShortcut(Event e)
        {
            if(!target || e.type!=EventType.KeyDown || !(e.control || e.command) ||
               e.keyCode!=KeyCode.S || e.alt || e.shift || EditorGUIUtility.editingTextField)return false;
            e.Use();SaveStudio();Repaint();SceneView.RepaintAll();
            return true;
        }
        void CenterRoom(SceneView v,Room r)
        {
            focusedRoom=r.id;
            var center=SiteWorld(Pos((r.x0+r.x1)/2,(r.z0+r.z1)/2));
            float size=.0008f*Mathf.Max(r.x1-r.x0,r.z1-r.z0);
            v.LookAtDirect(center+(Top(v)?Vector3.zero:Vector3.up),v.rotation,Mathf.Max(1,size));
            v.Repaint();
        }
        void CompactRooms(SceneView view)
        {
            var menu=new GenericMenu();int index=0;
            foreach(var room in target.plan.rooms.OrderBy(r=>r.x0).ThenByDescending(r=>r.z1))
                menu.AddItem(new GUIContent($"房间 {++index}    {target.plan.FloorArea(room)/1e6:0.##} m²"),focusedRoom==room.id,()=>CenterRoom(view,room));
            menu.AddItem(new GUIContent("添加房间"),false,()=>StudioMode(Mode.Room));
            menu.ShowAsContext();
        }
        // Draw and hit-test the same rectangles. A drag acquired on the plan
        // keeps its mouse-up even if released over a toolbar.
        bool StudioBar(SceneView view,Event e,int id)
        {
            float w=view.position.width,h=view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint;
            if(w<470 || h<280) return DrawBar(view,e,id);
            bool paint=e.type==EventType.Repaint,top=Top(view),wide=w>=800,over=false;
            bool down=e.type==EventType.MouseDown && !e.alt && e.button==0 && GUIUtility.hotControl==0 && !dragging;
            Action invoke=null;
            var mouse=e.mousePosition;
            bool Hit(Rect r,Action action=null)
            {
                if(!r.Contains(mouse))return false;
                over=true;if(down && action!=null) invoke=action;return true;
            }
            void Box(Rect r){Hit(r);if(paint) U.Paper(r);}
            void Tab(Rect r,string label,bool on,Action act,bool primary=false)
            {
                bool hovered=Hit(r,act);
                if(!paint)return;
                U.Fill(r,primary?U.Teal:on?U.Light:hovered?U.Canvas:Color.white);
                U.Label(r,label,primary?Color.white:on?U.Teal:U.Text,wide?14:12);
            }
            if(paint) Handles.BeginGUI();
            try
            {
                // Leave Unity's tool strip and orientation gizmo clear.
                float x0=40, right=w-8;
                float roomPad=(h<492||minimizedRooms)?0:64;
                float edge=w-116;
                float exitWidth=wide?76:44;
                bool shortRow=w<585;
                float brand=wide?101:0,unit=Mathf.Min(111,(edge-x0-brand-(wide?221:shortRow?78:148)-exitWidth)/3);
                Box(new Rect(x0,5,edge-x0,42));
                if(wide)Tab(new Rect(x0,5,brand,42),"设计 ▾",projectPicker,()=>projectPicker=!projectPicker);
                float start=x0+brand;
                int page=mode==Mode.Finish?1:mode==Mode.Furniture?2:0;
                void Page(int i,string s,Action tap)
                {
                    var r=new Rect(start+i*unit,6,unit,40);
                    Tab(r,s,page==i,tap);
                    if(paint && page==i) U.Fill(new Rect(r.x+7,44,r.width-14,3),U.Teal);
                }
                Page(0,"搭房子",()=>StudioMode(Mode.Smart));Page(1,"换材质",()=>StudioMode(Mode.Finish));
                Page(2,"摆家具",()=>StudioMode(Mode.Furniture));
                Tab(new Rect(edge-exitWidth,8,exitWidth-1,36),wide?"退出设计":"退出",false,ExitDesign);
                edge-=exitWidth;
                float t=wide?54:37;
                if(!shortRow)
                {
                    Tab(new Rect(edge-4*t,8,t,36),"撤销",false,Undo.PerformUndo);
                    Tab(new Rect(edge-3*t,8,t,36),"重做",false,Undo.PerformRedo);
                }
                Tab(new Rect(edge-2*t,8,t,36),wide && IsTemplate?"存副本":"保存",false,SaveStudio);
                Tab(new Rect(edge-t,8,t-2,36),"试走",false,Walk,true);
                float cell=Mathf.Min(62,(h-roomPad-68)/Rail.Length);
                float left=x0+65;
                Box(new Rect(x0,56,53,cell*Rail.Length));
                for(int j=0;j<Rail.Length;j++)
                {
                    int k=j;
                    bool on=k==0?mode==Mode.Smart:k==1?mode==Mode.Room:k==2?mode==Mode.Split:
                        k==3?mode==Mode.Divide:k<8 && mode==Mode.Parts && (partTool==Slots[k] || partID!=0 && (int)draft.kind==Slots[k]);
                    var r=new Rect(x0+2,58+j*cell,49,cell-4);
                    bool hover=Hit(r,()=>{
                        if(k==8)MoreTools(view);
                        else if(k==3)StudioMode(Mode.Divide);
                        else if(k>=4) StudioPart(Slots[k]);
                        else StudioMode(k==0?Mode.Smart:k==1?Mode.Room:Mode.Split);
                    });
                    if(!paint)continue;
                    var fg=on?U.Teal:U.Text;
                    U.Fill(r,on?U.Light:hover?U.Canvas:Color.white);
                    if(cell>=49) U.Icon(new Rect(r.x,r.y+4,r.width,21),k==3?11:k>3?k-1:k,fg);
                    U.Label(new Rect(r.x,r.yMax-Mathf.Min(21,r.height),r.width,Mathf.Min(r.height,21)),Rail[k],fg,12);
                }
                Box(new Rect(left,57,113,32));
                Tab(new Rect(left,57,59,32),$"{target.level+1} 楼 ▾",false,()=>FloorsMenu(view));
                if(target.above || target.below)
                    Tab(AddStoreyButton,target.above?"↑ 上楼":"↓ 下楼",false,()=>GoToFloor(target.above?target.above:target.below,view));
                else Tab(AddStoreyButton,"+ 二楼",false,()=>AddStorey(view));
                if(w>=895 && target.below)
                {
                    if(target.above)Tab(new Rect(left+116,57,56,32),"↓ 下楼",false,()=>GoToFloor(target.below,view));
                    else Tab(new Rect(left+116,57,65,32),"+ 加一层",false,()=>AddStorey(view));
                }
                ViewTabs(view,w,top,(r,s,on,action)=>Tab(r,s,on,action),Box);
                if(w>684) Tab(new Rect(w-208,57,92,32),"吸附 "+GridNames[Mathf.Max(0,Array.IndexOf(Grids,grid))],false,()=>{
                    var menu=new GenericMenu();
                    for(int i=0;i<Grids.Length;i++){int k=i;menu.AddItem(new GUIContent(GridNames[i]),Grids[i]==grid,()=>{grid=Grids[k];view.Repaint();});}
                    menu.ShowAsContext();
                });
                float foot=h-roomPad-41;
                if(h>=492)Tab(new Rect(left,foot,65,30),minimizedRooms?"房间 ▴":"收起 ▾",false,()=>minimizedRooms=!minimizedRooms);
                else Tab(new Rect(left,foot,65,30),"房间 ▾",false,()=>CompactRooms(view));
                Tab(new Rect(right-63,foot,63,30),"看全图",false,()=>{focusedRoom=0;if(!top && !isolate)ExteriorView();else Frame(top);});
                if(roomPad>0)
                {
                    var list=target.plan.rooms.OrderBy(r=>r.x0).ThenByDescending(r=>r.z1).ToList();
                    Box(new Rect(x0,h-65,right-x0,62));
                    int count=Mathf.Max(1,Mathf.FloorToInt((right-x0-148)/152));
                    roomOffset=Mathf.Clamp(roomOffset,0,Mathf.Max(0,list.Count-count));
                    Tab(new Rect(x0,h-60,30,51),"‹",false,()=>roomOffset--);
                    Tab(new Rect(right-114,h-60,30,51),"›",false,()=>roomOffset++);
                    Tab(new Rect(right-83,h-60,81,51),"+ 房间",mode==Mode.Room,()=>StudioMode(Mode.Room));
                    float rw=Mathf.Min(321,(right-x0-144)/Mathf.Max(1,Mathf.Min(count,list.Count)));
                    for(int j=0;j<count && roomOffset+j<list.Count;j++)
                    {
                        var room=list[roomOffset+j];var tile=new Rect(x0+30+j*rw,h-60,rw-6,51);
                        bool hover=Hit(tile,()=>CenterRoom(view,room));
                        if(!paint)continue;
                        U.Fill(tile,focusedRoom==room.id||hover?U.Light:U.Canvas);
                        var pic=RoomImage(room);
                        float img=Mathf.Min(148,tile.width-85);
                        if(pic)GUI.DrawTexture(new Rect(tile.x+3,tile.y+3,img,45),pic,ScaleMode.ScaleAndCrop);
                        else U.Icon(new Rect(tile.x,tile.y+13,img,22),1,U.Teal);
                        var next=preview?.rooms.Find(r=>r.id==room.id)??default;
                        long before=target.plan.FloorArea(room),after=next.id==0?before:preview.FloorArea(next);
                        double area=after*.000001;
                        bool changing=before!=after;
                        U.Label(new Rect(tile.x+img+10,tile.y,tile.width-img-10,51),$"房间 {roomOffset+j+1}\n{area:0.##} m²",changing?U.Teal:U.Text,13,true);
                        if(changing)U.Fill(new Rect(tile.x,tile.yMax-3,tile.width,3),U.Teal);
                    }
                }
                if(paint)
                {
                    string msg=flyView==view?"右键环视   ·   WASD 移动   ·   QE 升降   ·   Shift 加速":error??(swapCard || stagingPart?"预览中   ·   在侧栏确认，Esc 取消":Advice(top));
                    if(!target.above && (!target.below?AddStoreyButton:new Rect(left+116,57,w>=895?65:0,32)).Contains(mouse) && !dragging && error==null)
                        msg="保留室内门和窗，外门和家具留在本层。已连接的楼梯自动开洞。";
                    if(!flyView && error==null && hint!=null && (mode==Mode.Finish || hint.StartsWith("已保存 ")) && !dragging)msg=hint;
                    if(error==null && dragging && origin!=null && preview!=null && gesture==Mode.Push && !pressed.Solid)
                    {
                        var change=from a in origin.rooms.OrderBy(r=>r.x0).ThenByDescending(r=>r.z1).Select((r,i)=>(r,i))
                            join b in preview.rooms on a.r.id equals b.id
                            let diff=preview.FloorArea(b)-origin.FloorArea(a.r) where diff!=0
                            select (w>850?$"房间 {a.i+1}  ":"")+(diff*.000001).ToString("+0.##;-0.##")+" m²";
                        msg=keepPartition && delta!=0?$"新隔间    进深 {Math.Abs(delta)*.001f:0.###} m    保留原墙    Esc 取消":
                            $"移动 {delta*.001f:+0.###;-0.###;0} m    "+string.Join("   ",change.Take(2))+
                            (wallItems!=null?$"    {wallItems.Length} 件家具让位":"")+"    Esc 取消";
                        var side=origin.GetWall(wall);
                        if(top && !keepPartition && side.Exterior && (side.breakStart || side.breakEnd) &&
                            delta!=0 && (delta<0?side.minus:side.plus)==0)
                            msg=$"外拉 {Math.Abs(delta)*.001f:0.###} m    松手选打通或留墙    Esc 取消";
                    }
                    float desired=Caption.CalcSize(new GUIContent(msg)).x+26;
                    float width=Mathf.Min(right-left-150,Mathf.Max(88,desired));
                    bool wrap=width<desired-25;
                    var tip=new Rect((right+left-width)*.5f,foot-(wrap?21:0),width,wrap?51:30);
                    if(width>105){U.Fill(tip,error==null?U.Navy:WarningFill);if(wrap)DrawText(tip,msg,TipText);else U.Label(tip,msg,Color.white,12);}
                }
            }
            finally {if(paint)Handles.EndGUI();}
            if(dragging||looking)return false;
            if(invoke!=null){e.Use();invoke();Repaint();view.Repaint();return true;}
            if(over && e.type==EventType.MouseMove){hover=default;wall=0;view.Repaint();return true;}
            if(over && e.type==EventType.MouseDown && !e.alt){e.Use();return true;}
            return false;
        }
    }
}
