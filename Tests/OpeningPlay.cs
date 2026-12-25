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
            var single=Fixture.Make(FixtureKind.Door,1);single.interactive=true;single.craft=Craft.Classical;
            var p=new Layout().Add(0,0,20000,16000);
            var wall=p.walls.First(w=>!w.vertical && w.line==0);
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.transform.localScale=new Vector3(1.6f,.45f,.65f);
            var model=PrefabUtility.SaveAsPrefabAsset(o,AssetDatabase.GenerateUniqueAssetPath("Assets/Bench.prefab"));
            UnityEngine.Object.DestroyImmediate(o);
            var card=UserFurniture.Import(model,"TestBench",0,1,2,.45f);
            var items=FurnitureCard.All.Where(c=>!c.Group && c.kind==0 && !c.key.StartsWith("user_")).OrderBy(c=>c.key)
                .Concat(new[]{card}).Select((c,i)=>c.Pieces().First().Placed(2500+i%5*3600,0,4800+i/5*3500,15*(i%4),1000));
            var d=SceneBuilder.New(p.PlaceFrame(win,wall.id,1500,1600,1300,820)
                .PlaceFrame(door,wall.id,4500,1600,2300,0).PlaceFrame(single,wall.id,7600,1050,2200,0).Furnish(items));
            var round=new Layout().CircleRoom(30000,0,4000);
            var arcs=round.walls.Where(x=>x.bow!=0).ToArray();
            var glass=Fixture.Make(FixtureKind.Window,3);glass.interactive=true;
            var house=round.PlaceFrame(glass,arcs[0].id,arcs[0].Length/2,4200,2200,0)
                .PlaceFrame(single,arcs[2].id,arcs[2].Length/2,1000,2200,0);
            SceneBuilder.Place(new BuildingPlan{name="圆厅",floors=new[]{house},wall=new Material[1],
                baseMat=new Material[1]},Vector3.zero,0);
            if(SceneBuilder.UpgradeOpenings()!=5)throw new Exception("upgrade");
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
        static void Use(UdonBehaviour root,int side,bool both=false)
        {
            var leaf=root.transform.GetChild(0);
            var manager=new ClientSimInteractManager(Resources.FindObjectsOfTypeAll<ClientSimPlayer>().Where(p=>p.gameObject.scene.isLoaded).Select(p=>p.GetTrackingProvider()).First(t=>t!=null),null);
            var centre=leaf.GetComponent<Collider>().bounds.center;
            var normal=leaf.GetComponent<MeshCollider>()?Vector3.ProjectOnPlane(centre-root.transform.position,Vector3.up).normalized*side:
                leaf.forward*side;
            if(!Physics.Raycast(centre+normal*.85f,-normal,out var hit,1.5f,~0,QueryTriggerInteraction.Collide)
                || hit.transform!=leaf)throw new Exception(root.name+" blocked "+hit.transform);
            var walker=UnityEngine.Object.FindObjectOfType<NaRoomWalker>();
            if(!walker)
            {
                walker=new GameObject("试走测试").AddComponent<NaRoomWalker>();
                walker.Setup(new Layout(),new Room{x0=12000,x1=14000,z0=2000,z1=3000});
            }
            var prompt=walker.GetComponentInChildren<NaBoxPrompt>();
            if(!prompt || prompt.Pick(new Ray(centre+normal*.85f,-normal))!=root)
                throw new Exception("walk prompt "+root.name);
            var obj=hit.collider.gameObject;
            var target=manager.GetFirstInteractable(obj,hit.distance);
            if(target==null || target.GetInteractText()!=root.name || !target.CanInteract() ||
                manager.GetFirstInteractable(obj,20)!=null)throw new Exception("prompt "+root.name+" "+target?.GetInteractText());
            Debug.Log("VR5 hit "+root.transform.position+" "+target.GetInteractText()+" distance "+hit.distance);
            if(both)Use(root,-side);
            else if(manager.Interact(obj,hit.distance).Count!=1)throw new Exception("interact count");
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
                    var curved=actions.Where(x=>x.name.StartsWith("开关") && x.transform.position.x>25).ToArray();
                    if(curved.Length!=2)throw new Exception("missing curved openings");
                    foreach(var item in curved)
                    {
                        float arc=Mathf.Abs(Mathf.DeltaAngle(0,item.transform.GetChild(0).localEulerAngles.y));
                        if(step==1?arc<10:arc>.01f)throw new Exception("arc pose "+arc);
                    }
                    actions=actions.Except(curved).ToArray();
                    var door=actions.Single(x=>x.gameObject.name=="开关门" && x.transform.childCount==2);
                    var single=actions.Single(x=>x.gameObject.name=="开关门" && x.transform.childCount==1);
                    if(Mathf.Abs(Mathf.DeltaAngle(step==1?-90:0,single.transform.GetChild(0).localEulerAngles.y))>.02f)
                        throw new Exception("single door angle");
                    var win=actions.Single(x=>x.gameObject.name=="开关窗");
                    float a=door.transform.GetChild(0).localEulerAngles.y;
                    float x0=win.transform.GetChild(0).localPosition.x;
                    Debug.Log("VQA ClientSim state "+step+" door "+a+" window "+x0);
                    if(Mathf.Abs(Mathf.DeltaAngle(step==1?-90:0,a))>.02f ||
                        Mathf.Abs(x0+(step==1?1.49f:.745f))>.002f)throw new Exception("unexpected pose");
                    if(step<2)
                    {
                        Physics.SyncTransforms();
                        foreach(var item in curved)Use(item,1,step==0);
                        Use(single,-1,step==0);Use(door,-1,step==0);Use(win,1,step==0);
                        stamp=Time.time;step++;return;
                    }
                    step++;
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
                    if(++seatIndex==active.Length){End(true,"ClientSim prompts, single and double doors, sliding window, curved door and glass, 22 standard and 2 imported seats, sit and exit");return;}
                    seatStep=0;
                }
            }
            catch(Exception e){End(false,e.ToString());}
        }
    }
}
#endif
