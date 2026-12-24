using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NaRoom
{
    public static class SeatingDemo
    {
        const string Scene="Assets/NaRoomSeats.unity";
        [MenuItem("工具/NaRoom/构件样板/写实沙发与座椅")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene);
            NaRoomWindow.OpenStudio();
            var win=EditorWindow.GetWindow<NaRoomWindow>();
            win.ChangeMode(NaRoomWindow.Mode.Furniture);
            win.Frame(false);
            var view=SceneView.lastActiveSceneView;
            if(view) view.LookAtDirect(new Vector3(7,.7f,2.7f),Quaternion.Euler(43,-10,0),Mathf.Max(5.1f,8.5f/view.camera.aspect));
        }
        public static void Launch()=>EditorApplication.delayCall+=Open;

        internal static readonly string[] Models={"Sofa_01","sofa_02","sofa_03","painted_wooden_sofa","mid_century_lounge_chair"};
        static Furnishing F(string key,int x,int z,int yaw=0,int y=0,int scale=1000)
            => FurnitureCard.Get(key).Pieces().First().Placed(x,y,z,yaw,scale);
        static Layout Make()
        {
            var plan=new Layout().Add(0,0,14000,5400);
            int room=plan.rooms[0].id;
            plan=plan.Decorate(new Finish{room=room,part=Part.Floor,material="Oak",repeat=1800})
                .Decorate(new Finish{room=room,part=Part.Wall,material="Plaster",repeat=1200});
            var trim=Fixture.Make(FixtureKind.Skirt);trim.anchor=room;trim.craft=Craft.Classical;
            plan=plan.SetFixture(trim);
            var wall=plan.walls.Single(w=>!w.vertical && w.line==5400);
            var front=plan.walls.Single(w=>!w.vertical && w.line==0);
            for(int i=0;i<4;i++)
            {
                int x=1750+i*3500;
                var window=Fixture.Make(FixtureKind.Window,2);window.craft=Craft.Classical;
                window.count=3;window.rows=2;
                plan=plan.PlaceFrame(window,wall.id,x,2270,1250,1190);
                var door=Fixture.Make(FixtureKind.Door,0);door.craft=Craft.Classical;
                plan=plan.PlaceFrame(door,front.id,x,2760,2410,0);
                plan=plan.Furnish(new[]{F(Models[i],x,4300),F("carpet",x,2740,0,0,910)});
            }
            return plan.Furnish(new[]{F("reading",2880,4100),F("reading",6690,4290),
                F("reading",10260,4360),F("mid_century_lounge_chair",3920,2830,-55),
                F("pedestal",5310,2600,0,16,650),F("tea",5310,2600,0,513,750),
                F("painted_wooden_cabinet_02",13360,2020,65),F("reading",540,4090)});
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            ShaderUtil.allowAsyncCompilation=false;
            string cardPath="Assets/NaRoom/Editor/Library/Heritage.asset";
            if(!File.Exists(cardPath))FurnitureCard.SaveGroup(cardPath,"皮革会客区",new[]{
                F("sofa_02",0,780),F("mid_century_lounge_chair",-1310,-490,-55),
                F("reading",1280,755),F("pedestal",40,-720,0,0,650),F("tea",40,-720,0,497,750)},2);
            var doc=EavesDemo.Create(Make());
            var cam=Camera.main;
            cam.transform.position=new Vector3(5.9f,1.2f,1.0f);cam.transform.LookAt(new Vector3(4.96f,.48f,3.75f));
            cam.fieldOfView=47;
            if(!File.Exists(Scene) && !EditorSceneManager.SaveScene(doc.gameObject.scene,Scene)) throw new IOException(Scene);
            EditorSceneManager.OpenScene(Scene);
            doc=SceneBuilder.Active();cam=Camera.main;
            foreach(var g in doc.ceilings) g.SetActive(false);
            var sun=UnityEngine.Object.FindObjectOfType<Light>();
            sun.transform.rotation=Quaternion.Euler(35,26,0);
            RenderSettings.ambientLight=new Color(.67f,.66f,.66f);
            for(int i=0;i<4;i++)
            {
                var card=FurnitureCard.Get(Models[i]);
                float x=1.75f+3.5f*i;
                cam.fieldOfView=36;
                cam.transform.position=new Vector3(x+(i==1?-.68f:.68f),1.22f,4.3f-card.mesh.bounds.size.x*1.46f);
                cam.transform.LookAt(new Vector3(x,.46f,4.26f));
                FurnitureDemo.Photo(cam,Models[i]);
            }
            cam.transform.position=new Vector3(5.96f,1.38f,.52f);cam.fieldOfView=46;
            cam.transform.LookAt(new Vector3(4.97f,.49f,3.70f));
            FurnitureDemo.Photo(cam,"LeatherSuite");
            foreach(var id in Models)
            {
                var c=FurnitureCard.Get(id);
                if(!c.picture || c.mesh.triangles.Length!=3*c.triangles || c.materials.Length!=1 ||
                    !c.materials[0].GetTexture("_MetallicGlossMap")) throw new Exception(id);
            }
            Debug.Log("NaRoom ART seating PASS "+doc.plan.decor.Count+" items, "+
                doc.plan.decor.Sum(m=>FurnitureCard.Get(m.model).triangles)+" tris");
        }
    }
}
