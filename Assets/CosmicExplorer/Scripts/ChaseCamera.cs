using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Third-person camera behind the ship. When "focus" is set (while reading an
    /// info card), it swings round so the planet or constellation fills the view.
    /// </summary>
    public class ChaseCamera : MonoBehaviour
    {
        public ShipController ship;
        public Vector3 offset = new Vector3(0f, 3.2f, -13f);
        public float followSharpness = 14f;
        public float lookSharpness = 9f;
        public float baseFov = 60f;
        public float boostFov = 78f;

        [HideInInspector] public Transform focus;
        [HideInInspector] public float focusDistance = 20f;

        Camera cam;

        void Awake() { cam = GetComponent<Camera>(); }

        /// <summary>Jump straight to the normal chase position (after a warp).</summary>
        public void Snap()
        {
            if (!ship) return;
            transform.position = ship.transform.TransformPoint(offset);
            transform.rotation = Quaternion.LookRotation(ship.transform.forward, ship.transform.up);
        }

        [HideInInspector] public float extraFov;
        [HideInInspector] public bool cinematic;
        [HideInInspector] public bool photoMode;
        float photoYaw, photoPitch = 15f, photoDist = 16f;

        public void StartPhotoMode()
        {
            photoMode = true;
            photoYaw = ship.transform.eulerAngles.y + 180f;
            photoPitch = 15f;
            photoDist = 16f;
        }
        [HideInInspector] public Vector3 cinematicPos;
        [HideInInspector] public Transform cinematicLook;

        public void SnapCinematic()
        {
            transform.position = cinematicPos;
            Vector3 look = cinematicLook ? cinematicLook.position : ship.transform.position;
            transform.rotation = Quaternion.LookRotation(look - cinematicPos, Vector3.up);
        }

        void LateUpdate()
        {
            if (!ship) return;
            Transform t = ship.transform;
            float dt = Time.deltaTime;

            Vector3 desiredPos;
            Quaternion desiredRot;

            if (photoMode)
            {
                Vector2 m = GameInput.MouseDelta() * 2f;
                photoYaw += m.x;
                photoPitch = Mathf.Clamp(photoPitch - m.y, -80f, 80f);
                if (GameInput.Held(KeyCode.W)) photoDist = Mathf.Max(5f, photoDist - 20f * dt);
                if (GameInput.Held(KeyCode.S)) photoDist = Mathf.Min(120f, photoDist + 20f * dt);
                Vector3 p = t.position + Quaternion.Euler(photoPitch, photoYaw, 0f) * Vector3.back * photoDist;
                transform.position = Vector3.Lerp(transform.position, p, 1f - Mathf.Exp(-10f * dt));
                transform.rotation = Quaternion.LookRotation(t.position - transform.position, Vector3.up);
                return;
            }
            if (cinematic)
            {
                desiredPos = cinematicPos;
                Vector3 lookAt = cinematicLook ? cinematicLook.position : t.position;
                desiredRot = Quaternion.LookRotation(lookAt - transform.position, Vector3.up);
                transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-2f * dt));
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, 1f - Mathf.Exp(-6f * dt));
                return;
            }
            if (focus)
            {
                Vector3 toFocus = (focus.position - t.position).normalized;
                desiredPos = t.position - toFocus * focusDistance + t.up * (focusDistance * 0.25f);
                desiredRot = Quaternion.LookRotation(focus.position - desiredPos, t.up);
            }
            else
            {
                desiredPos = t.TransformPoint(offset);
                desiredRot = Quaternion.LookRotation(t.position + t.forward * 40f - desiredPos, t.up);
            }

            transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-followSharpness * dt));
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, 1f - Mathf.Exp(-lookSharpness * dt));

            if (cam)
            {
                float targetFov = (ship.Boosting ? boostFov : baseFov) + extraFov;
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-4f * dt));
            }
        }
    }
}
