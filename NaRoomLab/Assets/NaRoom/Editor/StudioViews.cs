using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        [SerializeField] bool showDimensions=true,showFurniture=true,showRoomNames=true,showPlanGrid=true;
        bool sectionView,modelGrid;
        bool HidePlanFurniture=>studio && !showFurniture && mode!=Mode.Furniture && mode!=Mode.Batch;
        SceneView lockedPlan;
        bool previousLock;

        void UnlockPlan()
        {
            if(lockedPlan)lockedPlan.isRotationLocked=previousLock;
            lockedPlan=null;
        }

        void SyncPlanLock(SceneView view)
        {
            if(!studio || !target || roam || mode==Mode.Select || !Top(view) || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if(view==lockedPlan)UnlockPlan();
                return;
            }
            if(view==lockedPlan || view!=SceneView.lastActiveSceneView)return;
            UnlockPlan();
            lockedPlan=view;previousLock=view.isRotationLocked;
            view.isRotationLocked=true;
        }

        void ViewTabs(SceneView v,float width,bool top,Action<Rect,string,bool,Action> tab,Action<Rect> box)
        {
            // A view describes what is visible. The floor selector decides
            // which plan is editable. A floor change never creates a floor.
            float edge=width>684?width-216:width-96;
            float start=width>=895?300:225;
            float gap=Mathf.Min(82,(edge-start)/3);
            float left=Mathf.Clamp(width*.5f-1.5f*gap,start,edge-3*gap);
            if(width>875)left=Mathf.Min(left,Mathf.Max(start,edge-3*gap-128));
            box(new Rect(left,57,3*gap,32));
            tab(new Rect(left,57,gap,32),gap>=68?"2D 平面":"平面",top,()=>EditingView(v,true));
            tab(new Rect(left+gap,57,gap,32),gap>=68?"3D 室内":"室内",!top && isolate,()=>EditingView(v,false));
            tab(new Rect(left+gap*2,57,gap,32),gap>=68?"整栋外观":"整栋",!top && !isolate,ExteriorView);
            float x=left+3*gap+6;
            if(!top && isolate && x+116<=edge)
            {
                tab(new Rect(x,57,58,32),sectionView?"补回墙":"剖开",sectionView,ToggleSection);
                x+=60;
            }
            if(x+56<=edge)tab(new Rect(x,57,56,32),top?"图层 ▾":"视图 ▾",false,()=>ViewMenu(v,top));
        }

        void EditingView(SceneView view,bool top)
        {
            if(!view || dragging || lifting)return;
            bool fromHouse=!isolate || PaintingCeiling && ceilingVisible;
            isolate=true;cutaway=true;
            bool roofTool=mode==Mode.Parts && (partID!=0 || partTool>=0) && draft.kind==FixtureKind.Roof;
            if(!top && roofTool){ChangeMode(Mode.Smart);roofTool=false;}
            sectionView=!top;
            hideRoof=!roofTool && target.plan.fixtures.Exists(f=>f.kind==FixtureKind.Roof);
            ShowLevels();
            if(top)partitionWall=0;
            if(fromHouse)Frame(top);else TurnView(view,top,true);
            view.Repaint();Repaint();
        }

        void ExteriorView()
        {
            if(dragging || lifting)return;
            sectionView=false;cutaway=false;
            focusedRoom=wall=cutHover=0;hover=default;
            UnlockPlan();
            ViewOneStorey(false);
            SceneView.RepaintAll();Repaint();
        }

        void GoToFloor(NaRoomDocument doc,SceneView view)
        {
            bool top=Top(view);
            isolate=true;sectionView=!top;cutaway=true;
            SwitchLevel(doc,top);
        }

        void ViewMenu(SceneView v,bool top)
        {
            var menu=new GenericMenu();
            void Option(string label,bool active,Action run)=>menu.AddItem(new GUIContent(label),active,()=>{
                run();Repaint();v.Repaint();
            });
            if(top)
            {
                Option("墙体尺寸",showDimensions,()=>showDimensions=!showDimensions);
                Option("房间与面积",showRoomNames,()=>showRoomNames=!showRoomNames);
                Option("家具图例",showFurniture,()=>showFurniture=!showFurniture);
                Option("底图网格",showPlanGrid,()=>showPlanGrid=!showPlanGrid);
            }
            else
            {
                Option("剖开近侧外墙和屋顶",sectionView,ToggleSection);
                Option("地面网格",modelGrid,()=>modelGrid=!modelGrid);
                menu.AddSeparator("");
                Option("透视",!v.orthographic,()=>v.orthographic=false);
                Option("正交",v.orthographic,()=>v.orthographic=true);
            }
            menu.ShowAsContext();
        }

        void ToggleSection()
        {
            sectionView=!sectionView;
            hover=default;wall=cutHover=0;
            SceneView.RepaintAll();
        }

        // Calculate visibility from the same plan for rendering and picking.
        // The mask is local to one SceneView event. Never touch colliders or save it.
        readonly HashSet<int> openSides=new HashSet<int>(),openCorners=new HashSet<int>(),openFrames=new HashSet<int>();
        readonly HashSet<int> keepCorners=new HashSet<int>();
        bool sectionActive;
        void UpdateSection(SceneView view)
        {
            openSides.Clear();openCorners.Clear();openFrames.Clear();
            sectionActive=!(PaintingCeiling && ceilingVisible) && studio && sectionView && !roam && mode!=Mode.Select && target && !Top(view)
                && !EditorApplication.isPlayingOrWillChangePlaymode;
            if(!sectionActive)return;
            var plan=target.plan;
            var look=SheetDir(view.rotation*Vector3.forward);
            keepCorners.Clear();
            foreach(var w in plan.walls)
            {
                float facing=Vector3.Dot(look,WallAxis(w));
                if(w.Exterior && (w.minus==0?facing:-facing)>.14f)
                {
                    openSides.Add(w.id);
                    openCorners.Add(w.start);openCorners.Add(w.end);
                }
                else {keepCorners.Add(w.start);keepCorners.Add(w.end);}
            }
            openCorners.ExceptWith(keepCorners);
            foreach(var d in plan.openings)if(openSides.Contains(d.wall))openFrames.Add(d.id);
            foreach(var c in plan.cuts)if(c.wall && openSides.Contains(c.host))openFrames.Add(c.id);
        }

        bool SectionBlock(Block b)=>sectionActive && (b.kind==Part.Ceiling ||
            (b.kind==Part.Wall || b.kind==Part.Lintel) && openSides.Contains(b.source) ||
            b.kind==Part.Joint && openCorners.Contains(b.source) ||
            b.kind==Part.Infill && openFrames.Contains(b.source));

        bool SectionFixture(Fixture f)=>sectionActive && (f.kind==FixtureKind.Roof ||
            f.Frame && openFrames.Contains(f.anchor));

        void PreviewSection(SceneView v)
        {
            if(!sectionActive)return;
            void Mute(Renderer r)
            {
                if(!r || r.forceRenderingOff)return;
                previewCamera=v.camera;r.forceRenderingOff=true;movingProps.Add(r);
            }
            for(int i=0;i<blocks.Length && i<target.owned.Count;i++)
                if(SectionBlock(blocks[i]) && target.owned[i])Mute(target.owned[i].GetComponent<Renderer>());
            for(int i=0;i<target.plan.fixtures.Count && i<target.architecture.Count;i++)
                if(SectionFixture(target.plan.fixtures[i]) && target.architecture[i])
                    foreach(var r in target.architecture[i].GetComponentsInChildren<Renderer>())Mute(r);
        }

        void DrawSectionEdge(Layout plan)
        {
            if(!sectionActive)return;
            Handles.zTest=UnityEngine.Rendering.CompareFunction.LessEqual;
            Handles.color=new Color(.12f,.31f,.34f,.85f);
            foreach(var w in plan.walls)if(openSides.Contains(w.id))
                Handles.DrawAAPolyLine(3,WallLine(w,.01f));
            Handles.zTest=UnityEngine.Rendering.CompareFunction.Always;
        }
    }
}
