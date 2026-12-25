using UnityEngine;
#if UDONSHARP || COMPILER_UDONSHARP
using UdonSharp;
using VRC.SDKBase;
#endif

namespace NaRoom
{
#if UDONSHARP || COMPILER_UDONSHARP
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class NaBoxOpening : UdonSharpBehaviour
#else
    public class NaBoxOpening : MonoBehaviour
#endif
    {
        public Transform first;
        public Transform second;
        public Vector3 restA;
        public Vector3 restB;
        public float travel;
        public float angle;
        public float duration=.55f;
        public bool shared=true;
        public bool fixedSecond;
        public bool isWindow;
#if UDONSHARP || COMPILER_UDONSHARP
        [UdonSynced] private bool networkOpened;
        private bool pending;
#endif
        public bool opened;
        private float phase;

        private void Start()
        {
#if !UDONSHARP && !COMPILER_UDONSHARP
            NaBoxPrompt.Attach(Camera.main,false);
#endif
            phase=opened?1f:0f;
            Pose();
        }

#if UDONSHARP || COMPILER_UDONSHARP
        public override void Interact(){ToggleOpening();}
        public void ToggleOpening()
        {
            if(shared && !Networking.IsOwner(gameObject))
                Networking.SetOwner(Networking.LocalPlayer,gameObject);
            if(shared && !Networking.IsOwner(gameObject))return;
            opened=!opened;
            if(shared)
            {
                networkOpened=opened;
                RequestSerialization();
            }
            Animate();
        }
        // Synchronize the destination only. Late joiners converge to the
        // same pose without streaming a transform for each leaf.
        public override void OnDeserialization()
        {
            if(!shared)return;
            opened=networkOpened;
            Animate();
        }

        // No per-frame Udon event for idle windows. Rapid clicks only change
        // the destination, never enqueue a second animation loop.
        private void Animate()
        {
            if(pending || phase==(opened?1f:0f))return;
            pending=true;
            SendCustomEventDelayedFrames(nameof(_StepOpening),1);
        }
        public void _StepOpening()
        {
            pending=false;
            Advance();
            Animate();
        }
#else
        public void Interact(){opened=!opened;enabled=true;}
        private void Update()
        {
            Advance();
            if(phase==(opened?1f:0f))enabled=false;
        }
#endif
        private void Advance()
        {
            float target=opened?1f:0f;
            if(phase==target)return;
            phase=Mathf.MoveTowards(phase,target,Time.deltaTime/Mathf.Max(.12f,duration));
            Pose();
        }
        private void Pose()
        {
            float t=phase*phase*(3f-2f*phase);
            if(first!=null)
            {
                first.localPosition=restA-Vector3.right*(travel*t);
                first.localRotation=Quaternion.Euler(0,angle*t,0);
            }
            if(second!=null && !fixedSecond)
            {
                second.localPosition=restB+Vector3.right*(travel*t);
                second.localRotation=Quaternion.Euler(0,-angle*t,0);
            }
        }
    }
}
