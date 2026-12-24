using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    public static class EavesCheck
    {
        static void Check(bool result,string label)
        {
            if(!result) throw new InvalidOperationException("NaRoom QA EAVES "+label);
        }
        static void Valid(Mesh mesh,string label)
        {
            Check(mesh.vertexCount>0 && mesh.uv.Length==mesh.vertexCount && mesh.subMeshCount>0,label+" empty");
            Check(mesh.normals.All(n=>n.sqrMagnitude>.8f && n.sqrMagnitude<1.1f),label+" normal");
            Check(mesh.bounds.size.sqrMagnitude<2500,label+" size");
        }
        static void Meshes()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var doc=SceneBuilder.New(new Layout());
            Check(SceneBuilder.Palette(doc).All(m=>m),"materials");
            int count=0;
            foreach(var family in StyleDemo.Families)
            {
                var layout=EavesDemo.House(family);
                foreach(var input in layout.fixtures.Where(v=>v.kind==FixtureKind.Skirt || v.kind==FixtureKind.Beam ||
                    v.kind==FixtureKind.Roof).GroupBy(v=>v.kind).Select(g=>g.First()))
                for(int profile=0;profile<input.StyleCount;profile++)
                for(int variant=0;variant<4;variant++)
                {
                    var f=input;f.style=profile;
                    f.reverse=variant==1;f.plain=variant==2;f.detail=variant!=3;
                    if(f.kind==FixtureKind.Roof)
                    {
                        if(profile==0) f.height=150;
                        if(variant==1 || variant==3) f.roofScope=0;
                        if(variant==1) {f.endX=1300;f.endZ=3610;f.overhang=0;}
                        if(variant==3) {f.endX=590;f.endZ=820;f.z=0;f.height=420;}
                    }
                    string label=family+" "+f.kind+" "+profile+"/"+variant;
                    var mesh=FixtureMesh.Build(layout,f).Bake("Display");
                    var body=f.kind==FixtureKind.Skirt?null:FixtureMesh.Physical(layout,f).Bake("Body");
                    try
                    {
                        Valid(mesh,label);
                        if(body) Valid(body,label+" physical");
                        if(f.kind==FixtureKind.Roof && profile>0 && variant==0)
                            Check(body.triangles.Length<mesh.triangles.Length && body.triangles.Length<3000,label+" simplified");
                        count++;
                    }
                    finally {Object.DestroyImmediate(mesh);if(body) Object.DestroyImmediate(body);}
                }
            }
            Debug.Log("NaRoom QA EAVES meshes "+count);
        }
        static void Join(NaRoomDocument doc,string name)
        {
            foreach(var c in doc.ceilings) c.SetActive(false);
            Physics.SyncTransforms();
            int n=0;
            foreach(var wall in doc.plan.walls.Where(w=>w.Exterior))
            {
                var normal=(wall.vertical?Vector3.right:Vector3.forward)*(wall.minus!=0?1:-1);
                var b=(wall.vertical?Vector3.right:Vector3.forward)*(wall.line*.001f);
                var along=wall.vertical?Vector3.forward:Vector3.right;
                for(int j=1;j<=7;j++)
                foreach(int mm in new[]{2801,2848,2899,2901,2911})
                {
                    var p=b+along*(Mathf.Lerp(wall.a,wall.b,j/8f)*.001f)+Up(mm)+normal*.42f;
                    Check(Physics.Raycast(p,-normal,.55f),name+" gap "+p);
                    n++;
                }
            }
            Debug.Log("NaRoom QA EAVES "+name+" closed seams "+n);
        }
        static Vector3 Up(int mm)=>Vector3.up*(mm*.001f);

        public static void Run()
        {
            CraftMaterials.RequireLab();
            Meshes();
            // Rebuild in memory, without saving over the existing example.
            EditorSceneManager.OpenScene(ArchitectureDemo.House);
            var doc=SceneBuilder.Active();
            SceneBuilder.Apply(doc,doc.plan,"样板重建");
            Join(doc,"existing porch");
            var legacy=doc.plan.FitRoof(doc.plan.fixtures.Single(f=>f.kind==FixtureKind.Roof));
            var cap=legacy.fixtures.Single(f=>f.kind==FixtureKind.Roof);
            Check(cap.z==-1220 && legacy.RoofBays(cap).Count==1,"legacy covered porch");
            SceneBuilder.Apply(doc,legacy,"贴合整栋");
            Join(doc,"existing porch refit");
            foreach(var family in StyleDemo.Families)
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                doc=SceneBuilder.New(EavesDemo.House(family));
                Check(doc.plan.fixtures.Last().z==-1120,"supported porch");
                Join(doc,family.ToString());
                var saved=doc.plan;
                var roofMesh=doc.architecture.Last().GetComponent<MeshFilter>().sharedMesh;
                var root=doc.output;
                var cells=Enumerable.Range(0,20).Select(k=>Layout.FaceBox(1,true,0,12000+k*250,0,12250+k*250,250,250));
                SceneBuilder.Apply(doc,saved.PaintBoxes(cells),"连续铺积木",true);
                Check(doc.output==root && doc.architecture.Last().GetComponent<MeshFilter>().sharedMesh==roofMesh,
                    "brush replaced roof");
                Undo.PerformUndo();
                Check(doc.output==root && doc.owned.All(o=>o) && doc.plan.solids.Count==saved.solids.Count,"undo brush");
                Undo.PerformRedo();
                Check(doc.output==root && doc.owned.All(o=>o) && doc.plan.solids.Count==saved.solids.Count+20,"redo brush");
                var deck=doc.plan.solids.Single(b=>b.z0<0 && b.z1==0 && b.y1==0);
                float front=roofMesh.bounds.min.z;
                SceneBuilder.Apply(doc,doc.plan.RemoveSolid(deck.source),"移除门廊",true);
                var shortened=doc.architecture.Last().GetComponent<MeshFilter>().sharedMesh;
                Check(doc.output==root && shortened && shortened!=roofMesh && shortened.bounds.min.z>front+.5f &&
                    doc.plan.fixtures.Last().z==0,"rebuild supported eaves only after porch removal");
                Undo.PerformUndo();
                Check(roofMesh && doc.architecture.Last().GetComponent<MeshFilter>().sharedMesh==roofMesh &&
                    doc.plan.fixtures.Last().z==-1120,"restore porch and eaves");
                Undo.PerformRedo();
                Check(shortened && doc.architecture.Last().GetComponent<MeshFilter>().sharedMesh==shortened &&
                    doc.plan.fixtures.Last().z==0,"redo porch removal");
            }
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var porch=EavesDemo.House(Craft.Jiangnan);
            foreach(var part in porch.fixtures.Where(v=>v.kind==FixtureKind.Beam || v.kind==FixtureKind.Column))
            {
                var fit=part;
                if(fit.kind==FixtureKind.Beam) {fit.height=300;fit.elevation=2500;}
                else fit.height=2800;
                porch=porch.SetFixture(fit);
            }
            doc=SceneBuilder.New(porch);
            Physics.SyncTransforms();
            Check(porch.fixtures.Last().z==-1120 && Physics.Raycast(new Vector3(4.2f,2.845f,-1.61f),Vector3.forward,.55f),
                "plate above default beam");
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var p=new Layout().Add(0,0,7900,4000).Add(0,4000,3800,7710);
            var roof=Fixture.Make(FixtureKind.Roof,3);roof.craft=Craft.Kyoto;
            p=p.FitRoof(roof);
            doc=SceneBuilder.New(p);
            Join(doc,"L");
            Check(!Physics.Raycast(new Vector3(6,9,6),Vector3.down,7),"roof filled L notch");
            Check(Physics.Raycast(new Vector3(2,9,6),Vector3.down,7),"wing roof missing");
            Check(Physics.Raycast(new Vector3(6,9,2),Vector3.down,7),"main roof missing");
            var moved=p.Push(p.walls.First(w=>w.line==7900 && w.vertical).id,700);
            SceneBuilder.Apply(doc,moved,"外墙跟随");
            Check(doc.plan.fixtures.Single().endX==8600,"roof follow");
            Join(doc,"after push");
            Debug.Log("NaRoom QA EAVES PASS");
        }
    }
}
