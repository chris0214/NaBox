using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace NaRoom
{
    public static class ShipCheck
    {
        static int count, meshes, mats, total;
        static void Check(bool b,string why) {if(!b)throw new InvalidOperationException("SHIP "+why);}
        static void Validate(string path)
        {
            var scene=SceneManager.GetActiveScene();
            Check(scene.path==path && SceneBuilder.Active()!=null,"No plan at "+path);
            foreach(var root in scene.GetRootGameObjects())
            {
                foreach(var tr in root.GetComponentsInChildren<Transform>(true))
                    Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject)==0,path+" missing script "+tr.name);
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    Check(filter.sharedMesh!=null,path+" missing mesh "+filter.name);
                    meshes++;
                }
                foreach(var rend in root.GetComponentsInChildren<MeshRenderer>(true))
                foreach(var mat in rend.sharedMaterials)
                {
                    Check(mat && mat.shader && mat.shader.isSupported && !mat.shader.name.Contains("InternalError"),path+" bad material "+rend.name);
                    mats++;
                }
            }
        }
        public static void Run()
        {
            Check(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/Importer/Assets"),"import lab only");
            ShaderUtil.allowAsyncCompilation=false;
            NaRoomWindow.Designs();
            var w=EditorWindow.GetWindow<NaRoomWindow>();
            var homes=((ValueTuple<string,string>[])typeof(NaRoomWindow).GetField("Homes",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null));
            Check(homes.Length==10,"picker count");
            foreach(var h in homes)Check(NaRoomWindow.SamplePath(h.Item2)=="Assets/NaRoom/Samples/"+h.Item2+".unity","picker "+h.Item2);
            foreach(var f in Directory.GetFiles("Assets/NaRoom/Samples","*.unity").OrderBy(t=>t))
            {
                string path=f.Replace('\\','/');
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                Check(NaRoomWindow.ExamplePath(path) && w.OpenDesign(path),"load "+path);
                Validate(path);
                var d=SceneBuilder.Active();
                Check(!w.SaveDesign(()=>path),"could overwrite "+path);
                var docs=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<NaRoomDocument>(true)).ToArray();
                int expected=docs.Sum(doc=>doc.plan.fixtures.Count(a=>a.kind==FixtureKind.Window || a.kind==FixtureKind.Door && a.style!=0));
                int updated=SceneBuilder.UpgradeOpenings();
                Check(expected==updated,"migration count "+path);
                Validate(path);
                Check(docs.Sum(doc=>doc.openingParts.OfType<NaBoxOpening>().Count())==expected,"controller count "+path);
                total+=updated;
                Debug.Log("SHIP upgraded "+path+" "+updated);
                SceneBuilder.Apply(d,d.plan,"Import test");
                Validate(path);
                if(path.EndsWith("NaRoomTimberDuplex.unity"))
                {
                    var flight=d.plan.fixtures.First(a=>a.kind==FixtureKind.Stairs);
                    foreach(bool top in new[]{true,false})Check(NaRoomWindow.Grips(d.plan,flight,top).Count(g=>g.kind==NaRoomWindow.GripKind.Rotate)==1,"missing grip");
                    string save="Assets/CheckCopy.unity";
                    Check(w.SaveDesign(()=>save),"save failed");
                    EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                    Check(w.OpenDesign(save) && !NaRoomWindow.ExamplePath(save),"reopen copy");Validate(save);
                }
                Debug.Log("SHIP checked "+path);
                count++;
            }
            Check(count==25 && meshes>0 && mats>0,"empty");
            Debug.Log($"SHIP PASS scenes={count} openings={total} picker={homes.Length} protected=25 meshes={meshes} materials={mats} save/reopen 2D/3D");
        }
    }
}
