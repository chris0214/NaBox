using System;
using System.Reflection;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace NaRoom
{
    public static partial class Journey04
    {
        public static void Sites()
        {
            Begin();
            var before=JsonUtility.ToJson(d.plan);
            foreach(var item in ((ValueTuple<string,string>[])typeof(NaRoomWindow).GetField("Homes",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)))
            {
                var read=BuildingPlan.Read(NaRoomWindow.SamplePath(item.Item2),item.Item1);
                Check(read.floors.Length>=1 && read.floors[0].rooms.Count>0,"template "+item.Item2);
                Debug.Log("VQA READ "+item.Item2);
            }
            var outer=d.output;
            var scene=d.gameObject.scene;
            var local=SceneManager.sceneCount;
            var custom=new GameObject("Existing map");
            string path=NaRoomWindow.SamplePath("NaRoomTimberDuplex");
            Call("PlaceTemplate",path,"原木复式");
            Check(Get("inserting")!=null,"load "+Get("error"));
            view.LookAt(new Vector3(19,0,6),Quaternion.Euler(90,0,0),17,true,true);
            Shot("PlacePreview");
            Click(new Vector3(22,0,6));
            var home=SceneBuilder.Active();
            Check(home && home!=d && home.above && home.above.below==home,"place two floors");
            Check(SceneBuilder.Buildings().Length==2 && SceneManager.sceneCount==local && scene==SceneManager.GetActiveScene(),"untouched scene");
            Check(UnityEngine.Object.FindObjectsOfType<Camera>().Length==1 && custom,"foreign objects");
            Undo.PerformUndo();Check(SceneBuilder.Buildings().Length==1 && custom && outer,"undo insert");
            Undo.PerformRedo();home=SceneBuilder.Buildings().Single(x=>x!=d);
            Check(home.above && home.above.output,"redo insert");
            w.SwitchLevel(home.above);
            var pos=new Vector3(21,.5f,4);
            SceneBuilder.MoveHouse(home.above,pos,37);
            Check(home.siteYaw==37 && home.above.siteYaw==37 && home.above.output.transform.position==home.above.Offset,"move both levels");
            Undo.PerformUndo();Check(home.siteYaw==0 && home.above.siteYaw==0,"undo move");
            Undo.PerformRedo();
            Check(home.siteYaw==37 && home.above.siteYaw==37,"redo move");
            w.SwitchLevel(home);
            w.TurnView(view,false,true);w.TurnView(view,true,true);
            Check(Quaternion.Angle(view.rotation,home.Turn*Quaternion.Euler(90,0,0))<.1f,"plan lost building axes");
            w.ChangeMode(NaRoomWindow.Mode.Finish);Set("finishPart",0);Set("finishChoice",1);
            var r=home.plan.Floors.First();
            var point=home.Pose.MultiplyPoint3x4(new Vector3((r.x0+r.x1)*.0005f,0,(r.z0+r.z1)*.0005f));
            Shot("SiteTop");Click(point);
            Check(home.plan.FinishAt(Part.Floor,r.id).material=="Walnut","rotated click "+Get("error"));
            Check(before==JsonUtility.ToJson(d.plan) && outer==d.output,"edited neighbour");
            Call("ExteriorView");view.LookAt(new Vector3(13,1,4),Quaternion.Euler(38,-16,0),16,false,true);
            FurnitureDemo.Photo(Camera.main,"Warmup02");
            Shot("TwoHomes");
            string saved=AssetDatabase.GenerateUniqueAssetPath("Assets/Site04.unity");
            Check(w.SaveDesign(()=>saved),"save site");
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            Check(w.OpenDesign(saved),"reload");
            var second=SceneBuilder.Buildings().Single(x=>x.above);
            Check(second.siteYaw==37 && Vector3.Distance(second.Pose.MultiplyPoint3x4(BuildingPlan.Center(second.plan)),pos)<.001f,"reload placement");
            w.SwitchLevel(second.above);
            SceneBuilder.Apply(second.above,second.above.plan,"test rebuild");
            Check(second.above.output.transform.rotation==second.Turn,"pose after rebuild");
            Check(SceneBuilder.Buildings().Length==2,"count");
            w.Close();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            NaRoomWindow.OpenStudio();w=EditorWindow.GetWindow<NaRoomWindow>();
            Check(!SceneBuilder.Active(),"expected empty scene");
            Call("PlaceTemplate",path,"复式");
            view.LookAt(new Vector3(0,0,0),Quaternion.Euler(90,0,0),17,true,true);
            Shot("EmptyPreview");Click(Vector3.zero);
            Check(SceneBuilder.Active() && SceneBuilder.Active().above && string.IsNullOrEmpty((string)Get("error")),"insert first "+Get("error"));
            Call("PlaceTemplate",null,"新建筑");
            view.LookAt(new Vector3(0,0,0),Quaternion.Euler(90,0,0),17,true,true);
            Shot("SingleRoomPreview");Click(new Vector3(13,0,4));
            Check(SceneBuilder.Buildings().Length==2 && SceneBuilder.Active().plan.rooms.Count==1,"starter");
            Undo.PerformUndo();Check(SceneBuilder.Buildings().Length==1,"undo starter");
            Debug.Log("VQA PASS placement, selection, rotated paint, two floors, undo, redo, save, reload, rebuild");
        }
    }
}