using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        internal int decorId;
        int decorStyle,decorKind,decorAngle,decorHeight,decorScale=100;
        string decorSearch="",moduleTitle="我的组合";
        internal FurnitureCard brush;
        Furnishing[] cursor;
        Furnishing[] wallItems;
        bool surfaceSnap=true,decorMoving,wallSnap=true;
        readonly List<Renderer> movingProps=new List<Renderer>();
        Vector3 decorStart;
        static readonly string[] DecorStyles={"全部","中式","日式","西式","自建"};
        static readonly string[] DecorKinds={"全部类型","座椅沙发","桌几","柜架","灯具摆件","屏风地垫","床铺","组合模块"};

        void ResetFurniture()
        {
            swapCard=null;
            brush=null;cursor=null;decorId=0;decorMoving=false;
        }
        string FurnitureAdvice()=>brush?"单击摆放  ·  Shift 连放  ·  R 旋转  ·  右键结束":
            decorId!=0?"拖动家具  ·  R 旋转  ·  点侧栏图片预览换款":"点侧栏图片摆家具  ·  选中已有家具可移动或换款";
        bool OnlyFurniture()=>picked.Count!=0 && picked.All(id=>target.plan.decor.Any(f=>f.id==id));
        void ModulePanel()
        {
            moduleTitle=EditorGUILayout.TextField("组合名",moduleTitle);
            if(GUILayout.Button("保存为家具组合",GUILayout.Height(26)))
            {
                string path=EditorUtility.SaveFilePanelInProject("另存家具组合",moduleTitle,"asset","保存后在家具 → 自建中复用");
                if(!string.IsNullOrEmpty(path))
                {
                    try
                    {
                        var card=FurnitureCard.SaveGroup(AssetDatabase.GenerateUniqueAssetPath(path),moduleTitle,
                            GroupPieces());
                        ChangeMode(Mode.Furniture);SetBrush(card);decorStyle=4;decorKind=0;decorSearch="";
                    }
                    catch(Exception ex){error=ex.Message;}
                }
            }
            if(GUILayout.Button("删除选中家具") && SafeEdit(()=>target.plan.ClearFurniture(picked),"删除家具",true)) picked.Clear();
        }
        Furnishing[] GroupPieces()
        {
            var ids=FurniturePlacement.IncludingTops(target.plan,picked);
            return target.plan.decor.Where(f=>ids.Contains(f.id)).ToArray();
        }
        internal void SetBrush(FurnitureCard choice)
        {
            ResetFurniture();brush=choice;error=null;
            decorAngle=decorHeight=0;decorScale=100;
            SceneView.lastActiveSceneView?.Focus();SceneView.RepaintAll();
        }
        void FurniturePanel()
        {
            if(target.plan.fixtures.Any(f=>f.kind==FixtureKind.Roof))
            {
                bool cut=EditorGUILayout.ToggleLeft("编辑家具时隐藏屋顶",hideRoof);
                if(cut!=hideRoof)ToggleRoofVisibility();
            }
            wallSnap=EditorGUILayout.ToggleLeft("靠墙吸附   ·   拖动时 Shift 暂停",wallSnap);
            var saved=target.plan.decor.Find(f=>f.id==decorId);
            var choice=brush?brush:saved.id!=0?FurnitureCard.Get(saved.model):null;
            var full=target.plan.decor.Sum(p=>FurnitureCard.Get(p.model).triangles);
            GUILayout.Label("本层家具  "+target.plan.decor.Count+" 件  ·  "+full.ToString("N0")+" 三角面",EditorStyles.boldLabel);
            if(choice)
            {
                GUILayout.Label(choice.title+"   "+choice.triangles.ToString("N0")+" 面  ·  "+choice.source,EditorStyles.boldLabel);
                GUILayout.BeginHorizontal();
                bool left=GUILayout.Button("↶  90°"),right=GUILayout.Button("90°  ↷");
                bool stop=GUILayout.Button(brush?"结束摆放":"取消选中");
                GUILayout.EndHorizontal();
                if(stop) { ResetFurniture();return; }
                int change=left?-90:right?90:0;
                if(saved.id!=0)
                {
                    EditorGUI.BeginChangeCheck();
                    saved.yaw=EditorGUILayout.DelayedIntField("角度 (°)",saved.yaw)+change;
                    saved.y=EditorGUILayout.DelayedIntField("离地 (mm)",saved.y);
                    saved.scale=10*EditorGUILayout.IntSlider("大小 (%)",saved.scale/10,10,500);
                    saved.noCollision=!EditorGUILayout.ToggleLeft("生成简化碰撞",!saved.noCollision);
                    var seats=FurnitureStations.Profile(saved.model).count;
                    if(seats>0)
                    {
                        var options=FurnitureCard.All.Where(c=>!c.Group && FurnitureStations.Profile(c.key).count>0)
                            .OrderBy(c=>c.style).ThenBy(c=>c.title).ToArray();
                        int current=Array.IndexOf(options,choice);
                        int selectedSeat=EditorGUILayout.Popup("原位换款",current,options.Select(c=>c.title).ToArray());
                        if(selectedSeat>=0 && selectedSeat!=current)
                        {
                            saved.model=options[selectedSeat].key;
                            seats=FurnitureStations.Profile(saved.model).count;
                        }
                        saved.noSeat=!EditorGUILayout.ToggleLeft("VRChat 可坐   ·   "+seats+" 个座位",!saved.noSeat);
                        if(!saved.noSeat && !FurnitureStations.Available)
                            GUILayout.Label("已记住座位设置。导入 Worlds 工程后，点「工具 → NaRoom → VRChat → 更新本场景座位」。",EditorStyles.wordWrappedLabel);
                    }
                    if(EditorGUI.EndChangeCheck() || change!=0) SaveItem(saved);
                    GUILayout.BeginHorizontal();
                    if(GUILayout.Button("再放同款")) SetBrush(choice);
                    if(GUILayout.Button("删除")) DeleteItem();
                    GUILayout.EndHorizontal();
                }
                else
                {
                    decorAngle=(EditorGUILayout.DelayedIntField("角度 (°)",decorAngle)+change)%360;
                    decorHeight=EditorGUILayout.DelayedIntField("离地 (mm)",decorHeight);
                    decorScale=EditorGUILayout.IntSlider("大小 (%)",decorScale,10,300);
                    surfaceSnap=EditorGUILayout.ToggleLeft("自动落在桌面、地毯或榻榻米上",surfaceSnap);
                }
            }
            GUILayout.Space(6);
            decorStyle=GUILayout.Toolbar(decorStyle,DecorStyles,GUILayout.Height(25));
            GUILayout.BeginHorizontal();
            decorKind=EditorGUILayout.Popup(decorKind,DecorKinds,GUILayout.Width(98));
            decorSearch=EditorGUILayout.TextField(decorSearch,EditorStyles.toolbarSearchField);
            GUILayout.EndHorizontal();
            var cards=FurnitureCard.All.Where(c=>(decorStyle==0 || c.style==decorStyle-1) &&
                (decorKind==0 || c.kind==decorKind-1) &&
                (c.title+" "+c.key).IndexOf(decorSearch.Trim(),StringComparison.OrdinalIgnoreCase)>=0)
                .OrderByDescending(c=>c.Group).ThenBy(c=>c.style).ThenBy(c=>c.kind).ThenBy(c=>c.title).ToArray();
            int cols=Mathf.Clamp(Mathf.FloorToInt((position.width-32)/108),2,6);
            if(cards.Length==0) GUILayout.Label("没有匹配的家具。可在「多选」中保存家具组合。",EditorStyles.wordWrappedLabel);
            for(int i=0;i<cards.Length;i+=cols)
            {
                var row=GUILayoutUtility.GetRect(1,119,GUILayout.ExpandWidth(true));
                float unit=row.width/cols;
                for(int j=0;j<cols && i+j<cards.Length;j++)
                {
                    var card=cards[i+j];var tile=new Rect(row.x+j*unit+2,row.y+2,unit-4,115);
                    if(GUI.Button(tile,new GUIContent("",card.title+" · "+card.source+" · "+card.triangles+" 面"),GUIStyle.none))
                        SetBrush(card);
                    if(Event.current.type!=EventType.Repaint) continue;
                    bool hover=tile.Contains(Event.current.mousePosition);
                    EditorGUI.DrawRect(tile,card==choice?SelectedFill:hover?HoverFill:Paper);
                    var img=new Rect(tile.x+3,tile.y+3,tile.width-6,73);
                    EditorGUI.DrawRect(img,new Color(.9f,.88f,.83f));
                    if(card.picture) GUI.DrawTexture(img,card.picture,ScaleMode.ScaleToFit);
                    DrawText(new Rect(tile.x,tile.y+77,tile.width,19),card.title,card==choice?Caption:ToolText);
                    var small=new GUIStyle(card==choice?Caption:ToolText){fontSize=11,fontStyle=FontStyle.Normal};
                    DrawText(new Rect(tile.x,tile.y+96,tile.width,17),card.triangles.ToString("N0")+" 面",small);
                }
            }
        }
        void DeleteItem()
        {
            if(decorId!=0 && SafeEdit(()=>target.plan.ClearFurniture(new[]{decorId}),"删除家具",true)) ResetFurniture();
        }
        internal void SaveItem(Furnishing item)
        {
            item.yaw%=360;
            SafeEdit(()=>
            {
                var set=FurniturePlacement.Follow(target.plan,item);
                int dx=0,dz=0;
                FurniturePlacement.Fit(set,blocks,false,false,ref dx,ref dz);
                FurniturePlacement.CheckFloor(target.plan,set);
                return target.plan.Furnish(set,true);
            },"编辑家具",true);
        }
        int PickFurniture(Ray ray,bool top,int ignore=0,bool landing=false,float? visibleUntil=null)
        {
            if(top && HidePlanFurniture)return 0;
            var list=target.plan.decor;
            if(list.Count==0) return 0;
            var hit=top || visibleUntil.HasValue?default:Surface(ray,false);
            float best=visibleUntil??(hit.Valid?Vector3.Distance(hit.point,ray.origin):float.MaxValue);
            int key=0;
            foreach(var f in list)
            {
                if(f.id==ignore) continue;
                var model=FurnitureCard.Get(f.model);
                if(landing && model.kind!=1 && f.model!="tatami" && f.model!="carpet") continue;
                var inv=FurnitureCard.Matrix(f).inverse;
                var local=new Ray(inv.MultiplyPoint3x4(ray.origin),inv.MultiplyVector(ray.direction));
                if(!model.mesh.bounds.IntersectRay(local,out float t)) continue;
                t*=f.scale*.001f;
                if(t>=best) continue;
                key=f.id;best=t;
            }
            return key;
        }
        void FurnitureInput(SceneView view,Event e,int id,int hit=0)
        {
            if(e.type==EventType.Layout) {HandleUtility.AddDefaultControl(id);return;}
            if(e.type==EventType.MouseLeaveWindow && !dragging) {cursor=null;view.Repaint();return;}
            if(e.type==EventType.KeyDown && !EditorGUIUtility.editingTextField)
            {
                if(e.keyCode==KeyCode.Escape)
                {
                    if(brush || decorId!=0){ResetFurniture();Release();} else ChangeMode(Mode.Smart);
                    error=null;
                }
                else if(e.keyCode==KeyCode.Delete && !dragging) DeleteItem();
                else if(e.keyCode==KeyCode.R && !dragging && !e.control && !e.command && !e.alt)
                {
                    if(brush)
                    {
                        decorAngle=(decorAngle+90)%360;
                        UpdateCursor(SheetRay(e.mousePosition),Top(view));
                    }
                    else if(decorId!=0)
                    {
                        var f=target.plan.decor.Find(k=>k.id==decorId);f.yaw+=90;SaveItem(f);
                    }
                }
                else return;
                e.Use();Repaint();view.Repaint();return;
            }
            if(e.alt && !dragging) return;
            if(e.type==EventType.Ignore || dragging && origin!=target.plan) {Release();ResetFurniture();return;}
            if(e.type==EventType.MouseDown && e.button==1)
            {Release();ResetFurniture();error=null;e.Use();Repaint();view.Repaint();return;}
            if(e.button!=0 || e.type!=EventType.MouseDown && e.type!=EventType.MouseDrag &&
               e.type!=EventType.MouseMove && e.type!=EventType.MouseUp) return;
            var ray=SheetRay(e.mousePosition);
            if(brush)
            {
                UpdateCursor(ray,Top(view));
                if(e.type==EventType.MouseDown && GUIUtility.hotControl==0 && HandleUtility.nearestControl==id)
                {
                    if(cursor!=null && error==null && SafeEdit(()=>target.plan.Furnish(cursor),"放置"+brush.title,true))
                    {
                        cursor=null;
                        if(!e.shift)
                        {
                            brush=null;
                            if(!studio)decorId=target.plan.decor.Last().id;
                        }
                    }
                    e.Use();Repaint();
                }
                view.Repaint();return;
            }
            if(e.type==EventType.MouseDown && GUIUtility.hotControl==0 && HandleUtility.nearestControl==id)
            {
                decorId=hit;error=null;
                if(decorId!=0)
                {
                    partY=FurnitureCard.BoundsOf(target.plan.decor.Find(m=>m.id==decorId)).center.y;
                    if(new Plane(Vector3.up,partY*-1).Raycast(ray,out var t))
                    {
                        decorStart=ray.GetPoint(t);down=e.mousePosition;
                        gesture=Mode.Furniture;origin=target.plan;hot=GUIUtility.hotControl=id;dragging=decorMoving=true;
                    }
                }
                e.Use();view.Repaint();Repaint();return;
            }
            if(!decorMoving || !dragging || hot!=id) return;
            cursor=null;
            if((e.mousePosition-down).sqrMagnitude>12 && new Plane(Vector3.up,-partY).Raycast(ray,out float at))
            {
                var f=origin.decor.Find(m=>m.id==decorId);
                var delta=ray.GetPoint(at)-decorStart;
                int dx=Snap(delta.x),dz=Snap(delta.z);
                cursor=FurniturePlacement.Follow(origin,f);
                error=null;
                try
                {
                    FurniturePlacement.Fit(cursor,blocks,wallSnap && !e.shift,true,ref dx,ref dz);
                    if(FurniturePlacement.Parent(origin,f)!=0 && FurniturePlacement.Parent(origin,cursor[0])==0)
                    {
                        cursor[0].y=0;
                        FurniturePlacement.Check(cursor,blocks);
                    }
                    FurniturePlacement.CheckFloor(origin,cursor);
                }
                catch(LayoutError ex){error=ex.Message;}
            }
            if(e.type==EventType.MouseUp)
            {
                if(cursor!=null && error==null) SafeEdit(()=>target.plan.Furnish(cursor,true),"移动家具",true);
                Release();decorMoving=false;cursor=null;
            }
            e.Use();view.Repaint();
        }
        void UpdateCursor(Ray ray,bool top)
        {
            cursor=null;error=null;int height=decorHeight;
            if(surfaceSnap && height==0 && !brush.Group)
            {
                int key=PickFurniture(ray,top,0,true);
                if(key!=0)
                {
                    var support=target.plan.decor.Find(m=>m.id==key);
                    if(brush.kind==3 || support.model=="tatami" || support.model=="carpet")
                        height=Mathf.RoundToInt(FurnitureCard.BoundsOf(support).max.y*1000);
                }
            }
            if(!new Plane(Vector3.up,-height*.001f).Raycast(ray,out float at) || at>5000) return;
            // A click on the wall in perspective should land against the
            // visible face, not on the floor behind the wall.
            var hit=top?default:Surface(ray,false);
            bool face=hit.Valid && !hit.Solid && hit.axis!=1 && (hit.point-ray.origin).sqrMagnitude<at*at;
            var point=face?hit.point:ray.GetPoint(at);
            cursor=brush.Pieces().Select(f=>f.Placed(Snap(point.x),height,Snap(point.z),decorAngle,decorScale*10)).ToArray();
            if(face)
            {
                var bounds=FurnitureCard.BoundsOf(cursor);
                float edge=hit.positive?bounds.min[hit.axis]:bounds.max[hit.axis];
                int delta=Mathf.RoundToInt((point[hit.axis]-edge)*1000)+(hit.positive?4:-4);
                for(int i=0;i<cursor.Length;i++)
                    if(hit.axis==0)cursor[i].x+=delta;else cursor[i].z+=delta;
            }
            int dx=0,dz=0;
            try
            {
                FurniturePlacement.Fit(cursor,blocks,wallSnap,false,ref dx,ref dz);
                FurniturePlacement.CheckFloor(target.plan,cursor);
            }
            catch(LayoutError ex){error=ex.Message;}
        }
        void DrawFurniturePlan(Layout plan)
        {
            foreach(var f in plan.decor.OrderBy(m=>m.y))
            {
                if(studio && decorMoving && cursor!=null && cursor.Any(item=>item.id==f.id)) continue;
                if(studio){FurnitureSymbol(f,f.id==decorId);continue;}
                var card=FurnitureCard.Get(f.model);
                var half=card.mesh.bounds.extents;var m=FurnitureCard.Matrix(f);
                Vector3 Pt(float a,float b)=>m.MultiplyPoint3x4(new Vector3(a*half.x,0,b*half.z));
                var poly=new[]{Pt(-1,-1),Pt(-1,1),Pt(1,1),Pt(1,-1)};
                Handles.color=Color.white;
                Handles.DrawSolidRectangleWithOutline(poly,new Color(.67f,.51f,.32f,.68f),f.id==decorId?Active:Ink);
                Handles.color=Ink;Handles.DrawAAPolyLine(3,Pt(-.32f,-.92f),Pt(.32f,-.92f));
            }
        }
        void PreviewFurniture(SceneView view,Furnishing[] items,bool mute)
        {
            if(!target || Top(view) || items==null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach(var f in items)
            {
                var c=FurnitureCard.Get(f.model);
                for(int i=0;i<c.materials.Length;i++)
                    Graphics.DrawMesh(c.mesh,Matrix4x4.Translate(StoreyOffset)*FurnitureCard.Matrix(f),c.materials[i],0,view.camera,i);
            }
            if(!mute) return;
            int first=target.owned.Count-target.plan.decor.Count;
            if(first<0) return;
            previewCamera=view.camera;
            foreach(var item in items)
            {
                int k=target.plan.decor.FindIndex(v=>v.id==item.id);
                if(k<0 || !target.owned[first+k]) continue;
                var renderer=target.owned[first+k].GetComponent<Renderer>();
                if(!renderer || renderer.forceRenderingOff) continue;
                movingProps.Add(renderer);renderer.forceRenderingOff=true;
            }
        }
        void DrawFurnitureCursor(bool top)
        {
            if(cursor!=null)
            {
                foreach(var f in cursor)
                {
                    var b=FurnitureCard.BoundsOf(f);
                    if(top && studio && error==null){FurnitureSymbol(f,true);continue;}
                    Handles.color=error==null?Accent:Bad;Handles.DrawWireCube(b.center,b.size);
                }
                if(studio && error!=null && cursor.Length>0)
                {
                    var b=FurnitureCard.BoundsOf(cursor[0]);
                    PlanStamp(b.center+(top?Vector3.forward:Vector3.up)*HandleUtility.GetHandleSize(b.center)*.52f,
                        error,Color.white,Bad,13,true);
                }
            }
            else if(decorId!=0)
            {
                var f=target.plan.decor.Find(m=>m.id==decorId);
                if(f.id==0) return;
                var b=FurnitureCard.BoundsOf(f);Handles.color=Warm;Handles.DrawWireCube(b.center,b.size);
            }
        }
    }
}
