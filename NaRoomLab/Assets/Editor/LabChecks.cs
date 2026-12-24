using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NaRoom
{
    // Only in the independent lab. Never open or replace a user's scene from a menu.
    public static class LabChecks
    {
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("NaRoom QA FAIL "+message);
        }

        internal static void PrepareMaterials()
        {
            const string dir="Assets/NaRoom/Palette";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/NaRoom","Palette");
            void Make(string name, string hex)
            {
                string path=dir+"/"+name+".mat";
                if (File.Exists(path)) return;
                var m=new Material(Shader.Find("Standard"));
                ColorUtility.TryParseHtmlString("#"+hex,out var color);
                m.color=color;
                m.SetFloat("_Glossiness",.12f);
                if(name=="Glass")
                {
                    m.SetFloat("_Mode",3);
                    m.color=new Color(.54f,.83f,.93f,.22f);
                    m.SetOverrideTag("RenderType","Transparent");
                    m.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.One);
                    m.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetInt("_ZWrite",0);
                    m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.renderQueue=3000;
                }
                AssetDatabase.CreateAsset(m,path);
            }
            Make("Stone","D8E3EA"); Make("Sand","D5BA90"); Make("Mist","89ACBD");
            Make("Chalk","EEEDE8"); Make("Teal","498E8C");
            Make("Oak","BC7950"); Make("Iron","334954"); Make("Porcelain","F1E3CD");
            Make("Glass","92CCDC"); Make("Slate","3C626F"); Make("Brass","DCA960");
            AssetDatabase.SaveAssets();
        }

        static void CheckBody(NaRoomDocument doc, int line)
        {
            Require(doc && doc.output && doc.owned.All(g=>g && g.transform.parent==doc.output.transform),"lost object");
            Require(doc.plan.walls.Single(w=>w.Shared).line==line,"wall position");
            Require(doc.owned.Count==Block.Build(doc.plan).Count() && doc.owned.Count==doc.output.transform.childCount,"count");
            Require(doc.output.GetComponentsInChildren<Collider>().Length==doc.owned.Count,"collider count");
            Require(doc.owned.All(g=>g.GetComponent<MeshRenderer>().sharedMaterial!=null),"missing material");
            Physics.SyncTransforms();
            float x=line*.001f;
            Require(!Physics.CheckBox(new Vector3(x,1,2),new Vector3(.15f,.93f,.45f)),"door blocked");
            Require(Physics.CheckBox(new Vector3(x,2.5f,2),Vector3.one*.05f),"missing lintel");
            Require(Physics.CheckBox(new Vector3(x,1,1),Vector3.one*.05f),"missing wall");
        }

        static void CheckWalk(float x)
        {
            var go=new GameObject("Walk probe");
            try
            {
                go.transform.position=new Vector3(x-1,0.02f,2);
                var cc=go.AddComponent<CharacterController>();
                cc.height=1.78f; cc.radius=.23f; cc.skinWidth=.025f;
                cc.center=Vector3.up*.89f; cc.stepOffset=.12f;
                Physics.SyncTransforms();
                void Move(Vector3 dir,int steps)
                {
                    for(int i=0;i<steps;i++) cc.Move(dir*.05f-Vector3.up*.01f);
                }
                Move(Vector3.right,40);
                Require(go.transform.position.x>x+.8f,"walk forward");
                Move(Vector3.left,40);
                Require(go.transform.position.x<x-.8f,"walk back");
                Move(Vector3.back,20); Move(Vector3.right,40);
                Require(go.transform.position.x < x-.18f && go.transform.position.y>-.1f,"wall or floor leaked");
                Debug.Log("NaRoom QA T6 PASS crossed both ways, stopped at "+go.transform.position);
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void Preview(NaRoomDocument doc)
        {
            if (SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera=Camera.main;
            if (!camera) return;
            var old=camera.transform.position;
            var rot=camera.transform.rotation;
            var previous=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(1152,720,24);
            var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try
            {
                foreach(var go in doc.ceilings) go.GetComponent<Renderer>().enabled=false;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.105f,.16f,.21f);
                camera.orthographic=true;
                camera.orthographicSize=4.65f;
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.67f,.74f,.83f);
                var sun=Object.FindObjectOfType<Light>();
                if(sun) { sun.shadowStrength=.45f; sun.transform.rotation=Quaternion.Euler(57,-38,0); }
                camera.transform.position=new Vector3(10.5f,14f,-7f);
                camera.transform.LookAt(new Vector3(4,.95f,2));
                camera.fieldOfView=32;
                camera.targetTexture=rt;
                camera.Render();
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                image.Apply();
                File.WriteAllBytes("Logs/NaRoom.png",image.EncodeToPNG());
                Debug.Log("NaRoom QA D3D preview "+SystemInfo.graphicsDeviceName);
            }
            finally
            {
                foreach(var go in doc.ceilings) go.GetComponent<Renderer>().enabled=true;
                camera.targetTexture=null;
                camera.transform.SetPositionAndRotation(old,rot);
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(image);
            }
        }

        public static void Run()
        {
            Require(Application.isBatchMode && Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"),"lab only");
            PrepareMaterials();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            var doc=SceneBuilder.New(Layout.Sample());
            CheckBody(doc,5000);
            var chair=new GameObject("Hand placed chair");
            chair.transform.position=new Vector3(2,0,1);
            var shared=doc.plan.walls.Single(w=>w.Shared);
            SceneBuilder.Apply(doc,doc.plan.Push(shared.id,500),"推墙");
            CheckBody(doc,5500);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo(); CheckBody(doc,5000);
            Undo.PerformRedo(); CheckBody(doc,5500);
            var foreign=new GameObject("Protected child");
            foreign.transform.SetParent(doc.owned[0].transform);
            bool blocked=false;
            try { SceneBuilder.Apply(doc,doc.plan,"Guard"); }
            catch(LayoutError) { blocked=true; }
            Require(blocked && foreign && foreign.transform.parent==doc.owned[0].transform,"ownership");
            Object.DestroyImmediate(foreign);
            var extra=doc.owned[0].AddComponent<BoxCollider>();
            blocked=false;
            try { SceneBuilder.Apply(doc,doc.plan,"Guard"); }
            catch(LayoutError) { blocked=true; }
            Require(blocked && extra,"authored collider protected");
            Object.DestroyImmediate(extra);
            SceneBuilder.Apply(doc,doc.plan,"再生成");
            SceneBuilder.Apply(doc,doc.plan,"再生成");
            CheckBody(doc,5500);
            Require(chair && chair.transform.position==new Vector3(2,0,1),"moved furniture");
            Require(scene.GetRootGameObjects().Count(g=>g.name=="NaRoom · 白盒")==1,"duplicate output");
            var temp=AssetDatabase.GenerateUniqueAssetPath("Assets/NaRoomQA.unity");
            Require(EditorSceneManager.SaveScene(scene,temp),"save");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            EditorSceneManager.OpenScene(temp);
            doc=SceneBuilder.Active();
            CheckBody(doc,5500);
            Require(GameObject.Find("Hand placed chair").transform.position==new Vector3(2,0,1),"reload chair");
            Debug.Log("NaRoom QA T5 PASS undo redo, ownership, rebuild, scene reload, solids "+doc.owned.Count);
            CheckWalk(5.5f);
            scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            AssetDatabase.DeleteAsset(temp);
            doc=SceneBuilder.New(Layout.Sample());
            CheckBody(doc,5000);
            Camera.main.transform.position=new Vector3(2.5f,1.6f,2);
            Camera.main.transform.rotation=Quaternion.Euler(0,90,0);
            const string sample="Assets/NaRoomSample.unity";
            if (!File.Exists(sample)) Require(EditorSceneManager.SaveScene(scene,sample),"save sample");
            Preview(doc);
            Debug.Log("NaRoom QA PASS");
        }
    }
}
