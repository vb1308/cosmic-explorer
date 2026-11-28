using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>Keeps the sky objects centred on the camera, like the star background.</summary>
    [DefaultExecutionOrder(1000)]
    public class SkyLayer : MonoBehaviour
    {
        Camera cam;

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam != null) transform.position = cam.transform.position;
        }
    }
}
