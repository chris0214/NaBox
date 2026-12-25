using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        FurnitureCard swapCard;
        bool fitOnly=true,stagingPart;
        Layout stagedOn;

        bool SwapInput(SceneView v,Event e,int id)
        {
            if(!stagingPart && !swapCard)return false;
            if(e.type==EventType.Layout) HandleUtility.AddDefaultControl(id);
            if(stagedOn!=target.plan){CancelSwap();return true;}
            if(e.type==EventType.KeyDown && !EditorGUIUtility.editingTextField)
            {
                if(e.keyCode==KeyCode.Return) ConfirmSwap();
                else if(e.keyCode==KeyCode.Escape) CancelSwap();
                else return true;
                e.Use();
            }
            else if(e.type==EventType.MouseDown && !e.alt && e.button==1){CancelSwap();e.Use();}
            return true;
        }

        internal void CancelSwap()
        {
            swapCard=null;cursor=null;decorMoving=false;stagedOn=null;
            if(stagingPart){ClearModulePreview();FocusPart(partID);}
            error=null;SceneView.RepaintAll();Repaint();
        }
        internal void ConfirmSwap()
        {
            if(stagedOn!=target.plan){CancelSwap();return;}
            if(stagingPart && partEdit!=null)
            {
                var next=partEdit;
                if(!SafeEdit(()=>next,"更换"+PartNames[(int)draft.kind]))return;
            }
            else if(swapCard && cursor!=null && !SafeEdit(()=>target.plan.Furnish(cursor,true),"原位换款",true))return;
            CancelSwap();
        }
        Furnishing[] Replacement(Furnishing f,FurnitureCard card)
        {
            f.model=card.key;
            var set=FurniturePlacement.Follow(target.plan,f);
            FurniturePlacement.Check(set,blocks);
            FurniturePlacement.CheckFloor(target.plan,set);
            return set;
        }
        internal void PreviewCard(Furnishing f,FurnitureCard card)
        {
            try
            {
                cursor=Replacement(f,card);swapCard=card;decorMoving=true;stagedOn=target.plan;
                error=null;SceneView.RepaintAll();Repaint();
            }
            catch(LayoutError ex){CancelSwap();ExplainConflict(ex);}
        }
        internal void PreviewFrame(Fixture f)
        {
            try
            {
                var next=FrameChange(f);
                partEdit=next;stagingPart=true;stagedOn=target.plan;
                proposedID=f.id;draft=f;error=null;SceneView.RepaintAll();Repaint();
            }
            catch(LayoutError ex){CancelSwap();ExplainConflict(ex);}
        }
        void StudioInspector()
        {
            var e=Event.current;
            if((stagingPart || swapCard) && e.type==EventType.KeyDown && !EditorGUIUtility.editingTextField)
            {
                if(e.keyCode==KeyCode.Escape){CancelSwap();e.Use();}
                else if(e.keyCode==KeyCode.Return){ConfirmSwap();e.Use();}
            }
            var view=SceneView.lastActiveSceneView;
            U.Fill(new Rect(0,0,position.width,position.height),U.Navy);
            var title=mode==Mode.Furniture?(decorId!=0?"调整家具":"摆家具"):mode==Mode.Parts?
                (partID!=0?"调整"+PartNames[(int)draft.kind]:"建筑构件"):mode==Mode.Finish?"换材质":mode==Mode.Smart?"搭房子":Names[(int)mode];
            U.Label(new Rect(14,5,position.width-148,37),title,Color.white,18,true);
            if(U.Button(new Rect(position.width-78,8,70,28),"退出设计")){ExitDesign();return;}
            if(U.Button(new Rect(position.width-142,8,60,28),"设计 ▾")){projectPicker=true;return;}
            bool staged=stagingPart||swapCard;
            float end=staged?56:0;
            GUILayout.Space(45);
            scroll=EditorGUILayout.BeginScrollView(scroll,GUILayout.Height(Mathf.Max(140,position.height-46-end)));
            GUILayout.BeginHorizontal();GUILayout.Space(10);GUILayout.BeginVertical();
            bool browsing=!advanced && mode==Mode.Furniture && decorId==0;
            if(!browsing && !string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error,MessageType.Warning);
            if(!advanced)
            {
                string guidance=staged?"预览中，确认后才会改动场景。":Advice(view && Top(view));
                // Keep the library grid under the same pointer even when a
                // placement warning appears or the active brush is released.
                if(browsing)U.Label(U.Row(44),error??guidance,error==null?U.Soft:new Color(1,.74f,.58f),13,true,false);
                else U.Note(guidance);
                if(mode==Mode.Furniture) Library();
                else if(mode==Mode.Parts) Components();
                else if(mode==Mode.Finish) FinishesPanel();
                else if(mode==Mode.Smart || mode==Mode.Room || mode==Mode.Split)
                {
                    if(mode==Mode.Smart && selected==0 && solidId==0)BuildingTools();
                    House();
                }
                else if(mode==Mode.Divide)
                {
                    U.Title("只拉一段墙");
                    U.Note("沿着墙从起点拖到终点，松开鼠标。再抓住这段墙往外拉，两边自动补墙。");
                    U.Note("平面里往外拖后再决定要不要留墙。按住 Shift 拖可直接留墙。");
                    if(U.Action("返回选择",true))StudioMode(Mode.Smart);
                }
                else if(mode==Mode.Box)
                {
                    int i=U.Options(BoxNames,(int)boxTool);
                    if(i>=0) SelectBoxTool(i);
                    if(boxTool==BoxTool.Brush)
                    {
                        int size=U.Options(new[]{"0.25 m","0.5 m","1 m","2 m"},Array.IndexOf(BrushSizes,brushSize),2);
                        if(size>=0)SetPen(BrushSizes[size]);
                    }
                    if(RoomCandidate() && U.Action("白盒变房间",true))MakeBoxRoom();
                    if(U.Action("切洞")){StudioMode(Mode.Cut);TurnView(view,false);}
                }
                else if(mode==Mode.Cut && cutSelection==0)
                {
                    int i=U.Options(new[]{"矩形洞","圆形洞","拱形洞"},(int)nextAperture);
                    if(i>=0)nextAperture=(Aperture)i;
                    if(U.Action("返回白盒"))StudioMode(Mode.Box);
                }
                else NativePanel();
                if(!staged)
                {
                    U.Line();
                    if(target.plan.fixtures.Any(f=>f.kind==FixtureKind.Roof) && U.Action(hideRoof?"显示屋顶":"隐藏屋顶"))
                        ToggleRoofVisibility();
                    if(U.Action("详细参数与楼层设置")){advanced=true;scroll=Vector2.zero;}
                    if(mode!=Mode.Smart && U.Action("完成，回到选择"))StudioMode(Mode.Smart);
                    if(!string.IsNullOrEmpty(hint) && error==null)U.Note(hint);
                }
            }
            else
            {
                if(U.Action("‹  返回简洁面板",true)){advanced=false;scroll=Vector2.zero;}
                NativePanel();
            }
            GUILayout.Space(10);GUILayout.EndVertical();GUILayout.Space(10);GUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();
            if(staged)
            {
                var w=position.width;
                if(U.Button(new Rect(10,position.height-47,72,37),"取消"))CancelSwap();
                if(U.Button(new Rect(89,position.height-47,w-99,37),"确认换款",true))ConfirmSwap();
            }
        }
        void NativePanel()
        {
            var background=new GUIStyle(EditorStyles.helpBox);
            if(!EditorGUIUtility.isProSkin)background.normal.background=EditorGUIUtility.whiteTexture;
            GUILayout.BeginVertical(background);
            DrawPanel();
            GUILayout.EndVertical();
        }
        void House()
        {
            if(mode==Mode.Split)
            {
                U.Title("画墙");
                U.Note("拖出直墙或斜墙。沿拐角逐点画，围成一圈就有地板。右键结束。");
                if(U.Action("改拉一段已有的墙"))StudioMode(Mode.Divide);
                return;
            }
            if(mode==Mode.Room)
            {
                U.Title("画房间");
                int kind=U.Options(new[]{"方形","按尺寸","圆形"},circleRoom?2:fixedSize?1:0,3);
                if(kind>=0){fixedSize=kind==1;circleRoom=kind==2;SceneView.RepaintAll();}
                if(circleRoom)U.Note("按住圆心向外拖，松手建圆房。");
                else if(!fixedSize)U.Note("从一角拖到另一角。建好后点墙，拖「拉弧」或「圆角」。");
                if(fixedSize)
                {
                    roomWidth=LengthField("图纸宽度",roomWidth);
                    roomDepth=LengthField("图纸深度",roomDepth);
                    U.Note($"室内净尺寸  {(roomWidth-Layout.Thickness)*.001f:0.###} × {(roomDepth-Layout.Thickness)*.001f:0.###} m\n图纸量到墙中心，室内量到墙内侧。");
                    U.Note("点左下角放置，或从墙角朝需要的方向拖。");
                }
                if(U.Action("改画隔墙"))StudioMode(Mode.Split);
                return;
            }
            if(selected!=0 && target.plan.walls.Exists(k=>k.id==selected))
            {
                var w=target.plan.GetWall(selected);
                U.Title($"{WallName(w)}   {w.Length*.001f:0.##} m");
                if(w.free)
                {
                    if(w.bow!=0)
                    {
                        U.Note($"弯出 {Math.Abs(w.bow)*.001:0.###} m    半径 {w.Radius*.001:0.##} m");
                        if(U.Action("拉直这段墙")){SafeEdit(()=>target.plan.Bend(w.id,0),"拉直");return;}
                    }
                    U.Note("拖墙身移动，拖「拉弧」改变弧度。平面里拖白方块移动墙角。");
                    if(w.Exterior && (w.breakStart || w.breakEnd))U.Note("向外拉，松手选「打通」或「留墙」。");
                    if(U.Action("沿墙选一段    K")){StudioMode(Mode.Divide);return;}
                    if(target.plan.CanJoin(w) && U.Action("合并相邻墙段"))
                    {SafeEdit(()=>target.plan.JoinWall(w.id),"合并墙段");return;}
                    // After keeping a hole and removing its frame the curve
                    // has no rectangular cut-tool face to pick in the scene.
                    var p=target.plan;
                    foreach(var hole in p.cuts.Where(c=>c.wall && c.host==w.id &&
                            !p.fixtures.Exists(k=>k.Frame && k.anchor==c.id)).OrderBy(c=>c.left))
                    {
                        if(U.Action($"封回窗洞  ·  宽 {hole.Width*.001:0.##} m  ·  距起点 {hole.left*.001:0.##} m"))
                        {SafeEdit(()=>p.RemoveCut(hole.id),"封回洞口");return;}
                    }
                    foreach(var d in p.openings.Where(d=>d.wall==w.id &&
                            !p.fixtures.Exists(k=>k.Frame && k.anchor==d.id)).OrderBy(d=>d.Left))
                    {
                        if(U.Action($"封回门洞  ·  宽 {d.width*.001:0.##} m  ·  距起点 {d.Left*.001:0.##} m"))
                        {SafeEdit(()=>p.CloseDoor(d.id),"封回门洞");return;}
                    }
                    if(U.Action(w.Shared?"打通两间":"拆掉这段墙"))DeleteSelection();
                    return;
                }
                foreach(int room in new[]{w.minus,w.plus})
                {
                    if(!target.plan.TryClearSpan(w.id,room,out int span))continue;
                    string side=w.Shared?(w.vertical?(room==w.minus?"左室":"右室"):(room==w.minus?"下室":"上室")):"房间";
                    int goal=LengthField(side+(w.vertical?"净宽":"净深"),span,Layout.MinRoom-Layout.Thickness);
                    U.Note($"同方向图纸尺寸  {(span+Layout.Thickness)*.001f:0.###} m（含两侧半墙）");
                    if(goal==span)continue;
                    SetClearSpan(w,room,goal);
                    return;
                }
                bool chooseOnRelease=w.Exterior && (w.breakStart || w.breakEnd) && SceneView.lastActiveSceneView && Top(SceneView.lastActiveSceneView);
                if(chooseOnRelease)
                {
                    U.Note("向外拖，松手选「打通」或「留墙」。");
                }
                else if(w.Exterior)
                {
                    int pull=U.Options(new[]{"扩大原房间","留墙建隔间"},partitionWall==w.id?1:0,2);
                    if(pull>=0){partitionWall=pull==1?w.id:0;SceneView.RepaintAll();}
                    U.Note(partitionWall==w.id?"向外拖这段墙，原处保留隔墙。之后可点隔墙开门。":"拖动改大小。只改一部分请先选墙段。");
                }
                if(!chooseOnRelease && U.Action("沿墙选一段    K")){StudioMode(Mode.Divide);return;}
                if(target.plan.CanJoin(w) && U.Action("合并相邻直墙"))
                {
                    if(SafeEdit(()=>target.plan.JoinWall(w.id),"合并墙段"))selected=0;
                    return;
                }
                if(w.Exterior && !chooseOnRelease)
                {
                    extensionDepth=LengthField("新房进深",extensionDepth);
                    if(U.Action("向外加一间并开门")){AddRoom(w,extensionDepth);return;}
                }
                if(!chooseOnRelease && !target.plan.openings.Any(d=>d.wall==w.id) && U.Action("居中开门洞")){CenterDoor(w);return;}
                if(!HasRigidCuts(w.id))U.Note("拖「拉弧」做弧墙。平面里拖白方块移墙角，拖「圆角」让拐角变圆。");
                else U.Note("异形洞或凹槽需要保留直墙。按 K 选出空白墙段再弯。");
                if(U.Action("拆掉这段墙")){DeleteSelection();return;}
                return;
            }
            U.Title("户型");
            int n=U.Options(new[]{"画房间","画隔墙","开门洞"},mode==Mode.Room?0:mode==Mode.Split?1:-1);
            if(n>=0) StudioMode(n==0?Mode.Room:n==1?Mode.Split:Mode.Door);
            U.Title("添加构件");
            int slot=U.Options(PartNames,-1);
            if(slot>=0)StudioPart(slot);
            U.Line();
            if(U.Action("切洞")){StudioMode(Mode.Cut);TurnView(SceneView.lastActiveSceneView,false);}
            if(U.Action("多选与保存组合"))StartBatch(solidId);
            U.Note("先选中墙再拖动。Tab 切换平面和室内，Esc 取消当前操作。");
        }
        void SetClearSpan(Wall w,int room,int goal)
        {
            if(!target.plan.TryClearSpan(w.id,room,out int span))return;
            int move=(room==w.minus?1:-1)*(goal-span);
            SafeEdit(()=>FurniturePlacement.MoveWall(target.plan,w.id,move,out _),"调整净尺寸");
        }
        bool OpeningOptions()
        {
            if(!draft.Frame)return false;
            if(draft.kind==FixtureKind.Door && draft.style==0)
            {
                U.Note("门套没有门扇。选择单门或双门就能开关。");
                return false;
            }
            var f=draft;
            bool curved=partID!=0 && target.plan.PortalAt(f.anchor).path.bow!=0;
            if(U.Action(f.Operable?"可交互 · 点击关闭":"启用开合交互",f.Operable))
            {
                f.interactive=!f.interactive;f.fixedPanel=!f.interactive;
                if(f.interactive && f.craft==Craft.Kyoto)f.sliding=true;
                RevisePart(f);return true;
            }
            if(!f.Operable)return false;
            int way=curved?-1:U.Options(new[]{"平开","推拉"},f.sliding?1:0,2);
            if(way>=0)f.sliding=way==1;
            if(curved)U.Note(f.kind==FixtureKind.Door?"沿弧墙推拉，请留出侧面的滑动空间。":"沿弧墙推拉，左窗扇滑到右扇后方。");
            else if(f.sliding)U.Note("门窗沿墙面向外滑，请在旁边留出一扇的宽度。");
            else
            {
                int angle=EditorGUILayout.IntSlider("开合角度 (°)",f.Swing,15,110);
                if(angle!=f.Swing)f.swingDegrees=angle;
            }
            int ms=EditorGUILayout.IntSlider("开合用时 (毫秒)",f.DurationMs,150,2000);
            if(ms!=f.DurationMs)f.motionMs=ms;
#if UDONSHARP
            int sync=U.Options(new[]{"所有人同步","仅自己"},f.localOnly?1:0,2);
            if(sync>=0)f.localOnly=sync==1;
            U.Note("试走时对准门窗按 E。在 VRChat 里使用交互键。");
#else
            U.Note("试走时对准门窗按 E。安装 Worlds SDK 后重新生成可在 VRChat 使用。");
#endif
            if(f.Equals(draft))return false;
            RevisePart(f);return true;
        }

        void Components()
        {
            if(!stagingPart && partID==0)
            {
                int i=U.Options(PartNames,partTool);
                if(i>=0)StudioPart(i);
            }
            if(partID==0 && partTool<0)return;
            bool change=partID!=0 && draft.Frame;
            if(draft.kind==FixtureKind.Beam || draft.kind==FixtureKind.Column)
            {
                var f=draft;
                f.width=Math.Min(5000,LengthField("宽度",f.width,10));
                f.height=Math.Min(30000,LengthField("高度",f.height,20));
                f.elevation=Math.Min(50000,LengthField("离地高度",f.elevation,-20000));
                if(!f.Equals(draft)){RevisePart(f);return;}
            }
            if(partID==0 && draft.Frame)
            {
                bool panoramic=draft.kind==FixtureKind.Window && draft.style==3 && target.plan.walls.Exists(w=>w.bow!=0);
                if(panoramic)
                {
                    int preset=U.Options(new[]{"弧墙自动铺窗","按指定宽度"},wrapGlass?0:1,2);
                    if(preset>=0)wrapGlass=preset==0;
                    if(wrapGlass)U.Note("按空墙宽度留边，每组窗最长 6.6 m。");
                }
                span=LengthField(panoramic && wrapGlass?"直墙开洞宽":"新开洞宽",span,200);
                if(draft.kind==FixtureKind.Door && draft.craft==Craft.Kyoto && draft.style>0)
                    U.Note($"推开时{(draft.style==2?"两侧各":"一侧")}需要约 {span*.001f/draft.style:0.###} m 空墙。");
            }
            if(draft.kind==FixtureKind.Stairs && draft.elevation==0 &&
                U.Action(draft.independent?"独立楼梯 · 不开洞":"连接楼上 · 自动开洞",!draft.independent))
            {
                var f=draft;f.independent=!f.independent;RevisePart(f);return;
            }
            if(CanRotate)
            {
                bool stairs=draft.kind==FixtureKind.Stairs;
                var row=U.Row(32);
                U.Label(new Rect(row.x,row.y,98,30),stairs?"起步方向 (°)":"梁方向 (°)",U.Soft,13,true);
                float angle=StartAngle;
                float next=EditorGUI.DelayedFloatField(new Rect(row.x+104,row.y+4,row.width-104,23),angle);
                if(next!=angle){AimStair(next);return;}
                U.Note("拖圆箭头自由旋转，按住 Shift 每 15° 对齐。向右 0°，向上 90°。");
                if(stairs && !draft.independent && draft.elevation==0 && target.above)
                    U.Note("楼上开口会跟着转，出口前请留 0.45 m。");
                if(U.Action("绕起点旋转 90°    R")){RotatePart();return;}
            }
            if(partID==0 && draft.kind==FixtureKind.Roof)
                SetRoofScope(U.Options(RoofScopes,roomRoof?1:0,2));
            if(!stagingPart && OpeningOptions())return;
            if(partID!=0 && !stagingPart && PartCommands((title,on)=>U.Action(title,on)))return;
            if(draft.CanDress)
            {
                U.Title("风格");
                int craft=U.Options(CraftNames,(int)draft.craft);
                if(craft>=0)
                {
                    if(change){var f=draft;f.craft=(Craft)craft;if(craft==0)f.shut=false;PreviewFrame(f);}
                    else SelectCraft((Craft)craft);
                }
            }
            U.Title("款式");
            int style=change?FrameOptions():U.Options(Profiles(draft),draft.style,2);
            if(style>=0 && style!=draft.style)
            {
                if(change)PreviewFrame(WithStyle(draft,style));
                else StylePart(style);
            }
            if(partID==0 && draft.kind==FixtureKind.Roof && !roomRoof && target.plan.Floors.Count!=0 &&
               !target.plan.fixtures.Exists(k=>k.kind==FixtureKind.Roof && k.roofScope!=0) &&
               U.Action("给整层盖顶",true,36)){CoverHouse();return;}
            if(change)
            {
                var port=(stagingPart?partEdit:target.plan).PortalAt(draft.anchor);
                var note=port.bottom!=target.plan.PortalAt(draft.anchor).bottom?"确认后窗台降到地面":"保留洞口";
                U.Note($"{note}   {(port.right-port.left)*.001f:0.###} × {(port.top-port.bottom)*.001f:0.###} m\n切到三维可查看窗格和门扇细节。");
                if(!stagingPart && port.path.free && U.Action("选中所在墙，调整弧度"))
                {
                    StudioMode(Mode.Smart);
                    selected=port.path.id;
                    return;
                }
            }
            if(partID!=0 && !stagingPart)
            {
                if(U.Action(draft.Frame?"移除构件，保留洞口":"移除构件")){ErasePart();return;}
                if(draft.Frame && U.Action("移除并封回洞口"))
                {
                    int anchor=draft.anchor;
                    if(SafeEdit(()=>target.plan.openings.Any(d=>d.id==anchor)?
                        target.plan.CloseDoor(anchor):target.plan.RemoveCut(anchor),"封回洞口"))ChoosePart(-1);
                }
            }
        }
        void FinishesPanel()
        {
            int n=U.Options(Coats,finishPart,2);
            if(n>=0)ChooseFinish(n);
            if(PaintingCeiling)
            {
                var v=SceneView.lastActiveSceneView;
                if(U.Action(ceilingVisible?"返回室内俯视":"看天花板",true))
                {
                    if(ceilingVisible && v)EditingView(v,false);
                    else SeeCeiling();
                }
                dropMM=EditorGUILayout.IntSlider("下移 (mm)",dropMM,0,1000);
            }
            U.Title("我的材质");
            var mat=(Material)EditorGUILayout.ObjectField(customCoat,typeof(Material),false);
            if(mat!=customCoat)
            {
                if(mat && !AssetDatabase.GetAssetPath(mat).EndsWith(".mat",StringComparison.OrdinalIgnoreCase))
                    error="请从 Project 拖入独立 .mat 材质。";
                else {customCoat=mat;eraseCoat=false;error=hint=null;}
            }
            U.Note("按表面尺寸平铺，可拖入项目里的 .mat 文件。");
            repeatMM=EditorGUILayout.IntSlider("平铺 (mm)",repeatMM,50,5000);
            textureAngle=EditorGUILayout.IntSlider("旋转 (°)",textureAngle,-180,180);
            U.Title("内置材质");
            for(int i=0;i<CoatingKeys.Length;i+=2)
            {
                var r=U.Row(73);float unit=(r.width+4)/2;
                for(int j=i;j<Mathf.Min(i+2,CoatingKeys.Length);j++)
                {
                    var tile=new Rect(r.x+unit*(j-i),r.y,unit-4,69);
                    if(GUI.Button(tile,GUIContent.none,GUIStyle.none)){finishChoice=j;customCoat=null;eraseCoat=false;hint=error=null;}
                    bool active=!eraseCoat && !customCoat && finishChoice==j;
                    U.Fill(tile,active?U.Mint:U.Panel);
                    var pic=new Rect(tile.x+3,tile.y+3,tile.width-6,40);
                    U.Fill(pic,Finishes[j]);
                    if(Event.current.type==EventType.Repaint)
                    {
                        var m=AssetDatabase.LoadAssetAtPath<Material>("Assets/NaRoom/Palette/"+CoatingKeys[j]+".mat");
                        if(m && m.mainTexture)GUI.DrawTexture(pic,m.mainTexture,ScaleMode.ScaleAndCrop);
                    }
                    U.Label(new Rect(tile.x,tile.y+44,tile.width,23),CoatingLabels[j],active?U.Text:Color.white);
                }
            }
            if(U.Action(eraseCoat?"恢复工具已开启":"恢复原材质",eraseCoat))eraseCoat=!eraseCoat;
        }
        void Library()
        {
            var f=target.plan.decor.Find(k=>k.id==decorId);
            var original=f.id==0?null:FurnitureCard.Get(f.model);
            var c=swapCard?swapCard:original?original:brush;
            if(c && original)
            {
                U.Title(c.title);
                int seats=FurnitureStations.Profile(c.key).count;
                if(!c.Group)
                {
                    var size=c.mesh.bounds.size*(original?f.scale*.001f:decorScale*.01f);
                    U.Note($"{size.x:0.###} × {size.z:0.###} × {size.y:0.###} m   ·   {c.triangles:N0} 三角面");
                    if(seats>0)U.Note($"{seats} 个座位"+(f.noSeat?"  ·  已关闭":FurnitureStations.Available?"  ·  可坐":"  ·  需在 Worlds 工程更新座位"));
                }
            }
            if(original)
            {
                if(!swapCard)
                {
                    int n=U.Options(new[]{"旋转 90°","删除","继续摆放"},-1);
                    if(n==0){f.yaw+=90;SaveItem(f);}
                    if(n==1){DeleteItem();return;}
                    if(n==2){ResetFurniture();error=hint=null;Repaint();SceneView.RepaintAll();return;}
                }
                if(U.Action(fitOnly?"已筛选 · 原位不穿墙":"显示全部同类",fitOnly)) fitOnly=!fitOnly;
            }
            else
            {
                if(FurnitureImport())return;
                decorKind=EditorGUILayout.Popup(decorKind,DecorKinds);
                if(U.Action(wallSnap?"靠墙吸附 · 开":"靠墙吸附 · 关",wallSnap))wallSnap=!wallSnap;
                if(U.Action(surfaceSnap?"放上桌面 · 开":"放上桌面 · 关",surfaceSnap))surfaceSnap=!surfaceSnap;
                var rowInfo=U.Row(66);
                if(brush)
                {
                    var size=FurnitureCard.BoundsOf(brush.Pieces()).size*(decorScale*.01f);
                    string detail=$"{size.x:0.###} × {size.z:0.###} × {size.y:0.###} m";
                    int seats=FurnitureStations.Profile(brush.key).count;
                    if(!brush.Group)detail+=$"\n{brush.triangles:N0} 三角面"+(seats==0?"":$"  ·  {seats} 座"+(FurnitureStations.Available?"":"（需 SDK）"));
                    U.Label(new Rect(rowInfo.x,rowInfo.y,rowInfo.width-82,64),brush.title+"\n"+detail,U.Soft,12);
                    if(U.Button(new Rect(rowInfo.xMax-80,rowInfo.y+7,80,32),"结束摆放"))ResetFurniture();
                }
                else U.Label(rowInfo,"选图片摆下一件，点场景里的家具可换款。",U.Soft,12);
            }
            U.Line();
            decorStyle=EditorGUILayout.Popup(decorStyle,DecorStyles);
            decorSearch=EditorGUILayout.TextField(decorSearch,EditorStyles.toolbarSearchField);
            GUILayout.Space(6);
            int index=0;Rect row=default;
            foreach(var card in FurnitureCard.All.OrderBy(k=>k.kind).ThenBy(k=>k.style).ThenBy(k=>k.title))
            {
                if(decorStyle>0 && card.style!=decorStyle-1 || card.title.IndexOf(decorSearch,StringComparison.OrdinalIgnoreCase)<0)continue;
                if(original)
                {
                    if(card.Group || card.kind!=original.kind)continue;
                    if(fitOnly){try{Replacement(f,card);}catch(LayoutError){continue;}}
                }
                else if(decorKind>0 && card.kind!=decorKind-1)continue;
                if(index%2==0)row=U.Row(111);
                float width=(row.width+4)*.5f;
                var tile=new Rect(row.x+width*(index++%2),row.y,width-4,106);
                if(GUI.Button(tile,new GUIContent("",card.title),GUIStyle.none))
                {
                    if(!original)SetBrush(card);
                    else if(original==card) CancelSwap();
                    else PreviewCard(f,card);
                }
                bool active=card==c;
                U.Fill(tile,active?U.Mint:U.Panel);
                var image=new Rect(tile.x+3,tile.y+3,tile.width-6,74);
                U.Fill(image,new Color(.90f,.88f,.83f));
                if(card.picture && Event.current.type==EventType.Repaint) GUI.DrawTexture(image,card.picture,ScaleMode.ScaleToFit);
                U.Label(new Rect(tile.x+2,tile.y+78,tile.width-4,26),card.title,active?U.Text:Color.white,12);
            }
            if(index==0)U.Note("没有符合条件的家具，请调整筛选或清空搜索。");
        }
    }
}
