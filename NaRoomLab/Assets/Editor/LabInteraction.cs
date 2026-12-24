using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Mode = NaRoom.NaRoomWindow.Mode;

namespace NaRoom
{
    public static class LabInteraction
    {
        const string PlayStep="NaRoom.Lab.PlayStep";
        [InitializeOnLoadMethod]
        static void RegisterChecks()
        {
            if (!Application.isBatchMode) return;
            EditorApplication.update-=WatchPlay;
            EditorApplication.update+=WatchPlay;
        }

        public static void TestPlay()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch only");
            EditorSceneManager.OpenScene("Assets/NaRoomSample.unity");
            SessionState.SetInt(PlayStep,1);
            SessionState.SetFloat("NaRoom.Lab.Timeout",(float)EditorApplication.timeSinceStartup+50f);
            EditorWindow.GetWindow<NaRoomWindow>().Walk();
        }

        public static void TestHousePlay()
        {
            if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"))
                throw new InvalidOperationException("Lab batch only");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            ArchitectureDemo.OpenGallery();
            if(!SceneBuilder.Active() || SceneBuilder.Active().plan.fixtures.Count!=39)
                throw new InvalidOperationException("Open gallery");
            ArchitectureDemo.OpenHouse();
            if(!SceneBuilder.Active() || SceneBuilder.Active().plan.fixtures.Count!=16)
                throw new InvalidOperationException("Open house");
            SessionState.SetInt(PlayStep,3);
            SessionState.SetFloat("NaRoom.Lab.Timeout",(float)EditorApplication.timeSinceStartup+50f);
        }

        public static void TestDuplexPlay()
        {
            CraftMaterials.RequireLab();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            SessionState.SetInt(PlayStep,8);
            SessionState.SetFloat("NaRoom.Lab.Timeout",(float)EditorApplication.timeSinceStartup+60f);
            DuplexDemo.Launch();
            EditorApplication.delayCall+=()=>
            {
                try
                {
                    var doc=SceneBuilder.Active();
                    if(!doc || !doc.above || doc.gameObject.scene.path!="Assets/NaRoomDuplex.unity")
                        throw new InvalidOperationException("Duplex menu");
                    var view=EditorWindow.GetWindow<SceneView>();
                    var old=view.position;view.position=new Rect(20,20,1280,830);
                    try
                    {
                        view.Focus();
                        DuplexDemo.FrameInterior(EditorWindow.GetWindow<NaRoomWindow>());
                        FusionCheck.CaptureBar(view,"HomeStart");
                    }
                    finally {view.position=old;}
                    Debug.Log("NaRoom HOME launcher PASS");
                    SceneBuilder.SelectLevel(doc.above);
                    NaRoomWindow.Open();
                    SessionState.SetInt(PlayStep,7);
                    EditorWindow.GetWindow<NaRoomWindow>().Walk();
                }
                catch(Exception ex)
                {
                    SessionState.SetInt(PlayStep,0);
                    Debug.LogException(ex);
                    EditorApplication.Exit(1);
                }
            };
        }

        public static void TestEavesPlay()
        {
            CraftMaterials.RequireLab();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            EavesDemo.OpenTown();
            if(SceneBuilder.Active().plan.fixtures.Last().craft!=Craft.Kyoto) throw new InvalidOperationException("Town menu");
            EavesDemo.OpenCourt();
            var doc=SceneBuilder.Active();
            if(doc.plan.fixtures.Last().craft!=Craft.Jiangnan) throw new InvalidOperationException("Court menu");
            var entry=doc.plan.fixtures.Single(v=>v.DoorClosed);
            entry.shut=false;
            SceneBuilder.Apply(doc,doc.plan.SetFixture(entry),"样板试走");
            SessionState.SetInt(PlayStep,6);
            SessionState.SetFloat("NaRoom.Lab.Timeout",(float)EditorApplication.timeSinceStartup+60f);
            EditorWindow.GetWindow<NaRoomWindow>().Walk();
        }

        // Use the saved street, but open its five doors only in this unsaved session.
        public static void TestStylePlay()
        {
            CraftMaterials.RequireLab();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            StyleDemo.Open();
            var doc=SceneBuilder.Active();
            if(!doc || doc.plan.fixtures.Count(f=>f.DoorClosed)!=5) throw new InvalidOperationException("style menu or doors");
            var layout=doc.plan;
            foreach(var door in doc.plan.fixtures.Where(f=>f.DoorClosed))
            {
                var opened=door;opened.shut=false;
                layout=layout.SetFixture(opened);
            }
            SceneBuilder.Apply(doc,layout,"试走开门");
            SessionState.SetInt(PlayStep,5);
            SessionState.SetFloat("NaRoom.Lab.Timeout",(float)EditorApplication.timeSinceStartup+60f);
            EditorWindow.GetWindow<NaRoomWindow>().Walk();
        }

        static int houseFrames;
        static void WatchPlay()
        {
            int step=SessionState.GetInt(PlayStep,0);
            if (step==0) return;
            try
            {
                if (EditorApplication.timeSinceStartup>SessionState.GetFloat("NaRoom.Lab.Timeout",0))
                    throw new TimeoutException("Play mode step "+step);
                if(step==7 && EditorApplication.isPlaying && Time.frameCount>15)
                {
                    var walker=UnityEngine.Object.FindObjectOfType<NaRoomWalker>();
                    if(!walker) throw new InvalidOperationException("Upper floor walker");
                    for(int i=0;i<60;i++) walker.Step(0,0,1f/60);
                    var pos=walker.transform.position;
                    if(Mathf.Abs(pos.y-3)>.09f) throw new InvalidOperationException("Upper floor spawn "+pos);
                    Debug.Log("NaRoom HOME second floor spawn PASS "+pos);
                    SessionState.SetInt(PlayStep,2);
                    EditorApplication.isPlaying=false;
                }
                if(step==5 && EditorApplication.isPlaying && Time.frameCount>3)
                {
                    var walker=UnityEngine.Object.FindObjectOfType<NaRoomWalker>();
                    if(!walker || !walker.GetComponentInChildren<Camera>()) return;
                    var body=walker.GetComponent<CharacterController>();
                    for(int k=0;k<StyleDemo.Families.Length;k++)
                    {
                        body.enabled=false;
                        walker.transform.SetPositionAndRotation(new Vector3(1.93f+k*7.4f,.025f,2.2f),Quaternion.Euler(0,180,0));
                        body.enabled=true;
                        Physics.SyncTransforms();
                        for(int j=0;j<158;j++) walker.Step(0,1,.02f);
                        var porch=walker.transform.position;
                        if(porch.z> -3.7f || porch.y> -1f || porch.y< -1.75f)
                            throw new InvalidOperationException("style passage "+k+" "+porch);
                        for(int j=0;j<161;j++) walker.Step(0,-1,.02f);
                        var inside=walker.transform.position;
                        if(inside.z<1.5f || Mathf.Abs(inside.y)>.1f)
                            throw new InvalidOperationException("style return "+k+" "+inside);
                        Debug.Log("NaRoom QA STYLES Play "+StyleDemo.Families[k]+" porch "+porch+" inside "+inside);
                    }
                    SessionState.SetInt(PlayStep,2);
                    EditorApplication.isPlaying=false;
                }
                if(step==3 && ++houseFrames>14)
                {
                    var view=EditorWindow.GetWindow<SceneView>();
                    view.position=new Rect(40,40,1250,840);
                    EditorWindow.GetWindow<NaRoomWindow>().Frame(false);
                    FusionCheck.CaptureBar(view,"HouseMenu");
                    Debug.Log("NaRoom QA ARCH MENU PASS gallery and house");
                    SessionState.SetInt(PlayStep,4);
                    EditorWindow.GetWindow<NaRoomWindow>().Walk();
                }
                if((step==4 || step==6) && EditorApplication.isPlaying && Time.frameCount>3)
                {
                    var walker=UnityEngine.Object.FindObjectOfType<NaRoomWalker>();
                    if(!walker || !walker.GetComponentInChildren<Camera>()) return;
                    walker.transform.SetPositionAndRotation(new Vector3(step==6?4.2f:3.5f,.025f,2.2f),Quaternion.Euler(0,180,0));
                    Physics.SyncTransforms();
                    for(int i=0;i<(step==6?125:130);i++) walker.Step(0,1,.02f);
                    var porch=walker.transform.position;
                    if(porch.z>(step==6?-2.65f:-2.85f) || porch.y>-.45f || porch.y< -1f) throw new InvalidOperationException("Down steps "+porch);
                    for(int i=0;i<145;i++) walker.Step(0,-1,.02f);
                    var inside=walker.transform.position;
                    if(inside.z<1.5f || Mathf.Abs(inside.y)>.1f) throw new InvalidOperationException("Up steps "+inside);
                    Debug.Log((step==6?"NaRoom QA EAVES":"NaRoom QA ARCH")+" PLAY PASS down porch "+porch+" and back through door "+inside);
                    SessionState.SetInt(PlayStep,2);
                    EditorApplication.isPlaying=false;
                }
                if (step==1 && EditorApplication.isPlaying && Time.frameCount>3)
                {
                    var walker=UnityEngine.Object.FindObjectOfType<NaRoomWalker>();
                    if (!walker || !walker.GetComponentInChildren<Camera>()) return;
                    Physics.SyncTransforms();
                    for (int i=0;i<105;i++) walker.Step(0,1,.02f);
                    Vector3 end=walker.transform.position;
                    if (end.x<6f || end.y<-.1f) throw new InvalidOperationException("Forward "+end);
                    for (int i=0;i<105;i++) walker.Step(0,-1,.02f);
                    if (walker.transform.position.x>3f) throw new InvalidOperationException("Return blocked");
                    Debug.Log("NaRoom QA Play Mode crossed "+end+" back "+walker.transform.position);
                    SessionState.SetInt(PlayStep,2);
                    EditorApplication.isPlaying=false;
                }
                if (step==2 && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    if (UnityEngine.Object.FindObjectOfType<NaRoomWalker>() || !SceneBuilder.Active())
                        throw new InvalidOperationException("Play session leaked");
                    SessionState.SetInt(PlayStep,0);
                    Debug.Log("NaRoom QA PLAY PASS returned to edit mode");
                    EditorApplication.Exit(0);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                SessionState.SetInt(PlayStep,0);
                EditorApplication.Exit(1);
            }
        }

        // Interactive launcher. Only switch scenes when the existing scene can be left safely.
        public static void Open()
        {
            EditorApplication.delayCall += () =>
            {
                if (System.IO.File.Exists(EavesDemo.Court)) { EavesDemo.OpenCourt(); return; }
                if (System.IO.File.Exists(ArchitectureDemo.House)) { ArchitectureDemo.OpenHouse(); return; }
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(System.IO.File.Exists(StudioExample.Path) ? StudioExample.Path :
                    System.IO.File.Exists("Assets/NaRoomStudio.unity")?"Assets/NaRoomStudio.unity":"Assets/NaRoomSample.unity");
                NaRoomWindow.ShowSample();
            };
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch only");
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var doc=SceneBuilder.New(new Layout());
            var view=EditorWindow.GetWindow<SceneView>();
            var window=EditorWindow.GetWindow<NaRoomWindow>();
            window.Frame(true);
            window.ChangeMode(Mode.Room);
            view.Focus();
            var world=Vector3.zero;
            var point=Vector2.zero;
            int callbacks=0;
            bool calibrating=false;
            Vector2 offset=default;
            void Observe(SceneView v)
            {
                if (view!=v) return;
                callbacks++;
                if(calibrating) offset=new Vector2(150,120)-Event.current.mousePosition;
                point=HandleUtility.WorldToGUIPoint(world)+offset;
            }
            SceneView.duringSceneGui+=Observe;
            try
            {
                void Send(EventType type,float x,float z)
                {
                    world=new Vector3(x,0,z);
                    calibrating=true;
                    view.SendEvent(new Event {type=EventType.MouseMove,mousePosition=new Vector2(150,120)});
                    calibrating=false;
                    if (callbacks==0) throw new InvalidOperationException("Scene view did not process IMGUI events");
                    var pos=point;
                    view.SendEvent(new Event {type=type,mousePosition=pos,button=0});
                }
                void Drag(float a,float b,float c,float d)
                {
                    Send(EventType.MouseDown,a,b);
                    Send(EventType.MouseDrag,c,d);
                    Send(EventType.MouseUp,c,d);
                }
                void Check(bool ok, string why)
                {
                    if (!ok) throw new InvalidOperationException(why+" events="+callbacks+" gui="+point+" rooms="+doc.plan.rooms.Count);
                }
                Drag(0,0,5,4);
                Check(doc.plan.rooms.Count==1,"Draw rectangle");
                window.ChangeMode(Mode.Room);
                Drag(5,0,8,4);
                Check(doc.plan.walls.Count(w=>w.Shared)==1,"Attach");
                window.ChangeMode(Mode.Door);
                Drag(5,2,5,2);
                Check(doc.plan.openings.Count==1,"Door");
                var first=doc.plan.openings.Single();
                SceneBuilder.Apply(doc,doc.plan.Door(first.wall,2000,first.width,2400,first.id),"自定义门高");
                NaRoomWindow.Open();
                window.ChangeMode(Mode.Door);
                view.Focus();
                Drag(5,2,5,2.3f);
                var slid=doc.plan.openings.Single();
                Check(slid.height==2400 && slid.offset==2300 && slid.id==first.id,"Keep 2.4m when dragging in door tool");
                Drag(5,2.6f,5,2.3f);
                Check(doc.plan.openings.Single().height==2400 && doc.plan.openings.Single().offset==2000,"Return custom door");
                Debug.Log("NaRoom HOME door height preserved on two mouse drags PASS");
                window.ChangeMode(Mode.Push);
                Drag(5,1,5.5f,1);
                Check(doc.plan.walls.Single(w=>w.Shared).line==5500,"Push");
                Send(EventType.MouseDown,5.5f,1);
                Send(EventType.MouseDrag,6,1);
                view.SendEvent(new Event {type=EventType.KeyDown,keyCode=KeyCode.Escape});
                Send(EventType.MouseUp,6,1);
                Check(doc.plan.walls.Single(w=>w.Shared).line==5500,"Esc");
                window.ChangeMode(Mode.Split);
                Drag(0,2,5.5f,2);
                Check(doc.plan.rooms.Count==2,"Reject crossing");
                Drag(0,1,5.5f,1);
                Check(doc.plan.rooms.Count==3 && doc.plan.openings.Count==1,"Split beside door");
                Debug.Log("NaRoom QA GUI PASS drag, attach, door, push, Esc, invalid/valid split. Events="+callbacks);
            }
            finally
            {
                SceneView.duringSceneGui-=Observe;
                window.Close();
            }
        }
    }
}
