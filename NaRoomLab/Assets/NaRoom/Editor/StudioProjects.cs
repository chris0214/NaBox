using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using U=NaRoom.StudioUI;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        static readonly (string label,string scene)[] Homes={
            ("现代公寓  ·  一层","NaRoomModernFlat"),
            ("原木复式  ·  两层","NaRoomTimberDuplex"),
            ("美式独栋  ·  两层","NaRoomAmericanHouse"),
            ("江南住宅  ·  两层","NaRoomJiangnanResidence"),
            ("圆弧客厅  ·  带阳台","NaRoomCurveHouse"),
            ("弧形落地窗  ·  自动屋顶","NaRoomCurveGlass"),
            ("家具样板  ·  三间房","NaRoomFurniture"),
            ("日式庭院  ·  错层与退台","NaRoomKyotoStep"),
            ("中式内院  ·  多屋顶","NaRoomCourtyardDebug"),
            ("弧墙复式  ·  斜墙与楼梯","NaRoomDebugVilla")
        };
        internal static string SamplePath(string scene)
        {
            // The project keeps legacy paths. The distributable stays in one folder.
            var packaged="Assets/NaRoom/Samples/"+scene+".unity";
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(packaged)?packaged:"Assets/"+scene+".unity";
        }

        bool projectPicker;
        string knownScene;
        bool builtIn;
        bool IsTemplate
        {
            get
            {
                string path=target.gameObject.scene.path;
                if(knownScene!=path){knownScene=path;builtIn=ExamplePath(path);}
                return builtIn;
            }
        }
        Vector2 projectScroll;

        [MenuItem("工具/NaRoom/打开设计或样板")]
        public static void Designs()
        {
            OpenStudio();
            var window=GetWindow<NaRoomWindow>();
            window.projectPicker=true;
            window.Focus();window.Repaint();
        }

        public static void LaunchTimber()
        {
            EditorApplication.delayCall+=()=>{
                OpenStudio();
                GetWindow<NaRoomWindow>().OpenDesign(SamplePath("NaRoomTimberDuplex"));
            };
        }

        void ProjectPanel()
        {
            U.Fill(new Rect(0,0,position.width,position.height),U.Navy);
            projectScroll=EditorGUILayout.BeginScrollView(projectScroll);
            GUILayout.BeginHorizontal();GUILayout.Space(12);GUILayout.BeginVertical();
            GUILayout.Space(10);
            if(U.Action("退出设计，返回 Unity"))ExitDesign();
            U.Title("NaRoom   /   我的设计");
            if(target && U.Action("‹  继续编辑当前户型"))projectPicker=false;
            if(target && U.Action("在当前场景另建一栋",true,38))
                EditorApplication.delayCall+=()=>{if(this)PlaceTemplate(null,"新建筑");};
            if(target)U.Note("先放一个 4 × 4 米房间，再拖墙调整。");
            if(U.Action("新建空白场景",!target,38)) QueueScene("");
            if(U.Action("打开已保存的设计…"))
            {
                string file=EditorUtility.OpenFilePanel("打开当前工程里的设计",Application.dataPath,"unity");
                if(!string.IsNullOrEmpty(file))
                {
                    var path=FileUtil.GetProjectRelativePath(file);
                    if(string.IsNullOrEmpty(path) || !path.StartsWith("Assets/",StringComparison.OrdinalIgnoreCase))
                        error="请选择当前工程 Assets 里的场景。";
                    else QueueScene(path);
                }
            }
            U.Line();U.Title("从住宅样板开始");
            U.Note("第一次建议选现代公寓。");
            U.Note("放入会保留当前场景。打开样板会切换场景。");
            foreach(var item in Homes)
                {
                U.Title(item.label);
                int use=U.Options(new[]{"放入当前场景","打开样板"},-1,2);
                if(use==0)EditorApplication.delayCall+=()=>{if(this)PlaceTemplate(SamplePath(item.scene),item.label.Split(' ')[0]);};
                if(use==1)QueueScene(SamplePath(item.scene));
            }
            if(!target)
            {
                U.Line();
                if(U.Action("在当前场景里画房间")){projectPicker=false;StartPlan(false);}
                if(U.Action("在当前场景放入一室一厅")){projectPicker=false;StartPlan(true);}
            }
            if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Warning);
            GUILayout.EndVertical();GUILayout.Space(12);GUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();
        }

        // Never switch scenes half way through a GUILayout pass.
        void QueueScene(string path)
        {
            EditorApplication.delayCall+=()=>{if(this)OpenDesign(path);};
        }

        internal bool OpenDesign(string path)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null ||
                dragging || lifting || wallOffer!=null || stagingPart || swapCard)
            {error="请先结束编辑或退出播放，再切换设计。";return false;}
            if(path!="" && (!path.StartsWith("Assets/",StringComparison.OrdinalIgnoreCase) ||
                !AssetDatabase.LoadAssetAtPath<SceneAsset>(path)))
            {error="未找到场景，请从工程里重新选择。";return false;}
            var active=SceneManager.GetActiveScene();
            if(target && active.isDirty && ExamplePath(active.path))
            {
                if(SceneManager.sceneCount!=1){error="请先另存样板并处理其他打开的场景。";return false;}
                int choice=EditorUtility.DisplayDialogComplex("切换设计","当前样板有修改，是否保存为副本？","另存副本","取消","放弃修改");
                if(choice==1 || choice==0 && !SaveDesign(PickDesignPath))return false;
            }
            else if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return false;
            if(path=="")EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,NewSceneMode.Single);
            else EditorSceneManager.OpenScene(path);
            projectPicker=false;
            isolate=true;hideRoof=sectionView=false;cutaway=true;
            Refresh();
            if(path=="")StartPlan(false);
            else if(target){ChangeMode(Mode.Smart);Frame(true);}
            else error="此场景没有户型。可以在当前场景里画房间。";
            Repaint();
            return target;
        }
    }
}
