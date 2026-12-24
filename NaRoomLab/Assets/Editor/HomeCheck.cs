using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Mode=NaRoom.NaRoomWindow.Mode;

namespace NaRoom
{
    public static class HomeCheck
    {
        static void Check(bool pass,string name)
        {
            if(!pass) throw new InvalidOperationException("HOME "+name);
        }
        static void StairGeometry()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var p=new Layout().Add(0,0,5000,9000).Add(5000,0,10000,9000);
            // Keep a slab seam and a full-height passage for the stair.
            p=p.Door(p.walls.Single(w=>w.Shared).id,4500,8000,Layout.Height);
            var col=Fixture.Make(FixtureKind.Column);col.x=800;col.z=800;
            var f=Fixture.Make(FixtureKind.Stairs);f.x=2000;f.z=3000;f.endX=6000;f.endZ=6000;
            var roof=Fixture.Make(FixtureKind.Roof,3);roof.craft=Craft.Kyoto;
            var chair=FurnitureCard.All.First(c=>!c.Group && c.kind==0 && c.mesh.bounds.size.x<1.5f);
            var design=p.SetFixture(col).SetFixture(f).FitRoof(roof)
                .Decorate(new Finish{part=Part.Floor,room=p.rooms[0].id,material="Cypress",repeat=1800})
                .Furnish(new[]{chair.Pieces().First().Placed(1600,0,1600,0,1000)});
            var d=SceneBuilder.New(design);var up=SceneBuilder.AddLevel(d);
            SceneBuilder.SelectLevel(d);
            var downstairs=d.output;var upstairs=up.output;
            var seat=d.owned.Last();var lod=up.roofGroups.Single();
            var oldColumn=d.architecture[0];var oldStair=d.architecture[1];
            var retained=d.owned.Where(g=>g!=oldColumn).ToArray();
            bool FloorAt(float x,float z)
            {
                Physics.SyncTransforms();
                return up.owned.Any(go=>go.name.StartsWith("Floor ") &&
                    go.GetComponent<Collider>().Raycast(new Ray(new Vector3(x,3.3f,z),Vector3.down),out _,.55f));
            }
            void Validate()
            {
                foreach(var layer in new[]{d,up})
                {
                    Check(layer.builtMeshes.All(m=>m) && layer.builtColliders.All(c=>c && c.sharedMesh),"mesh inventory");
                    Check(layer.owned.Count==layer.output.transform.childCount && layer.owned.All(g=>g),"piece inventory");
                    Check(layer.owned.Take(Block.Build(layer.plan).Count()).Select(g=>g.name)
                        .SequenceEqual(Block.Build(layer.plan).Select(b=>b.kind+" "+b.source)),"pick order");
                }
                Check(up.plan.floorGaps.SequenceEqual(d.plan.CeilingGaps()),"registered outline");
            }
            Check(FloorAt(2.2f,5.5f) && !FloorAt(4,4.5f) && !FloorAt(5.2f,5.4f) && FloorAt(6.12f,6.09f),"diagonal, seam and exit");
            Check(up.owned.Any(g=>g.name.StartsWith("Floor ") && g.GetComponent<MeshCollider>() &&
                g.GetComponent<Renderer>().sharedMaterials.Any(m=>m && m.name=="Cypress")),"floor finish on shaped slab");
            col=d.plan.fixtures[0];col.width+=50;
            SceneBuilder.Apply(d,d.plan.SetFixture(col),"柱宽");
            Check(!oldColumn && d.architecture[1]==oldStair && seat==d.owned.Last() && d.output==downstairs,"replace column only");
            Check(retained.All(g=>g && d.owned.Contains(g)),"unrelated angled slabs are not rebuilt");
            f=d.plan.fixtures[1];f.style=1;f.endX=5000;f.endZ=f.z=4300;
            SceneBuilder.Apply(d,d.plan.SetFixture(f),"转角梯");
            Check(!oldStair && up.output==upstairs && up.roofGroups.Single()==lod && seat==d.owned.Last(),"both levels retain other pieces");
            Check(FloorAt(3,1.5f) && !FloorAt(4,4.3f) && !FloorAt(5.5f,1.5f) && FloorAt(5.5f,5),"L opening");
            Validate();
            Undo.PerformUndo();Validate();
            Check(FloorAt(2.2f,5.5f) && !FloorAt(4,4.5f) && oldStair,"restore diagonal");
            Undo.PerformRedo();Validate();
            Check(!FloorAt(5.5f,1.5f) && FloorAt(5.5f,5),"redo turn");
            f.style=3;f.x=4500;f.z=f.endZ=4200;f.endX=6000;
            SceneBuilder.Apply(d,d.plan.SetFixture(f),"旋转梯");
            Check(!FloorAt(4.5f,4.2f) && !FloorAt(5.99f,4.2f) && FloorAt(5.9f,5.6f),"round corners");
            Validate();
            var path=AssetDatabase.GenerateUniqueAssetPath("Assets/NaRoomOpeningQA.unity");
            try
            {
                Check(EditorSceneManager.SaveScene(d.gameObject.scene,path),"opening copy");
                EditorSceneManager.OpenScene(path);
                d=SceneBuilder.Active();up=d.above;
                Validate();
                Check(!FloorAt(5.99f,4.2f) && FloorAt(5.9f,5.6f),"round opening reload");
                SceneBuilder.Apply(d,d.plan.RemoveFixture(f.id),"删除楼梯");
                Check(FloorAt(4.5f,4.2f),"restore slab");
                Validate();
                Debug.Log("NaRoom HOME PASS diagonal cross-room, L and spiral colliders, UV materials, partial rebuild, undo redo and reload");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(File.Exists(path))AssetDatabase.DeleteAsset(path);
            }
        }

        public static void Run()
        {
            CraftMaterials.RequireLab();
            var p=new Layout().Add(0,0,8000,6000);
            var stair=Fixture.Make(FixtureKind.Stairs);stair.x=1200;stair.endX=5200;stair.z=stair.endZ=4400;
            var doc=EavesDemo.Create(p.SetFixture(stair));
            var upper=SceneBuilder.AddLevel(doc);
            Check(upper.below==doc && upper.output.transform.position==Vector3.up*3 && doc.above==upper,"level link");
            Undo.FlushUndoRecordObjects();Undo.PerformUndo();
            Check(!doc.above && !doc.plan.hasUpper && doc.plan.fixtures[0].height==2800,"level undo");
            Undo.PerformRedo();upper=doc.above;
            Check(upper && upper.plan.floorGaps.Count==1 && upper.below==doc,"level redo");
            SceneBuilder.SelectLevel(doc);
            bool Gap(float x,float z)
            {
                Physics.SyncTransforms();
                return !Physics.Raycast(new Vector3(x,3.25f,z),Vector3.down,.61f);
            }
            Check(Gap(2,4.4f) && !Gap(5.4f,4.4f),"stair opening");
            var moved=doc.plan.fixtures[0];moved.z=moved.endZ=3300;
            SceneBuilder.Apply(doc,doc.plan.SetFixture(moved),"移楼梯");
            Check(!Gap(2,4.4f) && Gap(2,3.3f),"gap follows");
            Undo.FlushUndoRecordObjects();Undo.PerformUndo();
            Check(Gap(2,4.4f) && !Gap(2,3.3f),"opening undo");
            SceneBuilder.Apply(doc,doc.plan.Void(6000,2000,7100,4600),"挑空");
            Check(Gap(6.3f,3.9f),"open atrium");
            SceneBuilder.SelectLevel(upper);
            var view=EditorWindow.GetWindow<SceneView>();
            var old=view.position;view.position=new Rect(20,20,1280,830);
            NaRoomWindow.Open();
            var win=EditorWindow.GetWindow<NaRoomWindow>();
            view.Focus();win.Frame(true);
            Vector2 pos=default,offset=default;Vector3 world=default;
            bool calibrate=false;
            void Observe(SceneView v)
            {
                if(v!=view) return;
                if(calibrate) offset=new Vector2(180,280)-Event.current.mousePosition;
                pos=HandleUtility.WorldToGUIPoint(world)+offset;
            }
            void Send(EventType t,Vector2 pt,bool copy=false,bool shift=false)=>
                view.SendEvent(new Event{type=t,button=0,mousePosition=pt,control=copy,shift=shift});
            Vector2 Point(Vector3 at)
            {
                world=at;calibrate=true;Send(EventType.MouseMove,new Vector2(180,280));calibrate=false;return pos;
            }
            void Drag(Vector3 from,Vector3 to,bool copy=false,bool shift=false)
            {
                var a=Point(from);var b=Point(to);
                Send(EventType.MouseMove,a);Send(EventType.MouseDown,a,copy,shift);
                Send(EventType.MouseDrag,b,copy,shift);Send(EventType.MouseUp,b,copy,shift);
            }
            SceneView.duringSceneGui+=Observe;
            try
            {
                win.ChangeMode(Mode.Finish);
                Drag(new Vector3(2,3,2),new Vector3(2,3,2));
                Check(upper.plan.finishes.Count==1 && upper.owned.Any(o=>o.name.StartsWith("Floor ") &&
                    o.GetComponent<Renderer>().sharedMaterials.Any(m=>m && m.name=="Oak")),"floor brush");
                int room=upper.plan.rooms[0].id;
                foreach(string key in new[]{"Plaster","Paving","Oak","Jade","Sage","Walnut","Cypress","Porcelain","Slate"})
                {
                    var edit=upper.plan.Decorate(new Finish{part=Part.Wall,room=room,material=key,repeat=450});
                    SceneBuilder.Apply(upper,edit,"换材质");
                }
                var shape=upper.plan.Box(1200,1400,2000,2000,700).Box(2400,1400,3200,2000,700);
                SceneBuilder.Apply(upper,shape,"测试多选");
                NaRoomWindow.Open();win.ChangeMode(Mode.Batch);view.Focus();
                Drag(new Vector3(1,3,1),new Vector3(3.6f,3,2.3f));
                FusionCheck.CaptureBar(view,"HomeSelect");
                win.Frame(false);win.Frame(true);
                view.SendEvent(new Event{type=EventType.KeyDown,keyCode=KeyCode.D,control=true});
                Check(upper.plan.solids.Count==4,"Ctrl+D keeps the group after switching views");
                Undo.FlushUndoRecordObjects();Undo.PerformUndo();
                Check(upper.plan.solids.Count==2,"duplicate undo");
                win.ChangeMode(Mode.Batch);view.Focus();
                Drag(new Vector3(1,3,1),new Vector3(3.6f,3,2.3f));
                Drag(new Vector3(1.6f,3.7f,1.7f),new Vector3(1.6f,3.7f,3.2f),true);
                Check(upper.plan.solids.Count==4 && doc.plan.solids.Count==0,"multi copy actual="+upper.plan.solids.Count);
                win.SendEvent(new Event{type=EventType.Layout});view.SendEvent(new Event{type=EventType.Layout});
                Undo.FlushUndoRecordObjects();Undo.PerformUndo();
                Check(upper.plan.solids.Count==2,"multi undo");
                win.ChangeMode(Mode.Smart);win.Frame(false);
                view.LookAtDirect(new Vector3(4,3,2.8f),Quaternion.Euler(68,-8,0),6);
                Drag(new Vector3(1.6f,3.7f,1.7f),new Vector3(1.6f,4.1f,1.7f));
                Check(upper.plan.solids.Any(b=>b.y1==1100),"second level ray "+string.Join(",",upper.plan.solids.Select(b=>b.y1)));
                Debug.Log("NaRoom HOME selection, duplicate, undo, paint, second level drag PASS");
            }
            finally {SceneView.duringSceneGui-=Observe;view.position=old;win.Close();}
            var path=AssetDatabase.GenerateUniqueAssetPath("Assets/NaRoomHomeQA.unity");
            Check(EditorSceneManager.SaveScene(doc.gameObject.scene,path),"save");
            EditorSceneManager.OpenScene(path);
            doc=SceneBuilder.Active();upper=doc.above;
            Check(doc.level==0 && upper && upper.below==doc && upper.plan.finishes.Count==2 && Gap(6.3f,3.9f),"reload");
            SceneBuilder.Apply(doc,doc.plan,"rebuild");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            AssetDatabase.DeleteAsset(path);
            Debug.Log("NaRoom HOME PASS storeys, stair, atrium, persistence");
            StairGeometry();
        }
    }
}
