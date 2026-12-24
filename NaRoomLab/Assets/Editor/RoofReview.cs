using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static class RoofReview
    {
        internal static Layout Wing(string key,Craft family,int style=3)
        {
            var p=new Layout().Add(0,0,7900,4000);
            switch(key)
            {
                case "L": p=p.Add(0,4000,3800,7710);break;
                case "T": p=p.Add(2100,4000,5800,8650);break;
                case "U": p=p.Add(0,4000,2650,8470).Add(5250,4000,7900,8470);break;
                case "Yard":
                    p=new Layout().Add(0,0,7900,10700).Split(true,2300,3500,7450)
                        .Split(true,5600,3500,7450).Split(false,3500,2300,5600).Split(false,7450,2300,5600);
                    break;
                case "Step": p=p.Add(0,4000,5200,6300).Add(2300,6300,5200,8700).Add(7900,0,9700,2200);break;
                case "Pair": p=p.Add(8530,0,12530,5600);break;
            }
            var f=Fixture.Make(FixtureKind.Roof,style);
            f.craft=family;f.overhang=446;
            return p.FitRoof(f,key=="Yard"?p.Floors.First(r=>r.x0==0).id:0);
        }
        internal static void Capture(string tag,bool light)
        {
            CraftMaterials.RequireLab();
            foreach(var family in new[]{Craft.Jiangnan,Craft.Kyoto})
            foreach(string key in new[]{"House","L","T","U","Yard","Step"})
            {
                var p=key=="House"?EavesDemo.House(family):Wing(key,family);
                if(light)
                {
                    var lite=p.fixtures.Last();lite.plain=true;
                    p=p.SetFixture(lite);
                }
                var doc=EavesDemo.Create(p);
                EavesDemo.Backdrop(doc);
                foreach(var c in doc.ceilings)c.SetActive(false);
                var roof=doc.architecture.Last();
                var mesh=roof.GetComponent<MeshFilter>().sharedMesh;
                Debug.Log($"NaRoom QA ROOF {tag} {key} {family} triangles={mesh.triangles.Length/3} vertices={mesh.vertexCount} slots={mesh.subMeshCount} body={roof.GetComponent<MeshCollider>().sharedMesh.triangles.Length/3}");
                var file="Roof"+tag+key+family;
                if(key=="House")
                {
                    EavesDemo.Take(file,new Vector3(4.2f,2.17f,1.78f),new Vector3(7,4.6f,-13),4.66f);
                    EavesDemo.Take(file+"Detail",new Vector3(7.84f,3.36f,-1.12f),new Vector3(5,1.4f,-8),1.77f);
                    EavesDemo.Take(file+"Low",new Vector3(5.75f,3.3f,-1.66f),new Vector3(3,-2,-6),.95f,1160,700);
                }
                else
                {
                    var center=mesh.bounds.center;center.y=1.88f;
                    EavesDemo.Take(file,center,new Vector3(6,14,9),key=="L"?5.98f:key=="Yard"?7.6f:6.68f,1250,900);
                    EavesDemo.Take(file+"Plan",center,new Vector3(0,14,.00001f),key=="Yard"?6.6f:5.47f,1096,1024);
                }
            }
        }
        public static void Preview()
        {
            Capture("New",false);
            Capture("Lite",true);
        }
    }
}
