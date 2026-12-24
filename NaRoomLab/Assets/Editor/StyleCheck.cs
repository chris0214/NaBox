using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    public static class StyleCheck
    {
        static void Check(bool ok,string why)
        {
            if(!ok) throw new InvalidOperationException("NaRoom QA STYLES "+why);
        }
        static void Lab()=>EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
        static void Inspect(Mesh m,string label)
        {
            Check(m && m.vertexCount>0 && m.subMeshCount>0 && m.uv.Length==m.vertexCount,label+" mesh or UV");
            Check(m.normals.All(n=>n.sqrMagnitude>.85f && n.sqrMagnitude<1.1f),label+" normals");
            Check(m.bounds.size.sqrMagnitude<1e6f,label+" bounds");
        }
        static void CheckMeshes()
        {
            Lab();
            var doc=SceneBuilder.New(new Layout());
            var colors=SceneBuilder.Palette(doc);
            Check(colors.Length>=50 && colors.All(c=>c),"missing palette");
            foreach(var name in new[]{"MillOak","MillWalnut","MillRose","MillRed","MillJade","MillEnamel"})
            {
                var mat=colors.Single(c=>c.name==name);
                Check(mat.IsKeywordEnabled("_NORMALMAP") && mat.GetTexture("_BumpMap") &&
                      mat.GetTexture("_MetallicGlossMap") && mat.GetTexture("_OcclusionMap"),"missing joinery maps "+name);
            }
            foreach(int i in new[]{11,12,13,24,25,26,27,28,29}) Check(colors[i].mainTexture,"missing map "+i);
            int count=0;
            foreach(var craft in StyleDemo.Families)
            {
                var p=StyleDemo.Bay(new Layout(),craft,0);
                var end=p.walls.Single(w=>w.vertical && w.line==0);
                p=p.PlaceFrame(Fixture.Make(FixtureKind.Door,1),end.id,1050,1050,2200,0)
                   .PlaceFrame(Fixture.Make(FixtureKind.Window,2),end.id,2700,1580,1700,520);
                foreach(var basis in p.fixtures)
                for(int choice=0;choice<basis.StyleCount;choice++)
                for(int variant=0;variant<3;variant++)
                {
                    var f=basis;f.style=choice;f.craft=craft;f.reverse=variant==1;
                    f.shut=variant==0;f.plain=variant==2;
                    if(f.kind==FixtureKind.Window)
                    {
                        f.count=choice+1;f.rows=choice==0?1:2;f.detail=variant!=1;
                    }
                    if(f.kind==FixtureKind.Column && variant==1) {f.height=5100;f.width=290;}
                    var label=craft+" "+f.kind+" "+choice+" v"+variant;
                    var model=FixtureMesh.Build(p,f);
                    var display=model.Bake(label);
                    var body=(model.ramp??FixtureMesh.Physical(p,f)).Bake("body");
                    try
                    {
                        Inspect(display,label);
                        if(!f.plain && (f.Frame || f.kind==FixtureKind.Skirt))
                        {
                            var tangents=display.tangents;
                            Check(tangents.Length==display.vertexCount &&
                                tangents.All(t=>t.sqrMagnitude>1.9f && t.sqrMagnitude<2.1f),label+" tangents");
                            Check(model.Slots.All(slot=>slot>=0 && slot<colors.Length),label+" surface");
                        }
                        Inspect(body,label+" body");
                        if(f.kind==FixtureKind.Column) Check(Mathf.Abs(display.bounds.size.y-.001f*f.height)<.002f,label+" height");
                        if(f.kind==FixtureKind.Column && craft==Craft.Classical && f.style<2 && !f.plain)
                            Check(display.triangles.Length>50000 && body.triangles.Length<1000,label+" shaft");
                        count++;
                    }
                    finally {Object.DestroyImmediate(display);Object.DestroyImmediate(body);}
                }
            }
            Debug.Log("NaRoom QA STYLES geometry and collision pairs="+count);
        }

        static void DoorTest(NaRoomDocument doc,bool shut)
        {
            Physics.SyncTransforms();
            var cc=ArchitectureCheck.Walker(new Vector3(1.93f,.027f,-.85f));
            try
            {
                for(int i=0;i<50;i++) cc.Move(new Vector3(0,-.01f,.044f));
                Check(shut?cc.transform.position.z<0:cc.transform.position.z>1,
                    doc.plan.fixtures[0].craft+" door shut="+shut+" at "+cc.transform.position);
                Check(Physics.Raycast(new Vector3(4.35f,1.25f,-.4f),Vector3.forward,1f),"window glass");
            }
            finally {Object.DestroyImmediate(cc.gameObject);}
        }
        static void Walk()
        {
            Lab();
            var doc=SceneBuilder.New(new Layout());
            foreach(var craft in StyleDemo.Families)
            {
                var p=StyleDemo.Bay(new Layout(),craft,0);
                SceneBuilder.Apply(doc,p,"合门");DoorTest(doc,true);
                var f=p.fixtures[0];f.shut=false;
                p=p.SetFixture(f);
                SceneBuilder.Apply(doc,p,"开门");DoorTest(doc,false);
                f=p.fixtures[1];f.detail=false;
                SceneBuilder.Apply(doc,p.SetFixture(f),"卸玻璃");
                Physics.SyncTransforms();
                Check(!Physics.Raycast(new Vector3(4.39f,1.32f,-.4f),Vector3.forward,1f),craft+" glass stayed");
                Debug.Log("NaRoom QA STYLES passage "+craft);
            }
            EditorSceneManager.OpenScene(ArchitectureDemo.Gallery);
            doc=SceneBuilder.Active();
            var basePlan=doc.plan;
            // Rebuild only the four stairs in a disposable scene, using the gallery paths.
            var run=new Layout();
            foreach(var stair in basePlan.fixtures.Where(f=>f.kind==FixtureKind.Stairs))
            {
                var s=stair;s.id=0;run=run.SetFixture(s);
            }
            Lab();
            doc=SceneBuilder.New(run);
            Check(run.fixtures.Count==4,"gallery staircase count");
            foreach(var craft in StyleDemo.Families)
            {
                SceneBuilder.Apply(doc,run.DressBuilding(craft),"楼梯试走");
                Physics.SyncTransforms();
                foreach(var s in doc.plan.fixtures) ArchitectureCheck.WalkStair(s);
                Debug.Log("NaRoom QA STYLES walked 4 "+craft);
            }
        }
        static void Controls()
        {
            Lab();
            var p=StyleDemo.Bay(new Layout(),Craft.Jiangnan,0);
            // Keep a beam directly over the door to test picking in plan view.
            var beam=Fixture.Make(FixtureKind.Beam);beam.endX=6300;
            p=p.SetFixture(beam);
            var doc=SceneBuilder.New(p);
            var view=EditorWindow.GetWindow<SceneView>();
            var old=view.position;view.position=new Rect(40,40,1260,850);
            NaRoomWindow.Open();
            var window=EditorWindow.GetWindow<NaRoomWindow>();
            window.ChangeMode(NaRoomWindow.Mode.Parts);
            window.Frame(true);view.Focus();
            Vector2 offset=default,pos=default;
            bool calibrate=false;
            void Observe(SceneView scene)
            {
                if(view!=scene || !calibrate) return;
                offset=new Vector2(300,310)-Event.current.mousePosition;
                pos=HandleUtility.WorldToGUIPoint(new Vector3(1.93f,0,0))+offset;
            }
            void Send(EventType type,Vector2 pt)=>view.SendEvent(new Event{type=type,button=0,mousePosition=pt});
            void Click(Vector2 pt)
            {
                Send(EventType.MouseMove,pt);Send(EventType.MouseDown,pt);Send(EventType.MouseUp,pt);
            }
            void Flush()
            {
                window.SendEvent(new Event{type=EventType.Layout});
                view.SendEvent(new Event{type=EventType.Layout});
            }
            SceneView.duringSceneGui+=Observe;
            try
            {
                calibrate=true;Send(EventType.MouseMove,new Vector2(300,310));calibrate=false;
                Click(pos);
                Debug.Log("NaRoom QA STYLES control at "+pos+" offset="+offset+" pixels="+view.camera.pixelHeight);
                FusionCheck.CaptureBar(view,"StyleSelect");
                Click(NaRoomWindow.CraftCell(2).center+offset);
                Check(doc.plan.fixtures[0].craft==Craft.Kyoto && doc.plan.fixtures[0].DoorClosed,"select shoji");
                Check(doc.plan.fixtures.Skip(1).SequenceEqual(p.fixtures.Skip(1)),"selection changed neighbours");
                var action=new Vector2(Mathf.Floor((view.position.width-4*98)*.5f)+48,view.camera.pixelHeight/EditorGUIUtility.pixelsPerPoint-78);
                Click(action+offset);
                Check(!doc.plan.fixtures[0].DoorClosed,"open leaf");
                Click(NaRoomWindow.CraftCell(5).center+offset);
                Check(doc.plan.fixtures[0].craft==Craft.Deco,"change theme");
                FusionCheck.CaptureBar(view,"StyleControls");
                window.DressAll(Craft.Classical);
                Check(doc.plan.fixtures.Where(f=>f.CanDress).All(f=>f.craft==Craft.Classical),"apply all");
                var beamExpected=p.fixtures.Last();beamExpected.craft=Craft.Classical;
                Check(doc.plan.fixtures.Last().Equals(beamExpected),"beam finish without position changes");
                Check(doc.plan.walls.SequenceEqual(p.walls) && doc.plan.cuts.SequenceEqual(p.cuts)
                    && doc.plan.openings.SequenceEqual(p.openings),"theme changed plan");
                Flush();Undo.PerformUndo();
                Check(doc.plan.fixtures.First().craft==Craft.Deco && doc.plan.fixtures[1].craft==Craft.Jiangnan,"undo style");
                Flush();Undo.PerformRedo();
                Check(doc.plan.fixtures[1].craft==Craft.Classical,"redo style");
                Debug.Log("NaRoom QA STYLES UI pick, leaf, apply all, undo redo PASS");
            }
            finally {SceneView.duringSceneGui-=Observe;view.position=old;window.Close();}
        }

        public static void Run()
        {
            CraftMaterials.RequireLab();
            CheckMeshes();
            Walk();
            Controls();
            Debug.Log("NaRoom QA STYLES PASS");
        }
    }
}
