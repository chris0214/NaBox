using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    public static class RoofLodCheck
    {
        static void Require(bool ok,string label)
        {
            if(!ok)throw new InvalidOperationException("NaRoom QA ROOF "+label);
        }

        // Test automatic switching using real camera readback against each
        // forced level. A list of configured LOD entries alone is not evidence.
        static void CheckPixels(LODGroup group,float screen,int expected)
        {
            var cam=Camera.main;
            cam.orthographic=true;
            var center=group.transform.TransformPoint(group.localReferencePoint);
            cam.transform.position=center+new Vector3(5,4,-9).normalized*44;
            cam.transform.LookAt(center);
            cam.orthographicSize=group.size*QualitySettings.lodBias/(2*screen);
            var target=RenderTexture.GetTemporary(760,760,24);
            var old=RenderTexture.active;
            var pixels=new Texture2D(760,760,TextureFormat.RGB24,false);
            Color32[] Read(int level)
            {
                group.ForceLOD(level);cam.targetTexture=target;cam.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,760,760),0,0);pixels.Apply();
                return pixels.GetPixels32();
            }
            long Diff(Color32[] left,Color32[] right)
            {
                long sum=0;
                for(int i=0;i<left.Length;i++)
                    sum+=Math.Abs(left[i].r-right[i].r)+Math.Abs(left[i].g-right[i].g)+Math.Abs(left[i].b-right[i].b);
                return sum;
            }
            try
            {
                var near=Read(0);var far=Read(1);var auto=Read(-1);
                var a=Diff(auto,near);var b=Diff(auto,far);
                Debug.Log($"NaRoom QA ROOF LOD {expected} expected, auto difference near={a} far={b}");
                Require(Diff(near,far)>200 && (expected==0?a<b*.08:b<a*.08),"camera did not switch levels");
            }
            finally
            {
                group.ForceLOD(-1);cam.targetTexture=null;RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(pixels);
            }
        }

        internal static void Validate(NaRoomDocument doc,string label,bool render)
        {
            var group=doc.roofGroups.Single();
            var levels=group.GetLODs();
            var high=levels[0].renderers.Single();var low=levels[1].renderers.Single();
            Require(group.size>1 && levels.Length==2 && levels[1].screenRelativeTransitionHeight==0,label+" levels");
            Require(high.gameObject==group.gameObject && low==doc.roofDistant.Single() &&
                !low.GetComponent<Collider>() && group.GetComponentsInChildren<Collider>().Length==1,label+" renderer");
            var mesh=high.GetComponent<MeshFilter>().sharedMesh;
            var light=low.GetComponent<MeshFilter>().sharedMesh;
            Require(high.sharedMaterials.Length<=2 && low.sharedMaterials.All(m=>m && high.sharedMaterials.Contains(m)),label+" palette");
            Require(mesh.triangles.Length/3<=11000 && light.triangles.Length<mesh.triangles.Length*.25,label+" count");
            Debug.Log($"NaRoom QA ROOF {label} near={mesh.triangles.Length/3} far={light.triangles.Length/3} combined={(mesh.triangles.Length+light.triangles.Length)/3}");
            if(render){CheckPixels(group,.84f,0);CheckPixels(group,.125f,1);}
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            foreach(var craft in new[]{Craft.Kyoto,Craft.Jiangnan})
            {
                var doc=EavesDemo.Create(EavesDemo.House(craft));
                Validate(doc,craft.ToString(),true);
                var p=doc.plan;
                var roof=p.fixtures.Last();roof.fixedRoofDetail=true;
                SceneBuilder.Apply(doc,p.SetFixture(roof),"锁定近景");
                Require(doc.roofGroups.Count==0 && !doc.output.GetComponentInChildren<LODGroup>(),"fixed high");
                Undo.PerformUndo();Validate(doc,"Undo",false);
                Undo.PerformRedo();
                Require(doc.roofGroups.Count==0,"fixed redo");
                roof.fixedRoofDetail=false;roof.plain=true;
                SceneBuilder.Apply(doc,p.SetFixture(roof),"远景");
                Require(doc.roofGroups.Count==0 &&
                    doc.architecture.Last().GetComponent<MeshFilter>().sharedMesh.triangles.Length/3<1000,"fixed low");
                SceneBuilder.Apply(doc,p,"自动切换");
                var manual=new GameObject("保留自建物体");
                manual.transform.SetParent(doc.roofDistant.Single().transform,false);
                bool protectedItem=false;
                try {SceneBuilder.Apply(doc,p,"保护验证");}catch(LayoutError){protectedItem=true;}
                Require(protectedItem && manual,"manual object protection");
                Object.DestroyImmediate(manual);
            }
            var wings=EavesDemo.Create(RoofReview.Wing("U",Craft.Jiangnan));
            Validate(wings,"Courtyard",true);
            Debug.Log("NaRoom QA ROOF LOD PASS");
        }
    }
}
