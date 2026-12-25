#if UDONSHARP
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System;
using System.Linq;
using VRC.Udon;
namespace NaRoom
{
    public static class Upgrade05
    {
        public static void Run()
        {
            if(!Application.isBatchMode || !Application.dataPath.Replace('\\','/').EndsWith("/NaRoomLab/Assets"))
                throw new Exception("isolated batch lab only");
            EditorSceneManager.OpenScene("Assets/LegacyOpening04.unity");
            var d=SceneBuilder.Active();
            Debug.Log("VQA loaded "+d.openingParts.Count+" parts "+d.output.GetComponentsInChildren<NaBoxOpening>(true).Length+" old control");
            foreach(var ctrl in d.output.GetComponentsInChildren<NaBoxOpening>(true))
            {
                var backing=UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(ctrl);
                foreach(var c in ctrl.GetComponentsInChildren<Component>(true))
                    if(!d.openingParts.Contains(c))Debug.Log("VQA diff "+c+" is backing "+(c==backing)+" source "+backing?.programSource);
            }
            var foreign=d.output.GetComponentInChildren<NaBoxOpening>().gameObject.AddComponent<BoxCollider>();
            bool rejected=false;
            try {SceneBuilder.UpgradeOpenings();}catch(LayoutError){rejected=true;}
            if(!rejected || !foreign)throw new Exception("foreign component safety");
            UnityEngine.Object.DestroyImmediate(foreign);
            if(SceneBuilder.UpgradeOpenings()!=2)throw new Exception("legacy upgrade count");
            var handles=d.output.GetComponentsInChildren<NaBoxHandle>(true);
            if(handles.Length!=4 || handles.Any(h=>!h.opening || !h.GetComponent<UdonBehaviour>()))throw new Exception("no backing");
            Debug.Log("VQA PASS 0.4 plain -> 0.5 Worlds, old interactive door and window");
        }
    }
}
#endif
