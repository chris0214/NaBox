#if UNITY_EDITOR
using UnityEngine;

namespace NaRoom
{
    [AddComponentMenu("")]
    public sealed class NaRoomWalker : MonoBehaviour
    {
        CharacterController body;
        Camera eye;
        float yaw, pitch;

        public void Setup(Layout plan, Room room,float heading=0)
        {
            transform.position = new Vector3((room.x0+room.x1)*0.0005f,0.02f,(room.z0+room.z1)*0.0005f);
            body = gameObject.AddComponent<CharacterController>();
            body.height = 1.78f;
            body.center = Vector3.up*0.89f;
            body.radius = 0.23f;
            body.skinWidth = 0.025f;
            body.stepOffset = 0.12f;
            foreach (var d in plan.openings)
            {
                var w = plan.GetWall(d.wall);
                if (w.minus != room.id && w.plus != room.id) continue;
                var pos = w.vertical ? new Vector3(w.line,0,w.a+d.offset) : new Vector3(w.a+d.offset,0,w.line);
                Vector3 aim = pos*0.001f - transform.position;
                yaw = Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
                break;
            }
            yaw+=heading;
            var view = new GameObject("NaRoom · 视点");
            view.transform.SetParent(transform,false);
            view.transform.localPosition = Vector3.up*1.62f;
            eye = view.AddComponent<Camera>();
            eye.depth = 100;
            eye.nearClipPlane = 0.035f;
            eye.fieldOfView = 70;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0.65f,0.8f,0.9f);
            var fill = view.AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 9f; fill.intensity = 1.35f;
            transform.rotation = Quaternion.Euler(0,yaw,0);
        }

        void Update()
        {
            if (!body || !eye) return;
            if (Input.GetKeyDown(KeyCode.Escape)) UnityEditor.EditorApplication.isPlaying = false;
            #if !UDONSHARP
            if(Input.GetKeyDown(KeyCode.E) && Physics.Raycast(eye.transform.position,eye.transform.forward,
                out var hit,2.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
            {
                var opening=hit.collider.GetComponentInParent<NaBoxOpening>();
                if(opening)opening.Interact();
            }
#endif
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxisRaw("Mouse X")*2.3f;
                pitch = Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*2.3f,-85,85);
            }
            transform.rotation = Quaternion.Euler(0,yaw,0);
            eye.transform.localRotation = Quaternion.Euler(pitch,0,0);
            float x = (Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0);
            float z = (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0);
            Step(x,z,Time.deltaTime);
        }

        public void Step(float x,float z,float seconds)
        {
            var move = Vector3.ClampMagnitude(transform.right*x+transform.forward*z,1)*2.0f;
            body.Move((move+Vector3.down*3f)*seconds);
        }

        void OnGUI()
        {
            GUI.Box(new Rect(12,12,440,29),"NaRoom   ·   WASD 移动   /   右键环视   /   Esc 退出"
#if !UDONSHARP
                +"   /   E 开关门窗"
#endif
            );
        }
    }
}
#endif
