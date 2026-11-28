using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>Spins an object around its own up axis (planet rotation).</summary>
    public class Spin : MonoBehaviour
    {
        public float degreesPerSecond = 10f;
        public Vector3 axis = Vector3.up;

        void Update()
        {
            if (GameManager.OrbitsPaused) return;
            transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
