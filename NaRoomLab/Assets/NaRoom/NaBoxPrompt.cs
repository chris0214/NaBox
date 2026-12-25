#if !COMPILER_UDONSHARP && (UNITY_EDITOR || !UDONSHARP)
using UnityEngine;
#if UDONSHARP
using OpeningTarget=VRC.Udon.UdonBehaviour;
#else
using OpeningTarget=NaRoom.NaBoxOpening;
#endif
namespace NaRoom
{
    // One query per active camera, independent of the number of rooms.
    [DisallowMultipleComponent]
    public sealed class NaBoxPrompt : MonoBehaviour
    {
        Camera eye;
        OpeningTarget aim;
        readonly RaycastHit[] hits=new RaycastHit[24];
        static NaBoxPrompt walking;
        public static void Attach(Camera camera,bool walker)
        {
            if(!camera)return;
            var p=camera.GetComponent<NaBoxPrompt>();
            if(!p)p=camera.gameObject.AddComponent<NaBoxPrompt>();
            p.eye=camera;
            if(walker)walking=p;
        }
        public OpeningTarget Pick(Ray ray)
        {
            int n=Physics.RaycastNonAlloc(ray,hits,2.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
            if(n==hits.Length)return null;
            float best=float.PositiveInfinity;
            OpeningTarget selected=null;
            for(int i=0;i<n;i++)
            {
                var hit=hits[i];
                if(hit.distance>=best)continue;
#if UDONSHARP
                // In the editor's temporary walk camera use the backing Udon
                // program, not the disabled authoring proxy.
                var root=hit.collider.isTrigger?hit.transform:hit.transform.parent;
                var action=root?root.GetComponent<OpeningTarget>():null;
                if(action && (!(action.GetProgramVariable(nameof(NaBoxOpening.first)) is Transform leaf) ||
                    !leaf || leaf.parent!=root))action=null;
#else
                var action=hit.collider.GetComponentInParent<NaBoxOpening>();
#endif
                if(!action && hit.collider.isTrigger)continue;
                best=hit.distance;selected=action;
            }
            return selected;
        }
        void Update()
        {
            if(!eye || !eye.isActiveAndEnabled || walking && walking!=this){aim=null;return;}
            var ray=eye.ViewportPointToRay(new Vector3(.5f,.5f,0));
            aim=Pick(ray);
            if(Input.GetKeyDown(KeyCode.E))
            {
                if(aim)aim.Interact();
            }
#if !UDONSHARP
            else if(Input.GetMouseButtonDown(0))
            {
                var clicked=Pick(eye.ScreenPointToRay(Input.mousePosition));
                if(clicked)clicked.Interact();
            }
#endif
        }
        void OnGUI()
        {
            if(!aim || !eye || !eye.isActiveAndEnabled || walking && walking!=this)return;
            var rect=new Rect(Screen.width*.5f-65,Screen.height*.5f+23,130,31);
            var old=GUI.color;
            GUI.color=new Color(.04f,.09f,.13f,.94f);
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;
#if UDONSHARP
            bool opened=aim.GetProgramVariable(nameof(NaBoxOpening.opened)) is true;
            bool window=aim.GetProgramVariable(nameof(NaBoxOpening.isWindow)) is true;
#else
            bool opened=aim.opened,window=aim.isWindow;
#endif
            GUI.Label(rect,"E   "+(opened?"关闭":"打开")+(window?"窗户":"门"),
                new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=15,normal={textColor=Color.white}});
            GUI.color=old;
        }
    }
}
#endif
