using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NaRoom
{
    public static partial class SceneBuilder
    {
        internal static int EnableOpenings(Layout plan)
        {
            int count=0;
            for(int i=0;i<plan.fixtures.Count;i++)
            {
                var f=plan.fixtures[i];
                if(!f.Frame || f.fixedPanel || f.kind==FixtureKind.Door && f.style==0)continue;
                if(!f.interactive && f.craft==Craft.Kyoto)f.sliding=true;
                f.interactive=true;
                plan.fixtures[i]=f;
                count++;
            }
            return count;
        }

        // Upgrade only on request. Never rewrite the template asset or other loaded scenes.
        internal static int UpgradeOpenings()
        {
            GuardScene();
            var docs=SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(g=>g.GetComponentsInChildren<NaRoomDocument>(true))
                .Where(d=>d.output && d.plan.fixtures.Any(f=>f.Frame && !f.fixedPanel &&
                    (f.kind==FixtureKind.Window || f.style>0))).ToArray();
            foreach(var doc in docs)GuardOwnership(doc);
            if(docs.Length==0)return 0;
            int count=0;
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            try
            {
                foreach(var doc in docs)
                {
                    var plan=JsonUtility.FromJson<Layout>(JsonUtility.ToJson(doc.plan));
                    count+=EnableOpenings(plan);
                    BuildLevel(doc,plan,"更新本场景门窗交互");
                }
                Undo.CollapseUndoOperations(group);
            }
            catch {Undo.RevertAllDownToGroup(group);throw;}
            return count;
        }
    }

    public sealed partial class NaRoomWindow
    {
        [MenuItem("工具/NaRoom/更新本场景门窗交互")]
        public static void UpdateSceneOpenings()
        {
            var editors=Resources.FindObjectsOfTypeAll<NaRoomWindow>();
            try
            {
                if(editors.Any(w=>w.dragging || w.lifting || w.stagingPart || w.swapCard || w.inserting!=null || w.movingHouse))
                    throw new LayoutError("请先完成当前拖动或放置。");
                int count=SceneBuilder.UpgradeOpenings();
                var message=count==0?"没有需要更新的门窗。":"已更新 "+count+" 处门窗，可按 Ctrl+Z 撤销。";
                foreach(var w in editors)
                {
                    w.ChangeMode(Mode.Smart);
                    w.Refresh();
                    w.hint=message;
                }
                SceneView.lastActiveSceneView?.ShowNotification(new GUIContent(message));
                Debug.Log("NaRoom · "+message);
            }
            catch(Exception ex)
            {
                foreach(var w in editors){w.error=ex.Message;w.Repaint();}
                SceneView.lastActiveSceneView?.ShowNotification(new GUIContent(ex.Message));
                Debug.LogWarning("NaRoom · "+ex.Message);
            }
        }
    }
}
