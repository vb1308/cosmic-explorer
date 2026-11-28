using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>Always turns to face the camera (used for the black hole's glowing ring).</summary>
    [DefaultExecutionOrder(1001)]
    public class Billboard : MonoBehaviour
    {
        Camera cam;

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, cam.transform.up);
        }
    }
}
