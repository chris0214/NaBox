using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    // Use the installed Worlds SDK's working Udon program. No runtime dependency
    // on NaRoom, no copy of the SDK in the distributed furniture library.
    internal static class FurnitureStations
    {
        const string Chair="Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCChair/VRCChair3.prefab";
        static GameObject prefab;
        static bool checkedPrefab;
        [InitializeOnLoadMethod] static void Watch()
        {
            EditorApplication.projectChanged-=Reset;
            EditorApplication.projectChanged+=Reset;
        }
        static void Reset(){checkedPrefab=false;prefab=null;}
        internal static bool Available
        {
            get
            {
                if(!checkedPrefab)
                {
                    prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Chair);
                    checkedPrefab=true;
                }
                return prefab;
            }
        }
        // Local cushion centres measured on the imported meshes, facing -Z.
        internal static (int count,float spacing,float height,float z) Profile(string model)
        {
            if(model!=null && model.StartsWith("user_",System.StringComparison.Ordinal))
            {
                var item=FurnitureCard.Get(model);
                if(!item.mesh || item.seatCount<1 || item.seatCount>4)return default;
                return (item.seatCount,item.mesh.bounds.size.x/item.seatCount,item.seatHeight,0f);
            }
            switch(model)
            {
                case "Sofa_01": return (2,.68f,.38f,-.065f);
                case "sofa_02": return (2,.72f,.41f,-.092f);
                case "sofa_03": return (3,.65f,.48f,-.135f);
                case "painted_wooden_sofa": return (2,.79f,.46f,-.06f);
                case "mid_century_lounge_chair": return (1,.62f,.46f,-.11f);
                case "sofa": return (2,.85f,.46f,-.14f);
                case "chinese_sofa": return (3,.64f,.42f,-.08f);
                case "painted_wooden_bench": return (2,.52f,.45f,0);
                case "chinese_armchair": return (1,.54f,.50f,0);
                case "modern_arm_chair_01": return (1,.66f,.55f,-.1f);
                case "chinese_stool": return (1,.42f,.46f,0);
                case "zaisu": return (1,.46f,.16f,-.05f);
                case "zabuton": return (1,.50f,.13f,0);
                default:return default;
            }
        }

        internal static void Attach(GameObject go,Furnishing f,Bounds bounds)
        {
            var seat=Profile(f.model);
            if(f.noSeat || seat.count==0 || !Available) return;
            var body=go.GetComponent<BoxCollider>();
            if(body)
            {
                // Do not let a full-height invisible box intercept the user's ray.
                var size=body.size;size.y=seat.height;body.size=size;body.center=Vector3.up*(seat.height*.5f);
            }
            for(int i=0;i<seat.count;i++)
            {
                var obj=Object.Instantiate(prefab,go.transform,false);
                obj.name="NaRoom · 座位 "+(i+1);
                var tr=obj.transform;
                var entry=tr.Find("Seat");var exit=tr.Find("Exit");
                var hit=obj.GetComponent<BoxCollider>();
                var scripts=obj.GetComponents<MonoBehaviour>();
                var station=scripts.FirstOrDefault(c=>c && c.GetType().Name=="VRCStation");
                var udon=scripts.FirstOrDefault(c=>c && c.GetType().FullName=="VRC.Udon.UdonBehaviour");
                if(!entry || !exit || !station || !udon || !hit || scripts.Any(c=>!c))
                    throw new LayoutError("请检查 Worlds SDK 的 VRCChair3 和 StationGraph 是否完整。");
                var data=new SerializedObject(udon);
                // VRCChair3 can point at an old compiled GUID. Resolve the
                // program published by this project's StationGraph instead.
                var graph=data.FindProperty("programSource")?.objectReferenceValue;
                var program=data.FindProperty("serializedProgramAsset");
                if(!graph || program==null) throw new LayoutError("VRCChair3 未关联 StationGraph。");
                var compiled=new SerializedObject(graph).FindProperty("serializedUdonProgramAsset")?.objectReferenceValue;
                if(compiled) program.objectReferenceValue=compiled;
                if(!program.objectReferenceValue) throw new LayoutError("请等待 Worlds SDK 编译 StationGraph 后再更新座位。");
                var prompt=data.FindProperty("interactText");
                if(prompt!=null) prompt.stringValue="坐下";
                data.ApplyModifiedPropertiesWithoutUndo();
                foreach(var mesh in obj.GetComponentsInChildren<MeshRenderer>(true))
                    if(mesh.transform!=tr) Object.DestroyImmediate(mesh.gameObject);
                tr.localScale=Vector3.one;
                tr.localRotation=Quaternion.Euler(0,180,0);
                tr.localPosition=new Vector3((i-(seat.count-1)*.5f)*seat.spacing,seat.height,seat.z);
                entry.localPosition=Vector3.zero;entry.localRotation=Quaternion.identity;
                exit.localPosition=new Vector3(0,-seat.height+.025f,bounds.extents.z+seat.z+.43f/(f.scale*.001f));
                exit.localRotation=Quaternion.identity;
                hit.isTrigger=true;
                float depth=bounds.extents.z+seat.z+.045f;
                hit.center=new Vector3(0,.13f,depth*.36f);
                hit.size=new Vector3(seat.spacing*.95f,.42f,depth*1.28f);
            }
        }

        // Keep an exact inventory. Rebuild must still reject user-added children
        // or components, including those tucked under seat entry/exit transforms.
        internal static List<Component> Inventory(List<GameObject> all,int count)
        {
            var result=new List<Component>();
            for(int i=all.Count-count;i<all.Count;i++)
                foreach(Transform child in all[i].transform)
                    result.AddRange(child.GetComponentsInChildren<Component>(true));
            return result;
        }
        internal static HashSet<Transform> Owned(NaRoomDocument doc)
        {
            var stations=new HashSet<Transform>();
            if(doc.stationParts==null || doc.stationParts.Count==0) return stations;
            var known=new HashSet<Component>(doc.stationParts);
            if(known.Any(c=>!c)) throw new LayoutError("座椅组件已丢失，请还原组件或检查 Worlds SDK。");
            var furniture=new HashSet<GameObject>(doc.owned.Skip(doc.owned.Count-doc.plan.decor.Count));
            int found=0;
            foreach(var t in known.OfType<Transform>())
            {
                if(!t.parent || !furniture.Contains(t.parent.gameObject)) continue;
                var children=t.GetComponentsInChildren<Component>(true);
                if(children.Any(c=>!c || !known.Contains(c))) throw new LayoutError("座位下有手动物件或组件，请先移出。");
                found+=children.Length;stations.Add(t);
            }
            if(found!=known.Count) throw new LayoutError("座椅层级已更改，请先还原。");
            return stations;
        }
    }

    public static partial class SceneBuilder
    {
        [MenuItem("工具/NaRoom/VRChat/更新本场景座位")]
        public static void RefreshStations()
        {
            if(!FurnitureStations.Available)
            {
                Debug.LogWarning("请在安装了 VRChat Worlds SDK 的工程中运行。当前场景没有改动。");
                return;
            }
            GuardScene();
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var docs=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NaRoomDocument>(true))
                .Where(d=>d.output && d.plan.decor.Any(f=>FurnitureStations.Profile(f.model).count!=0)).ToArray();
            foreach(var doc in docs) GuardOwnership(doc);
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            try
            {
                foreach(var doc in docs) UpdateDecor(doc,doc.plan,"更新 VRChat 座位",true);
                Undo.CollapseUndoOperations(group);
                Debug.Log("NaRoom · 已生成 "+docs.Sum(d=>d.stationParts.OfType<BoxCollider>().Count())+" 个 VRChat 座位。");
            }
            catch {Undo.RevertAllDownToGroup(group);throw;}
        }
    }
}
