using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Linq;
using System;
using System.IO;

namespace NaRoom
{
    public static class StationCheck
    {
        static void Assert(bool ok,string msg)
        {
            if(!ok) throw new Exception("NaRoom chair: "+msg);
        }
        static void Verify(NaRoomDocument d,int count)
        {
            var seats=d.stationParts.OfType<BoxCollider>().ToArray();
            Assert(seats.Length==count,"seat count "+seats.Length+"/"+count);
            foreach(var h in seats)
            {
                var root=h.transform;
                var scripts=h.GetComponents<MonoBehaviour>();
                var station=new SerializedObject(scripts.Single(c=>c.GetType().Name=="VRCStation"));
                var udon=new SerializedObject(scripts.Single(c=>c.GetType().FullName=="VRC.Udon.UdonBehaviour"));
                var seat=root.Find("Seat");var exit=root.Find("Exit");
                Assert(station.FindProperty("stationEnterPlayerLocation").objectReferenceValue==seat &&
                    station.FindProperty("stationExitPlayerLocation").objectReferenceValue==exit &&
                    station.FindProperty("seated").boolValue && !station.FindProperty("disableStationExit").boolValue,"station links");
                Assert(udon.FindProperty("serializedProgramAsset").objectReferenceValue &&
                    udon.FindProperty("programSource").objectReferenceValue.name=="StationGraph" &&
                    udon.FindProperty("interactText").stringValue=="坐下","missing Udon");
                Assert(h.isTrigger && root.childCount==2 && !h.GetComponentInChildren<Renderer>(),"trigger or duplicate mesh");
                Assert(Vector3.Dot(seat.forward,root.parent.forward)<-.999f &&
                    Mathf.Abs(exit.position.y-root.parent.position.y-.025f)<.003f,"pose");
            }
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            Assert(FurnitureStations.Available,"Worlds SDK");
            EditorSceneManager.OpenScene("Assets/NaRoomFurniture.unity");
            SceneBuilder.RefreshStations();
            var old=SceneBuilder.Active();
            int count=old.plan.decor.Sum(f=>FurnitureStations.Profile(f.model).count);
            Verify(old,count);SceneBuilder.RefreshStations();Verify(old,count);
            Debug.Log("NaRoom SIT migrate existing showroom PASS "+count);
            var singles=FurnitureCard.All.Where(c=>!c.Group && c.kind==0).OrderBy(c=>c.key).ToArray();
            var items=singles.Select((c,i)=>c.Pieces().First().Placed(2200+3500*(i%5),0,2200+3200*(i/5),i*27,950)).ToArray();
            var doc=EavesDemo.Create(new Layout().Add(0,0,19000,12000).Furnish(items));
            count=items.Sum(f=>FurnitureStations.Profile(f.model).count);
            Assert(items.Length==13 && count==22,"profile catalog "+count);
            Verify(doc,count);
            var first=doc.plan.decor.First(f=>f.model=="sofa_03");first.noSeat=true;
            SceneBuilder.UpdateDecor(doc,doc.plan.Furnish(new[]{first},true),"toggle");
            Verify(doc,count-3);
            Undo.FlushUndoRecordObjects();Undo.PerformUndo();Verify(doc,count);
            Undo.PerformRedo();Verify(doc,count-3);
            first.noSeat=false;first.yaw=90;first.x+=100;
            SceneBuilder.UpdateDecor(doc,doc.plan.Furnish(new[]{first},true),"move");Verify(doc,count);
            SceneBuilder.Apply(doc,doc.plan,"rebuild");Verify(doc,count);
            string path=AssetDatabase.GenerateUniqueAssetPath("Assets/QAChair.unity");
            try
            {
                Assert(EditorSceneManager.SaveScene(doc.gameObject.scene,path),"save");
                EditorSceneManager.OpenScene(path);
                doc=SceneBuilder.Active();Verify(doc,count);
                var user=new GameObject("manual addition");
                user.transform.SetParent(doc.stationParts.OfType<BoxCollider>().First().transform.Find("Seat"));
                bool protectedChange=false;
                try{ SceneBuilder.Apply(doc,doc.plan,"guard"); }catch(LayoutError){protectedChange=true;}
                Assert(protectedChange && user,"guard manual change");
                Debug.Log("NaRoom SIT stations PASS "+items.Length+" models "+count+" seats; Udon, exit, toggle, undo redo, move, rebuild, reload, guard");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(File.Exists(path)) AssetDatabase.DeleteAsset(path);
            }
        }
    }
}
