using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Moves an object in a circle around a centre and spins it on its own axis.
    /// Orbits pause while the player is reading an info card or answering a quiz.
    /// </summary>
    public class Orbit : MonoBehaviour
    {
        public Transform center;
        public float radius;
        public float degreesPerSecond;
        public float angle;
        public float spinDegreesPerSecond;

        void Start() { Place(); }

        void Update()
        {
            float dt = GameManager.OrbitsPaused ? 0f : Time.deltaTime;
            angle += degreesPerSecond * dt;
            Place();
            if (spinDegreesPerSecond != 0f)
                transform.Rotate(Vector3.up, spinDegreesPerSecond * dt, Space.Self);
        }

        void Place()
        {
            if (radius <= 0f) return;
            Vector3 c = center ? center.position : Vector3.zero;
            float a = angle * Mathf.Deg2Rad;
            transform.position = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
        }
    }
}
