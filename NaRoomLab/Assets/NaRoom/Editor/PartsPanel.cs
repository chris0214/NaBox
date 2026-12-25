using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        static readonly string[] PartNames={"门","窗","踢脚线","楼梯","屋顶","柱子","大梁"};
        static readonly string[][] Styles={
            new[]{"门套","单开门","双开门"}, new[]{"整窗","双格窗","格栅窗","落地窗"},
            new[]{"素面","带饰条"}, new[]{"直梯","L 形梯","U 形梯","旋转梯"},
            new[]{"平顶","单坡","双坡","四坡","攒尖顶"},new[]{"方柱","圆柱","钢柱"},new[]{"木梁","钢梁"}
        };
        int partTool=-1,partID;
        Fixture draft;
        int span=1600,rise=1300,sill=900;
        bool hideRoof,roomRoof,wrapGlass=true;
        FixtureMesh ghost;
        Layout partEdit;
        float partY;
        int proposedID;

        void ResetParts()
        {
            stagingPart=false;
            partID=proposedID=0; partTool=-1;
            ghost=null; partEdit=null;previewRoofSource=null;
        }

        void ToggleRoofVisibility()
        {
            hideRoof=!hideRoof;
            if(studio && sectionView && !hideRoof)ToggleSection();
            ShowRoofs();
            if(hideRoof)
            {
                if(mode==Mode.Parts && (partID!=0 || partTool>=0) && draft.kind==FixtureKind.Roof)ChoosePart(-1);
                if(mode==Mode.Batch)picked.IntersectWith(Selectable());
            }
            SceneView.RepaintAll();Repaint();
        }

        void ShowRoofs()
        {
            if(!target || target.architecture==null || target.plan.fixtures==null) return;
            for(int i=0;i<target.plan.fixtures.Count && i<target.architecture.Count;i++)
            {
                var go=target.architecture[i];
                if(!go || target.plan.fixtures[i].kind!=FixtureKind.Roof) continue;
                var vis=SceneVisibilityManager.instance;
                if(vis.IsHidden(go)==hideRoof && (go.transform.childCount==0 ||
                    vis.IsHidden(go.transform.GetChild(0).gameObject)==hideRoof)) continue;
                SetVisibility(go,hideRoof,true);
            }
        }

        void ChoosePart(int slot)
        {
            ResetParts(); error=hint=null;
            partTool=slot;
            if(slot>=0)
            {
                var kind=(FixtureKind)slot;
                draft=Fixture.Make(kind,kind==FixtureKind.Roof?2:kind==FixtureKind.Door || kind==FixtureKind.Window?1:0);
                if(draft.CanDress) draft.craft=nextCraft;
                if(draft.Frame){draft.interactive=true;draft.sliding=draft.craft==Craft.Kyoto;}
                if(kind==FixtureKind.Roof && (nextCraft==Craft.Jiangnan || nextCraft==Craft.Kyoto))
                {draft.style=3;draft.overhang=nextCraft==Craft.Jiangnan?660:720;draft.height=1900;}
                if(kind==FixtureKind.Skirt && nextCraft!=Craft.Original) draft.style=1;
                wrapGlass=true;
                span=kind==FixtureKind.Door?1000:1600;
                rise=kind==FixtureKind.Door?2100:1300;
                sill=kind==FixtureKind.Door?0:900;
                if(kind==FixtureKind.Roof)
                {
                    roomRoof=target.plan.fixtures.Exists(f=>f.kind==kind && f.roofScope>0);
                    if(hideRoof){hideRoof=false;ShowRoofs();}
                    if(studio && sectionView)ToggleSection();
                }
            }
            SceneView.RepaintAll(); Repaint();
        }

        void FocusPart(int id)
        {
            ResetParts(); error=hint=null;
            var f=target.plan.fixtures?.Find(v=>v.id==id)??default;
            if(f.id!=0) { partID=id; draft=f; }
            Repaint(); SceneView.RepaintAll();
        }

        void RevisePart(Fixture f)
        {
            ghost=null;partEdit=null;
            if(partID==0) draft=f;
            else if(SafeEdit(()=>target.plan.SetFixture(f),"调整"+PartNames[(int)f.kind])) FocusPart(f.id);
            Repaint();SceneView.RepaintAll();
        }
        static Fixture WithStyle(Fixture f,int index)
        {
            var preset=Fixture.Make(f.kind,index);
            if(f.kind==FixtureKind.Window){f.count=preset.count;f.rows=preset.rows;}
            if(f.kind==FixtureKind.Roof && (f.style==0 || index==0))f.height=preset.height;
            if(f.kind==FixtureKind.Door && index==0)f.interactive=false;
            if(f.kind==FixtureKind.Door && f.style==0 && index>0)f.interactive=!f.fixedPanel;
            f.style=index;
            return f;
        }

        // Only an explicit change to the floor-length window lowers the sill.
        // Craft changes and all other styles preserve the original aperture.
        Layout FrameChange(Fixture f)
        {
            var p=target.plan;
            if(f.kind==FixtureKind.Window && f.style==3 && p.fixtures.Exists(v=>v.id==f.id && v.style!=3))
            {
                var c=p.cuts.Find(k=>k.id==f.anchor && k.wall);
                if(c.id!=0 && c.bottom>0){c.bottom=0;p=p.SetCut(c);}
            }
            return p.SetFixture(f);
        }
        void StylePart(int index)
        {
            if(draft.style==index)return;
            var f=WithStyle(draft,index);
            if(f.Frame && partID!=0)
            {
                if(SafeEdit(()=>FrameChange(f),"切换门窗款式"))FocusPart(f.id);
                return;
            }
            if(f.kind==FixtureKind.Window && f.id==0)
            {wrapGlass=true;sill=index==3?0:900;rise=index==3?2400:1300;span=index==3?2200:1600;}
            if(f.kind==FixtureKind.Door && f.id==0 && span==(draft.style==2?1500:1000))
                span=index==2?1500:1000;
            RevisePart(f);
        }
        void ErasePart()
        {
            if(partID==0) return;
            if(SafeEdit(()=>target.plan.RemoveFixture(partID),"移除构件")) ChoosePart(-1);
        }

        string PartAdvice()
        {
            if(partID!=0)
            {
                if(draft.Frame) return "拖两侧改宽  ·  拖中间沿墙移动  ·  三维可拉高";
                if(draft.kind==FixtureKind.Skirt) return "拖箭头调厚度  ·  三维可拉高";
                if(CanRotate)return "拖圆箭头旋转  ·  Shift 每 15°  ·  R 转 90°  ·  拖主体移动";
                if(draft.kind==FixtureKind.Roof && target.plan.UsesRoofContour(draft))
                    return "屋顶跟着墙走  ·  拖边缘箭头调出檐";
                if(draft.kind==FixtureKind.Roof)return draft.roofScope<0?"已贴合整层，改墙时会自动更新":
                    draft.roofScope>0?"只盖这间房   ·   可改为贴合整层":"自由屋顶   ·   拖箭头改尺寸";
                return "拖箭头改尺寸  ·  蓝色调离地高度  ·  拖主体移动";
            }
            if(partTool<0) return "选构件后点放或拖放，按住 Shift 可连续放置。Esc 返回。";
            switch(draft.kind)
            {
                case FixtureKind.Door: case FixtureKind.Window:
                    if(draft.kind==FixtureKind.Window && draft.style==3 && wrapGlass && target.plan.walls.Exists(w=>w.bow!=0))
                        return "点弧墙可铺落地窗，装好后拖两端改宽度。";
                    return "点墙自动开洞并装框，也可以直接点已有洞口。";
                case FixtureKind.Skirt: return "点房间地面，沿房间内侧铺一圈，自动避开门。";
                case FixtureKind.Column: return "点地面立柱，侧栏可调高度和粗细。";
                case FixtureKind.Beam: return "从梁的一端拖到另一端，靠近柱心自动吸附。";
                case FixtureKind.Roof: return
                    roomRoof?"逐个点房间盖顶，Esc 结束。拖矩形可自由盖顶。":"点任一房间贴合整层，或拖矩形自由盖顶。";
                default: return draft.style==3?"从旋转中心向外拖出半径。":"从楼梯起点沿上楼方向拖出第一段。";
            }
        }

        // Buttons are drawn in the scene as well as available in the dock.
        internal static Rect PartCell(float width,int row,int i,int count)
        {
            float available=Mathf.Max(100,width-160);
            float unit=Mathf.Min(row==0?70:86,Mathf.Floor(available/count));
            float left=Mathf.Max(42,Mathf.Min((width-count*unit)/2,width-112-count*unit));
            return new Rect(left+i*unit,61+row*35,unit,33);
        }
        bool PartBar(SceneView view,Event e)
        {
            float width=view.position.width;
            if(width<534) return false;
            if(partID!=0 && !dragging && ModuleActions(view,e)) return true;
            if(!dragging && (partID!=0 || partTool>=0) && draft.CanDress && CraftBar(view,e)) return true;
            if(width>=960 && target.plan.fixtures!=null && target.plan.fixtures.Exists(f=>f.kind==FixtureKind.Roof))
            {
                var rect=PartCell(width,0,7,8);
                rect.x+=rect.width+8;rect.width=82;
                bool over=rect.Contains(e.mousePosition);
                if(e.type==EventType.Repaint)
                {
                    Handles.BeginGUI();
                    EditorGUI.DrawRect(rect,Paper);
                    ButtonFace(rect,hideRoof?"显示屋顶":"隐藏屋顶",hideRoof,over);
                    Handles.EndGUI();
                }
                if(!dragging && over && e.type==EventType.MouseDown && e.button==0)
                {
                    ToggleRoofVisibility();e.Use();return true;
                }
            }
            int rows=partTool<0 && partID==0?1:2;
            for(int row=0;row<rows;row++)
            {
                int count=row==0?8:Profiles(draft).Length;
                for(int j=0;j<count;j++)
                {
                    var rect=PartCell(width,row,j,count);
                    bool over=rect.Contains(e.mousePosition);
                    if(e.type==EventType.Repaint)
                    {
                        Handles.BeginGUI();
                        EditorGUI.DrawRect(rect,Paper);
                        string title=row==0?(j==0?"选取":PartNames[j-1]):Profiles(draft)[j];
                        bool on=row==0?j-1==partTool:j==draft.style;
                        ButtonFace(new Rect(rect.x+1,rect.y+1,rect.width-2,31),title,on,over);
                        Handles.EndGUI();
                    }
                    if(!over || dragging) continue;
                    if(e.type==EventType.MouseMove) {view.Repaint();return true;}
                    if(e.type==EventType.MouseDown && e.button==0)
                    {
                        if(row==0) ChoosePart(j-1); else StylePart(j);
                        e.Use(); return true;
                    }
                }
            }
            return false;
        }

        void PartsPanel(Layout plan)
        {
            for(int row=0;row<2;row++)
            {
                GUILayout.BeginHorizontal();
                for(int j=0;j<4;j++)
                {
                    int i=row*4+j-1;
                    if(GUILayout.Button(i<0?"选取":PartNames[i],GUILayout.Height(28))) ChoosePart(i);
                }
                GUILayout.EndHorizontal();
            }
            bool hide=EditorGUILayout.ToggleLeft("编辑时隐藏屋顶",hideRoof);
            if(hide!=hideRoof)ToggleRoofVisibility();
            if(plan.fixtures!=null && plan.fixtures.Count>0)
            {
                var names=new[]{"选择已有构件…"}.Concat(plan.fixtures.Select(k=>PartNames[(int)k.kind]+" "+k.id+"   "+
                    (k.Dressed?CraftNames[(int)k.craft]+" · ":"")+Profiles(k)[k.style])).ToArray();
                int current=plan.fixtures.FindIndex(k=>k.id==partID)+1;
                int choice=EditorGUILayout.Popup(current,names);
                if(choice!=current) FocusPart(choice==0?0:plan.fixtures[choice-1].id);
            }
            if(partTool<0 && partID==0) return;
            var f=draft;
            if(f.kind==FixtureKind.Roof && partID==0)
                SetRoofScope(GUILayout.Toolbar(roomRoof?1:0,RoofScopes));
            if(CanRotate)
            {
                float next=EditorGUILayout.DelayedFloatField(f.kind==FixtureKind.Stairs?"起步方向 (°)":"梁方向 (°)",StartAngle);
                if(next!=StartAngle){AimStair(next);return;}
            }
            if(partID!=0 && GUILayout.Button("再放一个同款")) {RepeatPart();return;}
            if(f.kind==FixtureKind.Roof && partID!=0)
            {
                if(GUILayout.Button("贴合整层并跟随外墙")) {CoverHouse();return;}
                if(f.roofScope!=0 && GUILayout.Button("解除贴合，保留当前外框"))
                { f.roofScope=0;RevisePart(f);return; }
            }
            if(f.CanDress)
            {
                int picked=EditorGUILayout.Popup("建筑风格",(int)f.craft,CraftNames);
                if(picked!=(int)f.craft) {SelectCraft((Craft)picked);return;}
                if(plan.fixtures.Any(v=>v.CanDress && v.craft!=f.craft) &&
                    GUILayout.Button("将「"+CraftNames[(int)f.craft]+"」用于全部构件"))
                {DressAll(f.craft);return;}
            }
            int style=EditorGUILayout.Popup(PartNames[(int)f.kind],f.style,Profiles(f));
            if(style!=f.style) { StylePart(style); return; }
            var last=EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth=Mathf.Clamp(position.width*.52f,105,165);
            try
            {
                if(f.Frame) PortalPanel(plan,f);
                int Field(string title,int val,int min=10,int max=30000) =>
                    Mathf.Clamp(EditorGUILayout.DelayedIntField(title,val),min,max);
                EditorGUI.BeginChangeCheck();
                if(HasDetail(f) && EditorGUILayout.ToggleLeft(DetailName(f),Detailed(f))!=Detailed(f)) f=ToggleDetail(f);
                if(f.kind!=FixtureKind.Roof)
                    f.width=Field(f.Frame?"框宽 (mm)":f.kind==FixtureKind.Skirt?"厚度 (mm)":f.kind==FixtureKind.Stairs?"梯段宽 (mm)":"宽度 (mm)",f.width,
                        f.kind==FixtureKind.Stairs?400:10,f.Frame?150:f.kind==FixtureKind.Skirt?100:5000);
                bool autoStair=f.kind==FixtureKind.Stairs && f.elevation==0;
                if(autoStair) f.independent=!EditorGUILayout.ToggleLeft("连接楼上并自动开洞",!f.independent);
                if(autoStair && plan.hasUpper && !f.independent) f.height=Layout.StoreyRise;
                else if(!f.Frame)
                    f.height=Field(f.kind==FixtureKind.Roof?"屋顶升高 (mm)":"高度 (mm)",f.height,20,f.kind==FixtureKind.Skirt?500:30000);
                if(f.anchor==0 && !(f.kind==FixtureKind.Roof && plan.UsesRoofContour(f))) f.elevation=Field("底部标高 (mm)",f.elevation,-20000,50000);
                if(f.kind==FixtureKind.Window)
                {
                    f.count=Field("列数",f.count,1,12); f.rows=Field("行数",f.rows,1,10);
                    f.detail=EditorGUILayout.ToggleLeft("安装玻璃",f.detail);
                }
                if(f.kind==FixtureKind.Stairs)
                {
                    f.count=Field("步数 (0 自动)",f.count,0,128);
                    f.detail=EditorGUILayout.ToggleLeft("扶手",f.detail);
                    GUILayout.Label($"{f.Steps} 步    每步高 {f.height/(float)f.Steps:0.#} mm");
                }
                if(f.kind==FixtureKind.Roof)
                {
                    f.overhang=Field("出檐 (mm)",f.overhang,0,3000);
                    if(f.style>0 && (f.craft==Craft.Jiangnan || f.craft==Craft.Kyoto))
                    {
                        if(!f.plain) f.fixedRoofDetail=!EditorGUILayout.ToggleLeft("远处自动减面",!f.fixedRoofDetail);
                        else GUILayout.Label("轻量屋顶 · 保留瓦纹和主要轮廓",EditorStyles.miniLabel);
                    }
                    f.detail=EditorGUILayout.ToggleLeft(f.style==0?"女儿墙":f.Dressed?"脊饰和瓦当":"屋脊收边",f.detail);
                }
                if(f.kind==FixtureKind.Column) f.detail=EditorGUILayout.ToggleLeft("柱头与柱脚",f.detail);
                if(HasShutter(f))
                    f.shut=EditorGUILayout.ToggleLeft("合上门扇（静态，阻挡通行）",f.shut);
                if(CanFlip(f))
                    f.reverse=EditorGUILayout.ToggleLeft(f.kind==FixtureKind.Roof?"旋转屋脊 90°":f.kind==FixtureKind.Door?"反向开门":"反向转弯",f.reverse);
                if(partID!=0 && f.anchor==0 && f.kind!=FixtureKind.Column && !(f.kind==FixtureKind.Roof && plan.UsesRoofContour(f)))
                {
                    if(f.kind==FixtureKind.Roof)
                    {
                        f.endX=f.x+Math.Sign(f.endX-f.x)*Field("横向跨度 (mm)",Math.Abs(f.endX-f.x),500);
                        f.endZ=f.z+Math.Sign(f.endZ-f.z)*Field("纵向跨度 (mm)",Math.Abs(f.endZ-f.z),500);
                    }
                    else
                    {
                        int run=Field(f.kind==FixtureKind.Beam?"长度 (mm)":f.style==3?"半径 (mm)":"首段长度 (mm)",f.Run,100);
                        if(run!=f.Run)
                        {
                            var dir=new Vector2(f.endX-f.x,f.endZ-f.z).normalized;
                            f.endX=f.x+Mathf.RoundToInt(dir.x*run); f.endZ=f.z+Mathf.RoundToInt(dir.y*run);
                        }
                    }
                }
                if(EditorGUI.EndChangeCheck()) RevisePart(f);
            }
            finally {EditorGUIUtility.labelWidth=last;}
            if(partID==0) return;
            if(f.Dressed)
            {
                int index=plan.fixtures.FindIndex(v=>v.id==partID);
                if(index>=0 && index<target.architecture.Count && target.architecture[index])
                {
                    var mesh=target.architecture[index].GetComponent<MeshFilter>().sharedMesh;
                    long triangles=0;
                    for(int i=0;i<mesh.subMeshCount;i++) triangles+=mesh.GetIndexCount(i)/3;
                    var lod=target.architecture[index].GetComponent<LODGroup>();
                    var far=lod && target.roofGroups!=null?target.roofGroups.IndexOf(lod):-1;
                    if(far>=0 && far<target.roofDistant.Count && target.roofDistant[far])
                    {
                        var light=target.roofDistant[far].GetComponent<MeshFilter>().sharedMesh;
                        long reduced=0;
                        for(int i=0;i<light.subMeshCount;i++) reduced+=light.GetIndexCount(i)/3;
                        GUILayout.Label($"三角面    近景 {triangles:N0}    远景 {reduced:N0}");
                        GUILayout.Label($"自动切换  ·  {mesh.subMeshCount} 种材质  ·  两档共存 {(triangles+reduced):N0} 面",EditorStyles.miniLabel);
                    }
                    else GUILayout.Label($"当前构件    {triangles:N0} 个三角面    {mesh.subMeshCount} 种材质");
                    if(triangles>=15000 && !f.plain)
                        EditorGUILayout.HelpBox("批量摆放时可关闭「精细装饰」来减少面数。",MessageType.Info);
                }
            }
            if(CanRotate && GUILayout.Button("绕起点旋转 90°    R"))
                RotatePart();
            if(GUILayout.Button(f.Frame?"移除构件，保留洞口":"移除构件")) ErasePart();
        }

        void PortalPanel(Layout p,Fixture f)
        {
            Portal a=f.id==0?default:p.PortalAt(f.anchor);
            EditorGUI.BeginChangeCheck();
            int w=EditorGUILayout.DelayedIntField("洞宽 (mm)",f.id==0?span:a.right-a.left);
            int h=EditorGUILayout.DelayedIntField("洞高 (mm)",f.id==0?rise:a.top-a.bottom);
            bool floor=f.kind==FixtureKind.Door || f.anchor!=0 && p.openings.Exists(o=>o.id==f.anchor);
            int y=floor?0:EditorGUILayout.DelayedIntField("底边标高 (mm)",f.id==0?sill:a.bottom);
            if(!EditorGUI.EndChangeCheck()) return;
            if(f.id==0) { if(w!=span)wrapGlass=false;span=w;rise=h;sill=y;return; }
            if(w<200 || w>Layout.Limit || h<200 || h>Layout.Limit || y < -Layout.Limit || y>Layout.Limit)
            { error="请检查门窗尺寸。";return; }
            int left=a.left+(a.right-a.left-w)/2;
            SafeEdit(()=>p.ResizePortal(f,left,left+w,y,y+h),"调整门窗");
            if(error==null) FocusPart(f.id);
        }
    }
}
