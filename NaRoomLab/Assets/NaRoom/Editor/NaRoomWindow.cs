using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NaRoom
{
    public sealed partial class NaRoomWindow : EditorWindow
    {
        internal enum Mode { Select, Room, Split, Push, Door, Smart, Box, Cut, Parts, Batch, Finish, Void, Furniture, Divide }
        static readonly string[] Names = { "Unity", "房间", "画墙", "推墙", "门洞", "编辑", "白盒", "切洞", "构件", "多选", "装修", "挑空", "家具","分墙" };
        static readonly Color Accent = new Color(.14f,.93f,.81f);
        static readonly Color Warm = new Color(1f,.72f,.27f);
        static readonly Color Bad = new Color(1f,.32f,.27f);
        const string WalkKey = "NaRoom.StartWalk";
        [SerializeField] Mode mode = Mode.Smart;
        [SerializeField] int grid=100, width=1000;
        [SerializeField] float distance=.5f;
        [SerializeField] bool cutaway=true;
        Vector2 scroll;
        int sx,sz,x,z,hot,wall,door,selected,sceneId,solidId;
        Layout origin,preview;
        NaRoomDocument target;
        string error,hint;
        bool dragging,chain,lifting,roam;
        GUIStyle label;
        Mode gesture;
        FaceHit hover,pressed;
        Vector2 down;
        Vector3 pointer;
        int delta,boxHeight;
        bool extrude;
        Block[] blocks=Array.Empty<Block>();

        [MenuItem("工具/NaRoom/经典面板")]
        public static void Open()
        {
            var dock=Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w=>w.GetType().Name=="InspectorWindow");
            var window=GetWindow<NaRoomWindow>("NaRoom",true,dock ? new[]{dock.GetType()} : Type.EmptyTypes);
            window.minSize = new Vector2(248,280);
            window.studio=false;
            window.Show();
            window.Refresh();
            window.ChangeMode(Mode.Smart);
            if(window.target) window.Frame(true);
        }

        public static void ShowSample() => OpenStudio();

        [InitializeOnLoadMethod]
        static void HookWalk()
        {
            EditorApplication.playModeStateChanged -= PlayState;
            EditorApplication.playModeStateChanged += PlayState;
        }

        static void PlayState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(WalkKey);
                foreach (var window in Resources.FindObjectsOfTypeAll<NaRoomWindow>()) window.Refresh();
            }
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(WalkKey,false)) return;
            SessionState.EraseBool(WalkKey);
            var buildings=SceneBuilder.Buildings();
            int index=SessionState.GetInt(WalkKey+".building",0);
            var doc = index>=0 && index<buildings.Length?buildings[index]:SceneBuilder.Active();
            int level=SessionState.GetInt(WalkKey+".level",0);
            SessionState.EraseInt(WalkKey+".level");
            while(doc && doc.level>level && doc.below && doc.below.level<doc.level) doc=doc.below;
            while(doc && doc.level<level && doc.above && doc.above.level>doc.level) doc=doc.above;
            if (doc && doc.plan.rooms.Count > 0)
                {
                var actor=new GameObject("NaRoom · 临时试走").AddComponent<NaRoomWalker>();
                actor.Setup(doc.plan,SpawnPoint(doc),doc.siteYaw);
                actor.transform.position=doc.Pose.MultiplyPoint3x4(actor.transform.position);
            }
        }

        // A furnished sample may put a tea table exactly at the old spawn.
        internal static Room SpawnPoint(NaRoomDocument doc)
        {
            var start=doc.plan.WalkStart();
            if(doc.plan.decor.Count==0) return start;
            Physics.SyncTransforms();
            var slabs=Block.Build(doc.plan).Where(b=>b.kind==Part.Floor).Select(b=>b.WalkArea())
                .OrderByDescending(b=>b.id==start.id).ThenByDescending(b=>(long)(b.x1-b.x0)*(b.z1-b.z0));
            foreach(var r in slabs)
            {
                foreach(int sz in new[]{5,2,8,3,7,1,9})
                foreach(int sx in new[]{5,3,7,2,8,1,9})
                {
                    int px=r.x0+(r.x1-r.x0)*sx/10,pz=r.z0+(r.z1-r.z0)*sz/10;
                    if(Math.Min(Math.Min(px-r.x0,r.x1-px),Math.Min(pz-r.z0,r.z1-pz))<340) continue;
                    var at=doc.Pose.MultiplyPoint3x4(Pos(px,pz));
                    if(!Physics.CheckCapsule(at+Vector3.up*.32f,at+Vector3.up*1.5f,.265f,~0,QueryTriggerInteraction.Ignore))
                        return new Room{id=r.id,x0=px-280,x1=px+280,z0=pz-280,z1=pz+280};
                }
            }
            return start;
        }

        internal void Walk()
        {
            Cancel();
            SetCeilings(target,false);
            SessionState.SetInt(WalkKey+".building",Array.IndexOf(SceneBuilder.Buildings(),Levels().First()));
            SessionState.SetInt(WalkKey+".level",target.level);
            SessionState.SetBool(WalkKey,true);
            EditorApplication.isPlaying=true;
        }

        void OnEnable()
        {
            SceneView.duringSceneGui += SceneGUI;
            SceneView.beforeSceneGui += NavigateScene;
            SceneView.beforeSceneGui += PreviewModule;
            Camera.onPostRender += FinishPreviewCamera;
            EditorApplication.update += Tick;
            Undo.undoRedoPerformed += RefreshHistory;
            EditorApplication.hierarchyChanged += HierarchyChanged;
            Refresh();
        }
        void OnDisable()
        {
            UnlockPlan();
            FinishPreviewCamera(previewCamera);
            ForgetPictures();
            EditorApplication.update -= Tick;
            SceneView.duringSceneGui -= SceneGUI;
            SceneView.beforeSceneGui -= NavigateScene;
            SceneView.beforeSceneGui -= PreviewModule;
            Camera.onPostRender -= FinishPreviewCamera;
            Undo.undoRedoPerformed -= RefreshHistory;
            EditorApplication.hierarchyChanged -= HierarchyChanged;
            Cancel();
            if (target && !EditorApplication.isPlaying)
            {
                ShowLevels(true);SetCeilings(target,false);
                if(hideRoof) {hideRoof=false;ShowRoofs();}
            }
        }

        void HierarchyChanged()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneBuilder.Active() != target || SceneManager.GetActiveScene().handle != sceneId) Refresh();
            else Repaint();
        }

        // Only IDs survive history changes. Never restore a preview, a grip,
        // a drag origin or fixture data from the plan we just left.
        void RefreshHistory()
        {
            var owner=target;
            int part=partID,decor=decorId,box=solidId,wallId=selected,cut=cutSelection;
            int partition=partitionWall,room=focusedRoom;
            var batch=picked.ToArray();
            Refresh();
            if(!target || target!=owner || EditorApplication.isPlayingOrWillChangePlaymode)return;
            var p=target.plan;
            if(mode==Mode.Parts && part!=0)FocusPart(part);
            if(mode==Mode.Furniture && p.decor.Exists(f=>f.id==decor))decorId=decor;
            if(mode==Mode.Batch) picked.UnionWith(Selectable().Intersect(batch));
            if(p.solids.Exists(b=>b.source==box))solidId=box;
            if(p.cuts.Exists(c=>c.id==cut))cutSelection=cut;
            if(p.walls.Exists(w=>w.id==wallId))
            {
                selected=wallId;
                if(partition==wallId && p.GetWall(wallId).Exterior)partitionWall=wallId;
            }
            if(p.rooms.Exists(r=>r.id==room))focusedRoom=room;
        }

        void Refresh()
        {
            if(target!=SceneBuilder.Active()){coatRoom=0;ceilingVisible=false;}
            Cancel();
            solidId = selected = focusedRoom = 0;
            error = hint = null;
            sceneId = SceneManager.GetActiveScene().handle;
            target = SceneBuilder.Active();
            blocks = target ? Block.Build(target.plan).ToArray() : Array.Empty<Block>();
            if(target && !EditorApplication.isPlaying) ShowLevels();
            SceneView.RepaintAll();
            Repaint();
        }

        static void SetCeilings(NaRoomDocument doc, bool hide)
        {
            foreach (var go in doc.ceilings)
                if (go)
                {
                    if (SceneVisibilityManager.instance.IsHidden(go)==hide) continue;
                    SetVisibility(go,hide,false);
                }
        }

        void Release()
        {
            if (hot != 0 && GUIUtility.hotControl == hot) GUIUtility.hotControl = 0;
            ClearCurvePreview();curveGrip=default;curveReadout=null;
            dragging = depthSliding = false;
            ClearModulePreview();
            ClearBoxStroke();
            pulled=default;dragMeasure=null;partEdit=null;ghost=null;
            hot = wall = door = 0;
            wallItems=null;
            keepPartition=false;
            alignX=alignZ=null;
            partitionWall=0;
            preview = origin = null;
        }

        void Cancel()
        {
            StopFlying();
            wallOffer=null;
            Release();
            hover=pressed=default;
            cutHover=cutSelection=0;
            ResetParts();picked.Clear();ResetFurniture();stagedOn=null;
            chain=lifting=roam=looking=false;
            moveKeys=0;
        }

        internal void ChangeMode(Mode m)
        {
            if(roam) Frame(false);
            if(m!=Mode.Room)circleRoom=false;
            Cancel(); error = hint = null; selected = solidId = 0; mode = m;
            if(ceilingVisible && !PaintingCeiling && target){ceilingVisible=false;SetCeilings(target,cutaway);}
            if(studio){advanced=false;scroll=Vector2.zero;}
            SceneView.RepaintAll(); Repaint();
        }

        void StartPlan(bool sample)
        {
            try
            {
                SceneBuilder.New(sample ? Layout.Sample() : new Layout());
                Refresh();
                ChangeMode(studio && !sample?Mode.Room:Mode.Smart);
                Frame(true);
            }
            catch (LayoutError e) { error = e.Message; }
        }

        internal void Frame(bool top)
        {
            UnlockPlan();
            var priorPlan=stagedOn;
            var priorCard=swapCard;
            var priorPart=stagingPart;
            var priorDraft=draft;
            var view = SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
            var bounds = new Bounds(new Vector3(4,0,2),new Vector3(8,0,5));
            int keepTool=partTool,keepID=partID;
            var keepSelection=mode==Mode.Batch?picked.ToArray():null;
            int prop=decorId,cut=cutSelection,partition=partitionWall;var activeBrush=brush;
            Cancel();
            cutSelection=cut;partitionWall=partition;
            if(keepSelection!=null) picked.UnionWith(keepSelection);
            if(mode==Mode.Furniture){decorId=prop;brush=activeBrush;}
            if(mode==Mode.Parts && target)
            {
                partTool=keepTool;
                if(keepID!=0) FocusPart(keepID);
            }
            if(studio && target && priorPlan==target.plan)
            {
                if(priorPart && keepID!=0)PreviewFrame(priorDraft);
                else if(priorCard && prop!=0)PreviewCard(target.plan.decor.Find(f=>f.id==prop),priorCard);
            }
            error=hint=null;
            if(!studio && mode!=Mode.Select && mode!=Mode.Parts && mode!=Mode.Void && mode!=Mode.Finish && mode!=Mode.Batch && mode!=Mode.Furniture && mode!=Mode.Box) mode=Mode.Smart;
            if (blocks.Length>0)
            {
                bounds=BoundsOf(blocks[0]);
                foreach (var b in blocks) bounds.Encapsulate(BoundsOf(b));
            }
            if(target && target.architecture!=null)
            {
                bool hasBounds=blocks.Length>0;
                foreach(var g in target.architecture)
                {
                    if(!g) continue;
                    var extent=LocalBounds(g.GetComponent<Renderer>());
                    if(hasBounds) bounds.Encapsulate(extent); else bounds=extent;
                    hasBounds=true;
                }
            }
            if(target && target.plan.decor.Count>0 && blocks.Length==0)
                bounds=FurnitureCard.BoundsOf(target.plan.decor);
            bounds.center=SiteWorld(bounds.center);
            view.in2DMode = false;
            view.orthographic = top;
            float size=Mathf.Max(3,bounds.extents.magnitude*1.28f);
            if(top && blocks.Length>0 && (studio || view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint>=400))
            {
                // Fit the footprint, independent of wall height. Keep room for
                // dimensions, the toolbar and the bottom action strip.
                float aspect=studio?view.position.width/Mathf.Max(1,view.position.height-26):view.camera.aspect;
                size=Mathf.Max(bounds.extents.z/.55f,bounds.extents.x/(.72f*aspect),2f)*Mathf.Min(1,aspect);
                if(studio)
                {
                    bool narrow=view.position.width<=700;
                    size*=narrow?1.19f:.98f;
                    if(view.position.height<435)size*=1.14f;
                    if(narrow) bounds.center-=SiteDir(Vector3.right)*(bounds.extents.x*.21f);
                }
            }
            if(studio && !top && bounds.size.x>bounds.size.z*1.8f && view.camera.aspect>1.24f)size*=.78f;
            bool roofView=!top && mode==Mode.Parts && target && !hideRoof && target.plan.fixtures!=null &&
                target.plan.fixtures.Exists(f=>f.kind==FixtureKind.Roof);
            if(roofView)
            {
                bool wide=bounds.size.x>bounds.size.z*1.8f;
                view.LookAtDirect(bounds.center,target.Turn*Quaternion.Euler(wide?36:19,wide?-12:-23,0),size*(wide?.75f:.72f));
            }
            else view.LookAtDirect(bounds.center,(target?target.Turn:Quaternion.identity)*Quaternion.Euler(top?90:44,top?0:-32,0),size);
            cutaway = true;
            if (target) SetCeilings(target,true);
            view.Repaint(); Repaint();
        }

        void Commit(Layout next, string action,bool decorOnly=false)
        {
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            if(decorOnly) SceneBuilder.UpdateDecor(target,next,action);
            else SceneBuilder.Apply(target,next,action,mode==Mode.Box);
            blocks=Block.Build(next).ToArray();
            ShowLevels();
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(group);
            Undo.IncrementCurrentGroup();
            hover=default;
            error = null;
            cutHover=0;
            hint = action+"完成 · Ctrl+Z 撤销";
            SceneView.RepaintAll();
        }

        static Vector3 Pos(int x, int z) => new Vector3(x*.001f,0,z*.001f);
        static Vector3 At(Wall w, int u) => w.free ? World(w.At((u-w.a)/(double)w.Length)) : w.vertical ? Pos(w.line,u) : Pos(u,w.line);
        int Snap(float meters) => Mathf.RoundToInt(meters*1000/grid)*grid;

        static Wall Pick(Layout p,int px,int pz,int tolerance)
        {
            Wall best = default;
            int dist = tolerance*tolerance+1;
            foreach (var w in p.walls)
            {
                int along = w.Along(px,pz);
                int normal = w.free?(int)Math.Round(w.Distance(new PlanPoint(px,pz))):Math.Abs(w.Normal(px,pz)-w.line);
                int beyond = Math.Max(0,Math.Max(w.a-along,along-w.b));
                if(normal>tolerance || beyond>tolerance) continue;
                int d=normal*normal+beyond*beyond;
                if (d < dist)
                {
                    dist=d; best=w;
                }
            }
            return best;
        }

        static int DoorAt(Layout p,Wall w,int x,int z)
        {
            int u=w.Along(x,z)-w.a;
            return p.openings.Find(d=>d.wall==w.id && d.Left<=u && u<=d.Right).id;
        }

    }
}
