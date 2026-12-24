using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace NaRoom
{
    public static partial class Journey04
    {
        public static void Assets()
        {
            Begin();
            var mat=new Material(Shader.Find("Standard")){color=new Color(.32f,.56f,.45f)};
            AssetDatabase.CreateAsset(mat,AssetDatabase.GenerateUniqueAssetPath("Assets/SageTest.mat"));
            var go=new GameObject("Table");
            foreach(int side in new[]{-1,1})
            {
                var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.transform.SetParent(go.transform,false);
                obj.transform.localPosition=new Vector3(2+side*.4f,1.5f,3);
                obj.transform.localScale=new Vector3(.8f,.8f,1);
                obj.GetComponent<Renderer>().sharedMaterial=mat;
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,AssetDatabase.GenerateUniqueAssetPath("Assets/Table.prefab"));
            UnityEngine.Object.DestroyImmediate(go);
            int kind=UserFurniture.Category(prefab.name);
            Check(kind==1 && UserFurniture.Category("木椅")==0,"categories");
            var card=UserFurniture.Import(prefab,"双拼桌",kind,1);
            var sofa=UserFurniture.Import(prefab,"双人测试长凳",0,1,2,.42f);
            var seats=FurnitureStations.Profile(sofa.key);
            Check(seats.count==2 && Mathf.Abs(seats.spacing-.8f)<.001f && seats.height==.42f,"custom seat");
            var key=card.key;
            Check(card.picture && card.mesh.subMeshCount==2 && card.materials.All(m=>m==mat),"card mesh and materials");
            Check(Math.Abs(card.mesh.bounds.min.y)<.001f && card.mesh.bounds.center.x<.001f,"pivot");
            w.ChangeMode(NaRoomWindow.Mode.Furniture);w.SetBrush(card);Shot("AssetReady");Click(new Vector3(3,0,2));
            Check(d.plan.decor.Single().model==key,"placement");Undo.PerformUndo();Check(d.plan.decor.Count==0,"undo");
            Undo.PerformRedo();Check(d.plan.decor.Single().model==key,"redo");
            w.ChangeMode(NaRoomWindow.Mode.Finish);Set("finishPart",0);Set("customCoat",mat);Set("textureAngle",90);Set("repeatMM",500);
            Shot("UserMat");Click(new Vector3(4,0,3));
            var room=d.plan.rooms.First().id;var finish=d.plan.FinishAt(Part.Floor,room);
            Check(finish.repeat==500 && finish.angle==90,"tiling");
            var floor=d.owned.First(x=>x.name=="Floor "+room);
            var mesh=floor.GetComponent<MeshFilter>().sharedMesh;
            var rend=floor.GetComponent<MeshRenderer>();
            var slot=Array.IndexOf(rend.sharedMaterials,mat);Check(slot>=0,"custom material");
            foreach(int index in mesh.GetTriangles(slot))
            {
                var p=floor.transform.TransformPoint(mesh.vertices[index]);
                Check(Vector2.Distance(mesh.uv[index],new Vector2(-p.z,p.x)*2)<.002f,"90 degree texture");
            }
            var dest=AssetDatabase.GenerateUniqueAssetPath("Assets/Imported04.unity");
            Check(w.SaveDesign(()=>dest),"save");
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            FurnitureCard.Invalidate();Check(w.OpenDesign(dest),"reopen");
            d=SceneBuilder.Active();SceneBuilder.Apply(d,d.plan,"regenerate");
            Check(d.plan.decor.Single().model==key && FurnitureCard.Get(key).picture,"missing thumbnail");
            Check(d.owned.Last().GetComponent<Renderer>().sharedMaterials.All(m=>m==mat),"rebuilt materials");
            Call("EditingView",view,false);
            view.LookAt(new Vector3(3,0,2.4f),Quaternion.Euler(45,20,0),4,false,true);
            Shot("UserAssets");
            Debug.Log("VQA PASS imported prefab, category, 2 submeshes, thumbnail, paint, 90deg UV, undo redo reload rebuild");
        }
    }
}