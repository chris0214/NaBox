using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    // Store only a static mesh snapshot. Neither scene objects nor prefab scripts
    // are instantiated, and materials remain references to the user's project.
    internal static class UserFurniture
    {
        internal static int Category(string name)
        {
            string s=name.ToLowerInvariant();
            string[] words={"chair|bench|couch|sofa|stool|椅|凳|沙发","table|desk|桌|茶几|案几","cabinet|drawer|shelf|shelves|wardrobe|柜|架",
                "lamp|vase|light|灯|花瓶|摆件","screen|rug|carpet|mat_|屏风|地垫|地毯","bed|futon|床"};
            for(int i=0;i<words.Length;i++)if(words[i].Split('|').Any(w=>s.Contains(w)))return i;
            return 3;
        }
        internal static FurnitureCard Import(GameObject source,string title,int kind,float scale,int seats=0,float seatHeight=.45f)
        {
            if(!source || !AssetDatabase.Contains(source) || source.transform.parent)
                throw new LayoutError("从 Project 拖入预制体或模型的根节点。");
            if(string.IsNullOrWhiteSpace(title) || kind<0 || kind>5 || !SceneBuilder.Finite(scale) || scale<=0)
                throw new LayoutError("请填写名称、分类和正数比例。");
            if(source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length!=0)
                throw new LayoutError("含有骨骼网格，请先准备静态模型。");
            if(seats<0 || seats>4 || seats>0 && (kind!=0 || !SceneBuilder.Finite(seatHeight) || seatHeight<.1f || seatHeight>1.5f))
                throw new LayoutError("请设置 1 到 4 个座位，坐高在 0.1 到 1.5 米之间。");
            var parts=new List<CombineInstance>();
            var materials=new List<Material>();
            var lower=new HashSet<Renderer>();
            foreach(var group in source.GetComponentsInChildren<LODGroup>(true))
                foreach(var lod in group.GetLODs().Skip(1))foreach(var renderer in lod.renderers)lower.Add(renderer);
            var matrix=Matrix4x4.Scale(Vector3.one*scale)*Matrix4x4.Translate(-source.transform.position);
            foreach(var filter in source.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;
                var renderer=filter.GetComponent<MeshRenderer>();
                if(!renderer || !renderer.enabled || lower.Contains(renderer))continue;
                var node=filter.transform;
                while(node!=source.transform && node.gameObject.activeSelf)node=node.parent;
                if(node!=source.transform)continue;
                if(!mesh || mesh.subMeshCount==0)throw new LayoutError(filter.name+" 缺少静态网格。");
                var mats=renderer.sharedMaterials;
                if(mats.Length!=mesh.subMeshCount || mats.Any(m=>!m || !AssetDatabase.Contains(m)))
                    throw new LayoutError(filter.name+" 的材质和子网格没有一一对应，请先检查模型。");
                var transform=matrix*filter.transform.localToWorldMatrix;
                if(transform.determinant<=0)throw new LayoutError("请先在模型中应用负缩放或零缩放。");
                for(int i=0;i<mesh.subMeshCount;i++)
                {
                    if(mesh.GetTopology(i)!=MeshTopology.Triangles)throw new LayoutError("只支持三角网格。");
                    parts.Add(new CombineInstance{mesh=mesh,subMeshIndex=i,transform=transform});
                    materials.Add(mats[i]);
                }
            }
            if(parts.Count==0)throw new LayoutError("找不到启用的静态网格。");
            var card=ScriptableObject.CreateInstance<FurnitureCard>();
            var combined=new Mesh{name=title.Trim(),indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            string path=null;
            try
            {
                combined.CombineMeshes(parts.ToArray(),false,true);
                if(combined.vertexCount==0 || combined.subMeshCount!=materials.Count)
                    throw new LayoutError("合并网格失败，请检查模型的读写设置。");
                var bounds=combined.bounds;
                if(!SceneBuilder.Finite(bounds.size.sqrMagnitude) || bounds.size.magnitude<.001f || bounds.size.magnitude>200)
                    throw new LayoutError("请检查模型单位和导入比例。");
                if(seats>0 && (bounds.size.x/seats<.34f || bounds.size.y+.03f<seatHeight))
                    throw new LayoutError("请检查坐高及模型大小。每个座位需要至少 34 厘米宽。");
                card.seatCount=seats;card.seatHeight=seatHeight;
                var pivot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                var vertices=combined.vertices;
                for(int i=0;i<vertices.Length;i++)vertices[i]-=pivot;
                combined.vertices=vertices;combined.RecalculateBounds();
                card.mesh=combined;card.materials=materials.ToArray();
                card.title=title.Trim();card.key="user_"+Guid.NewGuid().ToString("N");
                card.kind=kind;card.style=3;card.triangles=combined.triangles.Length/3;
                card.source=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
                if(!AssetDatabase.IsValidFolder("Assets/NaBoxUser"))AssetDatabase.CreateFolder("Assets","NaBoxUser");
                string file=new string(card.title.Where(c=>char.IsLetterOrDigit(c)||c=='-'||c=='_').Take(42).ToArray());
                path=AssetDatabase.GenerateUniqueAssetPath("Assets/NaBoxUser/Item-"+file+".asset");
                AssetDatabase.CreateAsset(card,path);
                AssetDatabase.AddObjectToAsset(combined,card);
                FurnitureCard.Invalidate();
                FurnitureCard.Photograph(card);
                EditorUtility.SetDirty(card);AssetDatabase.SaveAssetIfDirty(card);
                return card;
            }
            catch
            {
                if(path!=null && AssetDatabase.GetAssetPath(card)==path)AssetDatabase.DeleteAsset(path);
                if(combined && !AssetDatabase.Contains(combined))UnityEngine.Object.DestroyImmediate(combined);
                if(card && !AssetDatabase.Contains(card))UnityEngine.Object.DestroyImmediate(card);
                FurnitureCard.Invalidate();throw;
            }
        }
    }

    public sealed partial class NaRoomWindow
    {
        bool importOpen;
        GameObject furnitureSource;
        string furnitureTitle;
        int furnitureKind;
        float importScale=1,customHeight=.45f;
        int customSeats;
        static string[] categories=>DecorKinds.Skip(1).Take(6).ToArray();
        bool FurnitureImport()
        {
            if(U.Action(importOpen?"‹ 返回家具库":"＋ 导入自己的家具",importOpen))importOpen=!importOpen;
            if(!importOpen)return false;
            U.Note("从 Project 拖入静态预制体或模型。保留网格与材质，脚本、动画和原碰撞体不导入。");
            var model=(GameObject)EditorGUILayout.ObjectField(furnitureSource,typeof(GameObject),false);
            if(model!=furnitureSource)
            {
                furnitureSource=model;furnitureTitle=model?model.name:"";furnitureKind=UserFurniture.Category(furnitureTitle);
                importScale=1;customSeats=0;customHeight=.45f;error=null;
            }
            if(!model)return true;
            U.Title("名称");
            furnitureTitle=EditorGUILayout.TextField(furnitureTitle);
            U.Title("分类");
            furnitureKind=EditorGUILayout.Popup(furnitureKind,categories);
            importScale=EditorGUILayout.FloatField("尺寸倍率",importScale);
            if(furnitureKind==0)
            {
                customSeats=EditorGUILayout.IntSlider("座位数",customSeats,0,4);
                if(customSeats>0)customHeight=EditorGUILayout.FloatField("坐高 (m)",customHeight);
                U.Note("0 表示仅摆放。座位面朝模型的 −Z 方向，左右均分。交互需 Worlds SDK。");
            }
            if(U.Action("加入自建库并摆放",true))
            {
                try
                {
                    var item=UserFurniture.Import(model,furnitureTitle,furnitureKind,importScale,furnitureKind==0?customSeats:0,customHeight);
                    decorStyle=4;decorKind=0;decorSearch="";importOpen=false;furnitureSource=null;
                    SetBrush(item);
                }
                catch(Exception ex){error=ex.Message;}
            }
            return true;
        }
    }
}