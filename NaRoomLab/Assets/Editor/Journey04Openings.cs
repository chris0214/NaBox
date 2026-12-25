using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static partial class Journey04
    {
#if !UDONSHARP
        const string RunKey="NaBox.QA04.Running";
        public static void Openings()
        {
            Begin();
            var wall=d.plan.walls.First(x=>!x.vertical && x.line==0 && x.a==0);
            var window=Fixture.Make(FixtureKind.Window,1);
            window.interactive=window.sliding=true;window.localOnly=true;
            var door=Fixture.Make(FixtureKind.Door,2);door.craft=Craft.Jiangnan;
            var p=d.plan.PlaceFrame(window,wall.id,1500,1600,1300,820)
                .PlaceFrame(door,wall.id,4400,1600,2300,0);
            SceneBuilder.Apply(d,p,"放置");
            door=p.fixtures.Single(x=>x.kind==FixtureKind.Door);
            Check(d.openingParts.OfType<NaBoxOpening>().Count()==1,"old door changed");
            w.ChangeMode(NaRoomWindow.Mode.Smart);
            Call("FocusPart",door.id);
            door.interactive=true;door.swingDegrees=85;
            Call("RevisePart",door);
            Check(d.openingParts.OfType<NaBoxOpening>().Count()==2,"enable "+Get("error"));
            Undo.PerformUndo();Check(d.openingParts.OfType<NaBoxOpening>().Count()==1,"undo");
            Undo.PerformRedo();Check(d.openingParts.OfType<NaBoxOpening>().Count()==2,"redo");
            var foreign=new GameObject("Do not delete");
            foreign.transform.SetParent(d.openingParts.OfType<NaBoxOpening>().First().first,false);
            bool denied=false;
            try {SceneBuilder.Apply(d,d.plan,"guard");} catch(LayoutError){denied=true;}
            Check(denied && foreign,"unsafe rebuild");
            UnityEngine.Object.DestroyImmediate(foreign);
            SceneBuilder.Apply(d,d.plan,"rebuild");
            w.ChangeMode(NaRoomWindow.Mode.Smart);
            Call("ExteriorView");
            view.LookAt(new Vector3(3,1.45f,0),Quaternion.Euler(7,6,0),3.7f,false,true);
            w.Close();
            Selection.activeObject=null;
            FurnitureDemo.Photo(Camera.main,"WarmLeaf");
            Shot("DoorClosed");
            Check(EditorSceneManager.SaveScene(d.gameObject.scene,AssetDatabase.GenerateUniqueAssetPath("Assets/Opening04.unity")),"save");
            SessionState.SetInt(RunKey,1);
            ResumeOpeningTest();
            EditorApplication.isPlaying=true;
        }

        [InitializeOnLoadMethod]
        static void ResumeOpeningTest()
        {
            if(SessionState.GetInt(RunKey,0)==0 || !Application.isBatchMode)return;
            EditorApplication.update-=Tick;
            EditorApplication.update+=Tick;
        }
        static float start;
        static void Tick()
        {
            if(!EditorApplication.isPlaying || !Application.isPlaying || Time.time<.25f)return;
            try
            {
                int state=SessionState.GetInt(RunKey,0);
                if(state>1 && Time.time-start<.82f)return;
                var xs=UnityEngine.Object.FindObjectsOfType<NaBoxOpening>();
                var door=xs.Single(x=>x.angle!=0);
                var win=xs.Single(x=>x.travel>0);
                Check(door.second && win.second && door.shared && !win.shared,"play load");
                Physics.SyncTransforms();
                var pos=door.transform.position+Vector3.up*1.25f-Vector3.forward+Vector3.right*.25f;
                bool blocked=Physics.Raycast(pos,Vector3.forward,2,~0,QueryTriggerInteraction.Ignore);
                Check(blocked==(state!=2),"passage state "+state);
                var rotation=Quaternion.Euler(0,state==2?-85:0,0);
                Check(Quaternion.Angle(door.first.localRotation,rotation)<.05f &&
                    Quaternion.Angle(door.second.localRotation,Quaternion.Inverse(rotation))<.05f,"hinges");
                float slide=state==2?win.travel:0;
                Check(Mathf.Abs(win.first.localPosition.x-win.restA.x+slide)<.001f &&
                    Mathf.Abs(win.second.localPosition.x-win.restB.x-slide)<.001f,"sliding");
                Debug.Log("VQA PLAY step "+state+" blocked "+blocked+" yaw "+door.first.localEulerAngles.y+" slide "+slide);
                if(state==2 || state==3)
                {
                    view=EditorWindow.GetWindow<SceneView>();
                    view.LookAt(new Vector3(3,1.45f,0),Quaternion.Euler(7,6,0),3.7f,false,true);
                    Shot(state==2?"DoorOpen":"DoorShut");
                }
                if(state==3)
                {
                    Debug.Log("VQA PASS Play Mode hinged door, sliding window, physical clearance, close");
                    EndOpeningTest(0);return;
                }
                var prompt=Camera.main.GetComponent<NaBoxPrompt>();
                Check(prompt,"one camera prompt");
                foreach(var x in xs)
                {
                    var leaf=x.first;
                    var point=leaf.GetComponent<Collider>().bounds.center;
                    var direction=leaf.forward*(x.isWindow?-1:1);
                    var hit=prompt.Pick(new Ray(point-direction*.7f,direction));
                    Check(hit==x,"aim at "+x.name+" "+state);
                    hit.Interact();
                }
                start=Time.time;
                SessionState.SetInt(RunKey,state+1);
            }
            catch(Exception e){Debug.LogException(e);EndOpeningTest(1);}
        }
        static void EndOpeningTest(int status)
        {
            EditorApplication.update-=Tick;
            SessionState.EraseInt(RunKey);
            EditorApplication.Exit(status);
        }
#endif
    }
}
