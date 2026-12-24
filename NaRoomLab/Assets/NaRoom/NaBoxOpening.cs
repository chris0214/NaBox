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
#if UDONSHARP || COMPILER_UDONSHARP
        [UdonSynced]
#endif
        public bool opened;
        private float phase;

        private void Start()
        {
            phase=opened?1f:0f;
            Pose();
        }

#if UDONSHARP || COMPILER_UDONSHARP
        public override void Interact()
        {
            if(shared && !Networking.IsOwner(gameObject))
                Networking.SetOwner(Networking.LocalPlayer,gameObject);
            if(shared && !Networking.IsOwner(gameObject))return;
            opened=!opened;
            if(shared)RequestSerialization();
        }
        // Synchronize the destination only. Late joiners converge to the
        // same pose without streaming a transform for each leaf.
        public override void OnDeserialization() { Pose(); }
#else
        public void Interact(){opened=!opened;}
        private void OnMouseDown(){Interact();}
#endif
        private void Update()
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
            if(second!=null)
            {
                second.localPosition=restB+Vector3.right*(travel*t);
                second.localRotation=Quaternion.Euler(0,-angle*t,0);
            }
        }
    }
}
