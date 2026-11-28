using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Keeps a comet tail pointing away from the Sun while turning to face the camera.
    /// </summary>
    [DefaultExecutionOrder(1001)]
    public class TailBillboard : MonoBehaviour
    {
        public Vector3 sunPosition = Vector3.zero;
        Camera cam;

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector3 axis = (transform.position - sunPosition).normalized;
            Vector3 toCam = Vector3.ProjectOnPlane(cam.transform.position - transform.position, axis);
            if (toCam.sqrMagnitude < 1e-4f) return;
            // Up points back toward the nucleus, so the bright end of the tail texture sits at the comet.
            transform.rotation = Quaternion.LookRotation(-toCam, -axis);
        }
    }
}
