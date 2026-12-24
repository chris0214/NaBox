using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace NaRoom
{
    public sealed class FurnitureCard : ScriptableObject
    {
        public string key,title,source;
        [HideInInspector] public string modelRecipe;
        public int style,kind,triangles;
        public int seatCount;
        public float seatHeight;
        public Mesh mesh;
        public Material[] materials;
        public Texture2D picture;
        public Furnishing[] contents;
        public bool Group=>contents!=null && contents.Length>0;
        static Dictionary<string,FurnitureCard> cache;
        [InitializeOnLoadMethod] static void Watch()
        {
            EditorApplication.projectChanged-=Invalidate;
            EditorApplication.projectChanged+=Invalidate;
        }
        public static void Invalidate()=>cache=null;
        public static IEnumerable<FurnitureCard> All
        {
            get
            {
                if(cache==null) cache=AssetDatabase.FindAssets("t:FurnitureCard")
                    .Select(g=>AssetDatabase.LoadAssetAtPath<FurnitureCard>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(o=>o && !string.IsNullOrEmpty(o.key)).GroupBy(o=>o.key)
                    .ToDictionary(g=>g.Key,g=>g.First());
                return cache.Values;
            }
        }
        public static FurnitureCard Get(string id)
        {
            if(cache==null) _=All;
            if(!string.IsNullOrEmpty(id) && cache.TryGetValue(id,out var card) && card) return card;
            throw new LayoutError("找不到家具资源「"+id+"」，请还原对应的资产卡。");
        }
        public IEnumerable<Furnishing> Pieces()
        {
            if(Group) return contents;
            return new[]{new Furnishing{model=key,scale=1000,noCollision=key=="carpet" || key=="tea" || key=="silk"}};
        }
        public static Matrix4x4 Matrix(Furnishing item)=>Matrix4x4.TRS(
            new Vector3(item.x,item.y,item.z)*.001f,Quaternion.Euler(0,item.yaw,0),Vector3.one*(item.scale*.001f));
        public static Bounds BoundsOf(Furnishing item)
        {
            var b=Get(item.model).mesh.bounds;var m=Matrix(item);
            var extent=b.extents;
            var a=m.MultiplyVector(Vector3.right*extent.x);var d=m.MultiplyVector(Vector3.forward*extent.z);
            return new Bounds(m.MultiplyPoint3x4(b.center),2*new Vector3(Mathf.Abs(a.x)+Mathf.Abs(d.x),extent.y*m.m11,Mathf.Abs(a.z)+Mathf.Abs(d.z)));
        }
        public static Bounds BoundsOf(IEnumerable<Furnishing> set)
        {
            var b=BoundsOf(set.First());
            foreach(var item in set.Skip(1)) b.Encapsulate(BoundsOf(item));
            return b;
        }
        public static FurnitureCard SaveGroup(string path,string title,Furnishing[] set,int style=3)
        {
            if(set.Length==0 || string.IsNullOrWhiteSpace(title)) throw new LayoutError("请选中家具并填写组合名。");
            if(System.IO.File.Exists(path)) throw new LayoutError("已有同名组合，请换个文件名。");
            var card=CreateInstance<FurnitureCard>();
            var b=BoundsOf(set);
            card.style=style;card.kind=6;card.title=title.Trim();
            card.key="set_"+Guid.NewGuid().ToString("N");card.source=style==3?"自建":"组合";
            card.triangles=set.Sum(f=>Get(f.model).triangles);
            int x=Mathf.RoundToInt(b.center.x*1000),z=Mathf.RoundToInt(b.center.z*1000),y=set.Min(f=>f.y);
            card.contents=set.Select(f=>{f.id=0;f.x-=x;f.z-=z;f.y-=y;return f;}).ToArray();
            AssetDatabase.CreateAsset(card,path);
            Photograph(card);AssetDatabase.SaveAssetIfDirty(card);Invalidate();
            return card;
        }
        public static void Photograph(FurnitureCard card)
        {
            var studio=new PreviewRenderUtility();
            try
            {
                var list=card.Pieces().ToArray();
                var b=card.Group?BoundsOf(list):card.mesh.bounds;
                var cam=studio.camera;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.90f,.88f,.83f);
                cam.orthographic=true;cam.orthographicSize=b.extents.magnitude*1.02f;
                cam.nearClipPlane=.005f;cam.farClipPlane=b.size.magnitude*10+1;
                cam.transform.position=b.center+new Vector3(.69f,.68f,-1.25f).normalized*(b.size.magnitude*2);
                cam.transform.LookAt(b.center);
                studio.ambientColor=new Color(.53f,.53f,.54f);
                studio.lights[0].intensity=1.08f;studio.lights[0].transform.rotation=Quaternion.Euler(47,38,0);
                studio.lights[1].intensity=.6f;studio.lights[1].transform.rotation=Quaternion.Euler(32,-120,0);
                studio.BeginStaticPreview(new Rect(0,0,192,192));
                foreach(var part in list)
                {
                    var src=card.Group?Get(part.model):card;
                    for(int i=0;i<src.materials.Length;i++) studio.DrawMesh(src.mesh,Matrix(part),src.materials[i],i);
                }
                cam.Render();
                card.picture=studio.EndStaticPreview();card.picture.name="实物图";
                AssetDatabase.AddObjectToAsset(card.picture,card);
                EditorUtility.SetDirty(card);
            }
            finally {studio.Cleanup();}
        }
    }
}
