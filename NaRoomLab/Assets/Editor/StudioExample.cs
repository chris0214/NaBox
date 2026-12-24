using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NaRoom
{
    // Sample generation and capture stay in the lab, outside the tool folder.
    public static class StudioExample
    {
        public const string Path="Assets/NaRoomCutStudio.unity";

        static Layout Design()
        {
            var p=new Layout().Split(false,0,0,6000).Split(true,6000,0,2000)
                .Split(false,2000,6000,10000).Split(true,10000,2000,6000)
                .Split(false,6000,10000,0).Split(true,0,6000,0)
                .Split(true,7000,2000,6000);
            p=p.Door(p.walls.Single(w=>w.Shared).id,4000,1200);
            // A low stepped bench, a screen with a through-window and a side table.
            p=p.Box(700,700,3300,2400,420).Box(700,2400,3300,2800,210);
            p=p.Box(900,4750,3600,5050,2260);
            p=p.Cut(p.solids.Last().source,2,1250,3250,760,1920);
            p=p.Box(8400,4850,9600,5600,780);
            int front=p.walls.Single(w=>!w.vertical && w.line==0).id;
            int back=p.walls.Single(w=>!w.vertical && w.line==6000 && w.a==7000).id;
            p=p.SetCut(new Cutout{host=front,wall=true,axis=2,positive=false,left=1400,right=3900,bottom=800,top=2200});
            return p.SetCut(new Cutout{host=back,wall=true,axis=2,positive=false,left=7500,right=9500,bottom=1100,top=2100,depth=100});
        }

        public static void Capture()
        {
            if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"))
                throw new InvalidOperationException("Batch lab only");
            if(!File.Exists(Path))
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
                SceneBuilder.New(Design());
                var cam=Camera.main;
                cam.transform.position=new Vector3(3.5f,1.62f,4);
                cam.transform.rotation=Quaternion.Euler(0,90,0);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.43f,.49f,.58f);
                var sun=Object.FindObjectOfType<Light>();
                if(sun) {sun.intensity=.8f;sun.shadowStrength=.5f;sun.transform.rotation=Quaternion.Euler(53,-35,0);}
                if(!EditorSceneManager.SaveScene(scene,Path)) throw new IOException("Could not save sample");
            }
            EditorSceneManager.OpenScene(Path);
            var doc=SceneBuilder.Active();
            if(!doc || doc.plan.rooms.Count!=2 || doc.plan.rooms.Sum(r=>r.Area)!=52000000 ||
                doc.plan.solids.Count!=4 || doc.plan.cuts.Count!=3)
                throw new InvalidOperationException("Sample was changed. It has not been overwritten.");
            foreach(var g in doc.ceilings) g.GetComponent<Renderer>().enabled=false;
            var camera=Camera.main;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.075f,.128f,.175f);
            camera.orthographic=true;
            const int w=960,h=740;
            var previous=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var image=new Texture2D(w*2,h,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;
                for(int i=0;i<2;i++)
                {
                    var sun=Object.FindObjectOfType<Light>();
                    if(sun) sun.shadowStrength=i==0?0:.45f;
                    foreach(var go in doc.owned)
                        if(go.name.StartsWith("Lintel ")) go.GetComponent<Renderer>().enabled=i!=0;
                    camera.orthographicSize=i==0?4.55f:5.3f;
                    if(i==0) camera.transform.SetPositionAndRotation(new Vector3(5,15,3),Quaternion.Euler(90,0,0));
                    else
                    {
                        camera.transform.position=new Vector3(10.8f,18,-7);
                        camera.transform.LookAt(new Vector3(4.7f,1.35f,3.2f));
                    }
                    camera.Render();
                    RenderTexture.active=rt;
                    image.ReadPixels(new Rect(0,0,w,h),w*i,0);
                }
                image.Apply();
                File.WriteAllBytes("Logs/NaRoom-CutStudio.png",image.EncodeToPNG());
                Debug.Log("NaRoom QA STUDIO PASS L 40 + 12 m2, 4 hosts, 3 editable cuts: "+SystemInfo.graphicsDeviceName);
            }
            finally
            {
                camera.targetTexture=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(image);
            }
        }
    }
}
