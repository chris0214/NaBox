using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static class FurnitureDemo
    {
        const string FileName="Assets/NaRoomFurniture.unity";
        const string Library="Assets/NaRoom/Editor/Library/";
        [MenuItem("工具/NaRoom/构件样板/家具与组合")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(FileName);
            NaRoomWindow.OpenStudio();
            var win=EditorWindow.GetWindow<NaRoomWindow>();
            win.ChangeMode(NaRoomWindow.Mode.Furniture);
            win.Frame(false);
            var view=SceneView.lastActiveSceneView;
            if(view) view.LookAtDirect(new Vector3(9,.94f,2.7f),Quaternion.Euler(48,-12,0),Mathf.Max(5.65f,10.35f/view.camera.aspect));
        }
        public static void Launch()=>EditorApplication.delayCall+=Open;
        static Furnishing F(string key,int x,int z,int angle=0,int y=0,int scale=1000)
            => FurnitureCard.Get(key).Pieces().First().Placed(x,y,z,angle,scale);
        static FurnitureCard Set(string id,string title,int style,params Furnishing[] pieces)
        {
            var path=Library+id+".asset";
            return AssetDatabase.LoadAssetAtPath<FurnitureCard>(path) ??
                FurnitureCard.SaveGroup(path,title,pieces,style);
        }
        static void Suites()
        {
            Set("TeaSuite","围坐品茗",0,F("chinese_sofa",0,995),F("chinese_tea_table",0,-110),F("tea",0,-110,0,499),
                F("chinese_armchair",-1190,-295,-90),F("chinese_armchair",1190,-295,90));
            Set("Study","案头书房",0,F("writing",0,0),F("silk",550,0,0,833),F("chinese_stool",0,650));
            Set("Japan","和室茶席",1,F("tatami",-900,0),F("tatami",0,0),F("tatami",900,0),
                F("chabudai",0,0,0,60),F("tea",0,0,0,392),
                F("zaisu",-1020,0,-90,60),F("zaisu",1020,0,90,60),F("andon",-1100,635,0,60));
            Set("Sleep","和室寝具",1,F("futon",0,0),F("andon",-1130,821),F("andon",1130,821),F("byobu",0,1310));
            Set("Lounge","丝绒会客组",2,F("carpet",0,0),F("sofa",0,943),F("pedestal",0,-194,0,18,685),
                F("modern_arm_chair_01",-1230,-254,-72),F("reading",1350,899),F("modern_arm_chair_01",1230,-254,72));
            Set("Bedroom","软包卧室",2,F("bed",0,0),F("reading",1250,746),F("painted_wooden_cabinet_02",-1510,583));
        }
        static Layout Room()
        {
            var p=new Layout().Add(0,0,18000,5400).Split(true,6000,0,5400).Split(true,12000,0,5400);
            int i=0;
            foreach(var room in p.rooms.OrderBy(r=>r.x0).ToArray())
            {
                var craft=new[]{Craft.Jiangnan,Craft.Kyoto,Craft.Classical}[i];
                var front=p.walls.Single(w=>!w.vertical && w.line==0 && w.a==room.x0);
                var back=p.walls.Single(w=>!w.vertical && w.line==5400 && w.a==room.x0);
                var entry=Fixture.Make(FixtureKind.Door,0);entry.craft=craft;
                p=p.PlaceFrame(entry,front.id,front.a+3000,2830,2300,0);
                var window=Fixture.Make(FixtureKind.Window,2);window.craft=craft;
                window.count=3;window.rows=2;
                p=p.PlaceFrame(window,back.id,back.a+3000,3180,1460,890);
                var trim=Fixture.Make(FixtureKind.Skirt);trim.craft=craft;trim.anchor=room.id;
                p=p.SetFixture(trim).Decorate(new Finish{part=Part.Floor,room=room.id,repeat=1700,material=new[]{"Walnut","Cypress","Oak"}[i]})
                    .Decorate(new Finish{part=Part.Wall,room=room.id,repeat=1600,material="Plaster"});
                string asset=new[]{"TeaSuite","Japan","Lounge"}[i];
                var group=AssetDatabase.LoadAssetAtPath<FurnitureCard>(Library+asset+".asset");
                p=p.Furnish(group.Pieces().Select(f=>f.Placed(room.x0+3000,0,2760,0,1000)));
                i++;
            }
            foreach(int x in new[]{6000,12000})
            {
                var w=p.walls.Single(a=>a.vertical && a.line==x);
                p=p.SetCut(new Cutout{host=w.id,axis=0,wall=true,left=460,right=1660,bottom=0,top=2280,shape=Aperture.Arch});
            }
            return p.Furnish(new[]{
                F("moon",455,3470,-90),F("screen",5630,3460,90),F("writing",3000,4880),F("silk",3540,4880,0,833),
                F("kaidan",6500,3590,-90),F("byobu",11290,3720,90),F("andon",11070,1550),
                F("zabuton",9520,2120,0,60),F("zabuton",8520,2120,0,60),
                F("painted_wooden_cabinet_02",12700,4790,-34),F("painted_wooden_bench",15000,4880),
                F("painted_wooden_shelves",17430,4340,90)});
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            Suites();
            var doc=EavesDemo.Create(Room());
            var cam=Camera.main;
            cam.transform.position=new Vector3(11,12,-9);
            cam.transform.LookAt(new Vector3(9,0,2.7f));
            if(!File.Exists(FileName) && !EditorSceneManager.SaveScene(doc.gameObject.scene,FileName)) throw new IOException(FileName);
            EditorSceneManager.OpenScene(FileName);
            doc=SceneBuilder.Active();
            var all=FurnitureCard.All.ToArray();
            if(all.Any(c=>!c.picture || !c.Group && (!c.mesh || c.mesh.triangles.Length!=3*c.triangles))) throw new Exception("incomplete card");
            Debug.Log("NaRoom ART showroom "+doc.plan.decor.Count+" pieces "+
                doc.plan.decor.Sum(m=>FurnitureCard.Get(m.model).triangles)+" triangles, "+all.Length+" cards");
            foreach(var g in doc.ceilings)g.SetActive(false);
            EavesDemo.Backdrop(doc);
            EavesDemo.Take("Collection",new Vector3(9,1,2.7f),new Vector3(2.4f,15,-8.6f),4.97f,1800,840);
            cam=Camera.main;
            for(int i=0;i<3;i++)
            {
                float x=3+6*i;
                cam.orthographic=false;cam.transform.position=new Vector3(x+.35f,1.65f,.13f);
                cam.transform.LookAt(new Vector3(x,.62f,3.18f));cam.fieldOfView=61;
                Photo(cam,"Room"+i);
            }
            string lines=string.Join("\n",all.OrderBy(c=>c.style).ThenBy(c=>c.kind).Select(c=>c.title+"|"+c.key+"|"+c.triangles+"|"+c.source+"|"+c.style+"|"+c.kind));
            File.WriteAllText("Logs/Cards.txt",lines);
            Debug.Log("NaRoom ART gallery PASS");
        }
        internal static void Photo(Camera cam,string name)
        {
            var rt=RenderTexture.GetTemporary(1280,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var temp=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var prev=RenderTexture.active;
            try
            {
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                temp.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);temp.Apply();
                File.WriteAllBytes("Logs/"+name+".png",temp.EncodeToPNG());
            }
            finally {cam.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(temp);}
        }
    }
}
