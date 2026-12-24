// Install under Assets/Editor only in the separate SDK test lab.
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.ClientSim;
using VRC.Udon;

namespace NaRoom
{
    [InitializeOnLoad]
    public static class StationPlay
    {
        const string Key="NaRoom.StationPlay";
        static int step,index,frame;
        static ClientSimStationHelper[] helpers;
        static StationPlay()
        {
            if(Application.isBatchMode) EditorApplication.update+=Tick;
        }
        public static void TestPlay()
        {
            CraftMaterials.RequireLab();
            var items=FurnitureCard.All.Where(c=>!c.Group && c.kind==0).OrderBy(c=>c.key)
                .Select((c,i)=>c.Pieces().First().Placed(2500+i%5*3600,0,3000+i/5*3500,15*(i%4),1000));
            EavesDemo.Create(new Layout().Add(0,0,20000,13000).Furnish(items));
            var world=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCWorld.prefab"));
            world.transform.position=new Vector3(3,.03f,2);
            SessionState.SetFloat(Key,(float)EditorApplication.timeSinceStartup+80);
            EditorApplication.isPlaying=true;
        }
        static void End(bool ok,string message)
        {
            SessionState.EraseFloat(Key);
            Debug.Log("NaRoom SIT ClientSim "+(ok?"PASS ":"FAIL ")+message);
            EditorApplication.isPlaying=false;
            EditorApplication.Exit(ok?0:1);
        }
        static void Tick()
        {
            float until=SessionState.GetFloat(Key,0);
            if(until==0)return;
            if(EditorApplication.timeSinceStartup>until){End(false,"Timeout at "+index+"/"+step);return;}
            if(!EditorApplication.isPlaying || Time.frameCount<frame || Time.time<3f)return;
            try
            {
                if(Networking.LocalPlayer==null)return;
                if(helpers==null)
                {
                    var stations=UnityEngine.Object.FindObjectsOfType<VRCStation>();
                    helpers=stations.Select(s=>s.GetComponent<ClientSimStationHelper>()).Where(h=>h!=null).ToArray();
                    Debug.Log("NaRoom SIT found "+stations.Length+" stations, "+helpers.Length+" active helpers, "+
                        Resources.FindObjectsOfTypeAll<ClientSimStationHelper>().Length+" total helpers.");
                    if(helpers.Length!=22){End(false,"Expected 22 stations, found "+helpers.Length);return;}
                }
                var h=helpers[index];
                frame=Time.frameCount+8;
                if(step==0)
                {
                    h.GetComponent<UdonBehaviour>().Interact();
                    step=1;
                }
                else if(step==1)
                {
                    if(!h.IsOccupied() || h.GetCurrentSittingPlayer()!=Networking.LocalPlayer)
                    {End(false,"Udon interaction failed on seat "+index);return;}
                    h.GetStation().ExitStation(Networking.LocalPlayer);
                    step=2;
                }
                else
                {
                    if(h.IsOccupied() || Vector3.Distance(Networking.LocalPlayer.GetPosition(),h.ExitLocation().position)>.28f)
                    {End(false,"exit "+index+" "+Networking.LocalPlayer.GetPosition()+" vs "+h.ExitLocation().position);return;}
                    if(++index==helpers.Length){End(true,"22 seats via Udon Interact, sit and exit");return;}
                    step=0;
                }
            }
            catch(Exception e){End(false,e.ToString());}
        }
    }
}
