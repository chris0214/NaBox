// Copy into Assets/Editor of an isolated NaRoomLab with Worlds SDK installed.
#if UDONSHARP
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System;
using System.Linq;
using VRC.SDKBase;
using VRC.SDK3.ClientSim;
using VRC.Udon;
namespace NaRoom
{
    [InitializeOnLoad]
    public static class OpeningPlay
    {
        const string Key="NaBox.QA.SDK";
        static int step,seatIndex,seatStep,frame;
        static float stamp;
        static ClientSimStationHelper[] active;
        static OpeningPlay(){if(Application.isBatchMode)EditorApplication.update+=Tick;}
        public static void Run()
        {
            if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"))
                throw new Exception("isolated batch lab only");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var door=Fixture.Make(FixtureKind.Door,2);door.craft=Craft.Jiangnan;door.interactive=true;
            var win=Fixture.Make(FixtureKind.Window,1);win.interactive=true;win.sliding=true;win.localOnly=true;
            var p=new Layout().Add(0,0,20000,16000);
            var wall=p.walls.First(w=>!w.vertical && w.line==0);
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.transform.localScale=new Vector3(1.6f,.45f,.65f);
            var model=PrefabUtility.SaveAsPrefabAsset(o,AssetDatabase.GenerateUniqueAssetPath("Assets/Bench.prefab"));
            UnityEngine.Object.DestroyImmediate(o);
            var card=UserFurniture.Import(model,"TestBench",0,1,2,.45f);
            var items=FurnitureCard.All.Where(c=>!c.Group && c.kind==0 && !c.key.StartsWith("user_")).OrderBy(c=>c.key)
                .Concat(new[]{card}).Select((c,i)=>c.Pieces().First().Placed(2500+i%5*3600,0,4800+i/5*3500,15*(i%4),1000));
            var d=SceneBuilder.New(p.PlaceFrame(win,wall.id,1500,1600,1300,820)
                .PlaceFrame(door,wall.id,4500,1600,2300,0).Furnish(items));
            var world=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCWorld.prefab"));
            world.transform.position=new Vector3(4,.03f,2);
            Debug.Log("VQA Ready "+d.stationParts.OfType<BoxCollider>().Count()+" seats");
            SessionState.SetFloat(Key,(float)EditorApplication.timeSinceStartup+105);
            EditorApplication.isPlaying=true;
        }
        static void End(bool ok,string msg)
        {
            Debug.Log("VQA SDK "+(ok?"PASS ":"FAIL ")+msg);
            SessionState.EraseFloat(Key);
            EditorApplication.isPlaying=false;
            EditorApplication.Exit(ok?0:1);
        }
        static void Tick()
        {
            float until=SessionState.GetFloat(Key,0);
            if(until==0)return;
            if(EditorApplication.timeSinceStartup>until){End(false,"timeout "+step+" "+seatIndex);return;}
            if(!EditorApplication.isPlaying || Time.frameCount<frame || Time.time<3 || Networking.LocalPlayer==null)return;
            try
            {
                if(step<3)
                {
                    if(Time.time-stamp<1)return;
                    var actions=UnityEngine.Object.FindObjectsOfType<UdonBehaviour>();
                    var door=actions.Single(x=>x.gameObject.name=="开关门");
                    var win=actions.Single(x=>x.gameObject.name=="开关窗");
                    float a=door.transform.GetChild(0).localEulerAngles.y;
                    float x0=win.transform.GetChild(0).localPosition.x;
                    Debug.Log("VQA ClientSim state "+step+" door "+a+" window "+x0);
                    if(Mathf.Abs(Mathf.DeltaAngle(step==1?-90:0,a))>.02f ||
                        Mathf.Abs(x0+(step==1?1.49f:.745f))>.002f)throw new Exception("unexpected pose");
                    if(step++<2){stamp=Time.time;door.Interact();win.Interact();return;}
                    active=UnityEngine.Object.FindObjectsOfType<VRCStation>().Select(x=>x.GetComponent<ClientSimStationHelper>()).Where(h=>h!=null).ToArray();
                    if(active.Length!=24)throw new Exception("count "+active.Length);
                }
                var seat=active[seatIndex];
                frame=Time.frameCount+8;
                if(seatStep==0){seat.GetComponent<UdonBehaviour>().Interact();seatStep=1;}
                else if(seatStep==1)
                {
                    if(!seat.IsOccupied() || seat.GetCurrentSittingPlayer()!=Networking.LocalPlayer)throw new Exception("sit "+seatIndex);
                    seat.GetStation().ExitStation(Networking.LocalPlayer);seatStep=2;
                }
                else
                {
                    if(seat.IsOccupied() || Vector3.Distance(Networking.LocalPlayer.GetPosition(),seat.ExitLocation().position)>.28f)
                        throw new Exception("exit "+seatIndex);
                    if(++seatIndex==active.Length){End(true,"Udon open and close, 22 standard and 2 imported seats, sit and exit");return;}
                    seatStep=0;
                }
            }
            catch(Exception e){End(false,e.ToString());}
        }
    }
}
#endif
