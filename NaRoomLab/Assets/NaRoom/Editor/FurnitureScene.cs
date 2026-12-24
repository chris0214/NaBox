using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace NaRoom
{
    public static partial class SceneBuilder
    {
        // Furniture always follows fixtures in the ownership list. Meshes and
        // materials live in project assets so instances never copy the mesh.
        internal static GameObject SpawnDecor(GameObject parent,Furnishing item)
        {
            var card=FurnitureCard.Get(item.model);
            if(!card.mesh || card.materials==null || card.materials.Any(m=>!m))
                throw new LayoutError(card.title+" 缺少网格或材质，请恢复家具资源。");
            var go=new GameObject("家具 · "+card.title+" "+item.id);
            go.transform.SetParent(parent.transform,false);
            go.transform.localPosition=new Vector3(item.x,item.y,item.z)*.001f;
            go.transform.localScale=Vector3.one*(item.scale*.001f);
            go.transform.localRotation=Quaternion.Euler(0,item.yaw,0);
            go.AddComponent<MeshFilter>().sharedMesh=card.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials=card.materials;
            if(!item.noCollision)
            {
                var body=go.AddComponent<BoxCollider>();
                var bounds=card.mesh.bounds;
                body.center=bounds.center;body.size=bounds.size;
            }
            try { FurnitureStations.Attach(go,item,card.mesh.bounds); }
            catch { UnityEngine.Object.DestroyImmediate(go); throw; }
            return go;
        }
        internal static void UpdateDecor(NaRoomDocument doc,Layout next,string label,bool refreshSeats=false)
        {
            GuardScene();GuardOwnership(doc);
            if(!refreshSeats && doc!=Active() || !doc.output) throw new LayoutError("请先切换到图纸所在楼层。");
            var old=doc.plan.decor;
            int first=doc.owned.Count-old.Count;
            if(first<0 || doc.owned.Any(o=>!o)) throw new LayoutError("生成物缺失，请在侧栏重新生成模型。");
            var keep=doc.owned.Take(first).ToList();
            var previous=old.Select((f,i)=>(item:f,go:doc.owned[first+i])).ToDictionary(x=>x.item.id);
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            try
            {
                foreach(var item in next.decor)
                {
                    if(previous.TryGetValue(item.id,out var match) && item.Equals(match.item) &&
                        (!refreshSeats || FurnitureStations.Profile(item.model).count==0))
                    {keep.Add(match.go);previous.Remove(item.id);continue;}
                    var go=SpawnDecor(doc.output,item);
                    Undo.RegisterCreatedObjectUndo(go,label);keep.Add(go);
                }
                Undo.RegisterCompleteObjectUndo(doc,label);
                foreach(var pair in previous.Values) Undo.DestroyObjectImmediate(pair.go);
                doc.owned=keep;doc.plan=next;
                doc.stationParts=FurnitureStations.Inventory(keep,next.decor.Count);
                EditorUtility.SetDirty(doc);EditorSceneManager.MarkSceneDirty(doc.gameObject.scene);
                Undo.SetCurrentGroupName(label);Undo.CollapseUndoOperations(group);
            }
            catch { Undo.RevertAllDownToGroup(group);throw; }
        }
    }
}
