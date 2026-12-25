using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    // Only the floor plans cross the scene boundary. Never copy scene cameras,
    // scripts, lights, editor visibility, or references to generated meshes.
    internal sealed class BuildingPlan
    {
        internal string name;
        internal Layout[] floors;
        internal Material[] wall,baseMat;
        internal Vector3 center;
        internal static BuildingPlan Read(string path,string name)
        {
            if(!NaRoomWindow.ExamplePath(path) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                throw new LayoutError("未找到内置样板，请完整导入 Samples。");
            var scene=SceneManager.GetSceneByPath(path);
            bool borrowed=scene.IsValid();
            if(borrowed && !scene.isLoaded)throw new LayoutError("样板已在场景列表，请先加载或移除它。");
            if(!borrowed)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var docs=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<NaRoomDocument>(true))
                    .OrderBy(x=>x.level).ToArray();
                if(docs.Length==0 || docs.Where((x,i)=>x.level!=i || x.plan.hasUpper!=(i<docs.Length-1)).Any())
                    throw new LayoutError("样板楼层不完整。");
                Layout Copy(Layout source)=>JsonUtility.FromJson<Layout>(JsonUtility.ToJson(source));
                Material Asset(Material m)=>m && AssetDatabase.Contains(m)?m:null;
                var p=new BuildingPlan{name=name,floors=docs.Select(x=>Copy(x.plan)).ToArray(),
                    wall=docs.Select(x=>Asset(x.plaster)).ToArray(),baseMat=docs.Select(x=>Asset(x.plinth)).ToArray()};
                foreach(var floor in p.floors)SceneBuilder.EnableOpenings(floor);
                p.center=Center(p.floors[0]);return p;
            }
            finally{if(!borrowed)EditorSceneManager.CloseScene(scene,true);}
        }
        internal static Vector3 Center(Layout p)
        {
            var list=p.Floors;
            if(list.Count==0)return Vector3.zero;
            return new Vector3(list.Min(r=>r.x0)+list.Max(r=>r.x1),0,list.Min(r=>r.z0)+list.Max(r=>r.z1))*.0005f;
        }
    }

    public static partial class SceneBuilder
    {
        internal static bool Finite(float n)=>!float.IsNaN(n) && !float.IsInfinity(n);
        internal static NaRoomDocument[] Buildings()=>SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(go=>go.GetComponentsInChildren<NaRoomDocument>(true)).Where(d=>d.level==0).ToArray();

        internal static NaRoomDocument Place(BuildingPlan plan,Vector3 center,float yaw)
        {
            GuardScene();
            if(!Finite(yaw) || !Finite(center.sqrMagnitude))throw new LayoutError("请输入有效的位置和角度。");
            const string action="放入建筑";
            var before=Active();
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            try
            {
                var levels=new NaRoomDocument[plan.floors.Length];
                string title=plan.name+" "+(Buildings().Length+1);
                for(int i=0;i<levels.Length;i++)
                {
                    var go=new GameObject(title+" · "+(i+1)+" 楼"){tag="EditorOnly"};
                    var d=levels[i]=go.AddComponent<NaRoomDocument>();
                    d.level=i;d.siteName=title;d.siteYaw=yaw;
                    d.siteOrigin=center-d.Turn*plan.center;
                    d.plaster=plan.wall[i];d.plinth=plan.baseMat[i];
                    if(i>0){levels[i-1].above=d;d.below=levels[i-1];}
                    d.plan=JsonUtility.FromJson<Layout>(JsonUtility.ToJson(plan.floors[i]));
                    Undo.RegisterCreatedObjectUndo(go,action);
                }
                foreach(var d in levels) BuildLevel(d,d.plan,action);
                Undo.CollapseUndoOperations(group);Undo.IncrementCurrentGroup();
                Physics.SyncTransforms();
                return current=levels[0];
            }
            catch { Undo.RevertAllDownToGroup(group);current=before;throw; }
        }

        internal static void MoveHouse(NaRoomDocument selected,Vector3 center,float yaw)
        {
            GuardScene();var root=selected;
            while(root.below && root.below.level==root.level-1)root=root.below;
            if(root.level!=0 || root!=Active() && selected!=Active())throw new LayoutError("请重新选择建筑。");
            var chain=new List<NaRoomDocument>();
            for(var d=root;d;d=d.above)
            {
                if(d.level!=chain.Count || d.below!=(chain.Count==0?null:chain.Last()) || !d.output ||
                    d.plan.hasUpper!=(bool)d.above) throw new LayoutError("楼层关联已损坏，请撤销后重试。");
                GuardOwnership(d);chain.Add(d);
            }
            if(!chain.Contains(selected) || !Finite(yaw) || !Finite(center.sqrMagnitude))
                throw new LayoutError("请输入有效的位置和角度。");
            var pivot=BuildingPlan.Center(root.plan);
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            try
            {
                foreach(var d in chain)
                {
                    Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[]{d,d.output.transform},"调整整栋建筑");
                    d.siteYaw=yaw%360;d.siteOrigin=center-d.Turn*pivot;
                    d.output.transform.SetPositionAndRotation(d.Offset,d.Turn);
                }
                Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
                Undo.CollapseUndoOperations(group);Undo.IncrementCurrentGroup();
            }
            catch{Undo.RevertAllDownToGroup(group);throw;}
        }
    }

    public sealed partial class NaRoomWindow
    {
        BuildingPlan inserting;
        NaRoomDocument movingHouse;
        int placementScene;
        float houseYaw,houseBase;
        bool positioning=>inserting!=null || movingHouse;
        bool houseDetails;
        Vector3 SiteWorld(Vector3 p)=>target?target.Pose.MultiplyPoint3x4(p):p;
        Vector3 SiteLocal(Vector3 p)=>target?target.Pose.inverse.MultiplyPoint3x4(p):p;
        Vector3 SiteDir(Vector3 d)=>target?target.Turn*d:d;
        Vector3 SheetDir(Vector3 d)=>target?Quaternion.Inverse(target.Turn)*d:d;
        Ray SiteRay(Ray r)=>new Ray(SiteWorld(r.origin),SiteDir(r.direction));
        Matrix4x4 SheetMatrix=>target?target.Pose:Matrix4x4.identity;

        void EndPlacement(){inserting=null;movingHouse=null;SceneView.RepaintAll();Repaint();}
        static BuildingPlan Starter(string label)
        {
            var floor=new Layout().Add(0,0,4000,4000);
            return new BuildingPlan{name=label,floors=new[]{floor},center=BuildingPlan.Center(floor),
                wall=new Material[1],baseMat=new Material[1]};
        }

        void PlaceTemplate(string path,string label)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null ||
                dragging || stagingPart || swapCard || lifting || wallOffer!=null)
            {error="请先结束编辑或退出播放。";return;}
            try
            {
                var plan=string.IsNullOrEmpty(path)?Starter(label):BuildingPlan.Read(path,label);
                ChangeMode(Mode.Smart);inserting=plan;movingHouse=null;
                houseYaw=houseBase=0;placementScene=SceneManager.GetActiveScene().handle;
                projectPicker=false;Repaint();SceneView.lastActiveSceneView?.Focus();
            }
            catch(Exception ex){error=ex.Message;Repaint();}
        }
        void PlacementPanel()
        {
            GUILayout.Space(12);
            U.Title(inserting!=null?"放入 "+inserting.name:"移动整栋建筑");
            U.Note("鼠标移到场景，左键确定位置。R 转 90°，Esc 放弃。");
            houseBase=EditorGUILayout.FloatField("地面高度 (m)",houseBase);
            houseYaw=EditorGUILayout.FloatField("朝向 (°)",houseYaw);
            if(U.Action("转 90°"))houseYaw=(houseYaw+90)%360;
            if(U.Action("取消放置"))EndPlacement();
            if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Warning);
        }
        bool SiteInput(SceneView v)
        {
            if(!positioning)return false;
            if(EditorApplication.isPlayingOrWillChangePlaymode || placementScene!=SceneManager.GetActiveScene().handle ||
                PrefabStageUtility.GetCurrentPrefabStage()!=null || movingHouse && !target)
            {EndPlacement();return false;}
            var e=Event.current;
            if(e.type==EventType.KeyDown && !EditorGUIUtility.editingTextField)
            {
                if(e.keyCode==KeyCode.Escape){e.Use();EndPlacement();return true;}
                if(e.keyCode==KeyCode.R){houseYaw=(houseYaw+90)%360;e.Use();Repaint();v.Repaint();}
            }
            int id=GUIUtility.GetControlID("NaBoxSite".GetHashCode(),FocusType.Passive);
            if(e.type==EventType.Layout)HandleUtility.AddDefaultControl(id);
            if(e.type==EventType.MouseMove)v.Repaint();
            Ray ray=HandleUtility.GUIPointToWorldRay(e.mousePosition);
            bool ok=new Plane(Vector3.up,Vector3.up*houseBase).Raycast(ray,out var dist) && dist<5000 &&
                SceneBuilder.Finite(houseYaw) && SceneBuilder.Finite(houseBase);
            var pt=ok?ray.GetPoint(dist):Vector3.zero;
            if(ok){pt.x=Snap(pt.x)*.001f;pt.z=Snap(pt.z)*.001f;pt.y=houseBase;}
            var p=inserting!=null?inserting.floors[0]:movingHouse.plan;
            if(e.type==EventType.Repaint)
            {
                if(ok)
                {
                    var turn=Quaternion.Euler(0,houseYaw,0);
                    using(new Handles.DrawingScope(new Color(.18f,1f,.77f),Matrix4x4.TRS(pt-turn*BuildingPlan.Center(p),turn,Vector3.one)))
                    {
                        foreach(var wall in p.walls)Handles.DrawAAPolyLine(4,WallLine(wall,.02f));
                        Handles.DrawLine(BuildingPlan.Center(p),BuildingPlan.Center(p)+Vector3.forward,3);
                    }
                }
                Handles.BeginGUI();
                var r=new Rect(Mathf.Max(4,v.position.width*.5f-172),18,344,33);
                U.Paper(r);U.Label(r,ok?"单击放置   ·   R 转 90°   ·   Esc 取消":"请对准地面  ·  Esc 取消",U.Teal);
                Handles.EndGUI();
            }
            if(!e.alt && e.type==EventType.MouseDown && e.button==0 && GUIUtility.hotControl==0 && HandleUtility.nearestControl==id)
            {
                e.Use();if(!ok){error="请对准地面或调整地面高度。";Repaint();return true;}
                try
                {
                    if(inserting!=null)
                    {
                        var first=SceneBuilder.Place(inserting,pt,houseYaw);
                        EndPlacement();SwitchLevel(first,Top(v));
                    }
                    else
                    {
                        SceneBuilder.MoveHouse(target,pt,houseYaw);
                        EndPlacement();Frame(Top(v));
                    }
                    hint="建筑已放置  ·  Ctrl+Z 撤销";
                }
                catch(Exception ex){error=ex.Message;Repaint();}
            }
            return true;
        }

        void BuildingTools()
        {
            var root=Levels().First();
            var buildings=SceneBuilder.Buildings();
            if(buildings.Length>1)
            {
                int index=Array.IndexOf(buildings,root);
                var labels=buildings.Select((d,i)=>string.IsNullOrEmpty(d.siteName)?"建筑 "+(i+1):d.siteName).ToArray();
                int k=EditorGUILayout.Popup(index,labels);
                if(k>=0 && k!=index){SwitchLevel(buildings[k]);return;}
            }
            if(Levels().Any(d=>d.plan.fixtures.Any(f=>f.Frame && !f.fixedPanel && !f.interactive &&
                (f.kind==FixtureKind.Window || f.style>0))) && U.Action("更新本场景门窗交互"))
            {
                EditorApplication.delayCall+=UpdateSceneOpenings;
                return;
            }
            if(U.Action(houseDetails?"收起整栋调整":"移动 / 旋转整栋"))houseDetails=!houseDetails;
            if(!houseDetails)return;
            var center=root.Pose.MultiplyPoint3x4(BuildingPlan.Center(root.plan));
            var pos=EditorGUILayout.Vector3Field("中心位置 (m)",center);
            float angle=EditorGUILayout.DelayedFloatField("朝向 (°)",root.siteYaw);
            if(U.Action("转 90°"))angle+=90;
            if(pos!=center || angle!=root.siteYaw)
            {
                try{SceneBuilder.MoveHouse(target,pos,angle);SceneView.RepaintAll();}
                catch(LayoutError ex){error=ex.Message;}
            }
            if(U.Action("在场景中放置",true))
            {
                movingHouse=root;inserting=null;placementScene=root.gameObject.scene.handle;
                houseYaw=root.siteYaw;houseBase=root.siteOrigin.y;
                SceneView.RepaintAll();
            }
        }
    }
}
