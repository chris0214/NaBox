#if UDONSHARP || COMPILER_UDONSHARP
using UdonSharp;
namespace NaRoom
{
    // The VRChat pointer resolves the collider's own GameObject.
    // A moving leaf forwards to one owner for both halves of the opening.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class NaBoxHandle : UdonSharpBehaviour
    {
        public NaBoxOpening opening;
        public override void Interact()
        {
            if(opening!=null)opening.ToggleOpening();
        }
    }
}
#endif
