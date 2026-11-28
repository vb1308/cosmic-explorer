using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Arcade space flight. W/S thrust, A/D strafe, mouse steers, Z/C roll, Shift boost.
    /// No physics engine: we move the transform directly and gently push the ship
    /// out of planets so it can never fly inside one.
    /// </summary>
    public class ShipController : MonoBehaviour
    {
        [Header("Speed")]
        public float cruiseSpeed = 70f;
        public float boostSpeed = 190f;
        public float strafeSpeed = 30f;
        public float acceleration = 2.2f;

        [Header("Steering")]
        public float mouseSensitivity = 2.0f;
        public float rollSpeed = 80f;
        public float turnSmoothing = 10f;

        [Header("Effects")]
        public Transform[] engineGlows;
        public TrailRenderer[] trails;

        [HideInInspector] public bool controlsEnabled = true;
        [HideInInspector] public bool autopilot;
        [HideInInspector] public Vector3 autoTarget;
        [HideInInspector] public float autoSpeed;

        public Vector3 Velocity { get; private set; }
        public float Speed => Velocity.magnitude;
        public bool Boosting { get; private set; }

        Vector2 turn;
        Vector3[] glowBaseScales;

        void Start()
        {
            glowBaseScales = new Vector3[engineGlows.Length];
            for (int i = 0; i < engineGlows.Length; i++)
                if (engineGlows[i]) glowBaseScales[i] = engineGlows[i].localScale;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float throttleFx;

            if (!controlsEnabled)
            {
                Velocity = Vector3.Lerp(Velocity, Vector3.zero, 3f * dt);
                turn = Vector2.zero;
                Boosting = false;
                throttleFx = 0.1f;
            }
            else if (autopilot)
            {
                Vector3 to = autoTarget - transform.position;
                if (to.sqrMagnitude > 1f)
                {
                    var look = Quaternion.LookRotation(to.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-2.2f * dt));
                }
                Boosting = autoSpeed > cruiseSpeed + 1f;
                float rateA = Boosting ? acceleration * 1.5f : acceleration;
                Velocity = Vector3.Lerp(Velocity, transform.forward * autoSpeed, 1f - Mathf.Exp(-rateA * dt));
                throttleFx = Boosting ? 1f : autoSpeed > 5f ? 0.6f : 0.15f;
            }
            else
            {
                Vector2 m = GameInput.MouseDelta() * mouseSensitivity;
                turn = Vector2.Lerp(turn, m, 1f - Mathf.Exp(-turnSmoothing * dt));
                float roll = (GameInput.Held(KeyCode.Z) ? 1f : 0f) - (GameInput.Held(KeyCode.C) ? 1f : 0f);
                transform.Rotate(-turn.y, turn.x, roll * rollSpeed * dt, Space.Self);

                float fwd = (GameInput.Held(KeyCode.W) ? 1f : 0f) - (GameInput.Held(KeyCode.S) ? 1f : 0f);
                float side = (GameInput.Held(KeyCode.D) ? 1f : 0f) - (GameInput.Held(KeyCode.A) ? 1f : 0f);
                Boosting = fwd > 0 && GameInput.Held(KeyCode.LeftShift);

                float target = fwd > 0 ? (Boosting ? boostSpeed : cruiseSpeed) : fwd * cruiseSpeed * 0.4f;
                Vector3 desired = transform.forward * target + transform.right * side * strafeSpeed;
                float rate = Boosting ? acceleration * 1.5f : acceleration;
                Velocity = Vector3.Lerp(Velocity, desired, 1f - Mathf.Exp(-rate * dt));
                throttleFx = fwd > 0 ? (Boosting ? 1f : 0.6f) : 0.2f;
            }

            ApplyGravity(dt);
            transform.position += Velocity * dt;
            PushOutOfBodies();
            UpdateEffects(throttleFx);
        }

        /// <summary>Warp: jump instantly to a new place, keeping some forward speed.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            Velocity = transform.forward * cruiseSpeed;
            foreach (var t in trails) if (t) t.Clear();
        }

        /// <summary>Used during the warp: shoot forward at high speed.</summary>
        public void SetVelocity(Vector3 v) { Velocity = v; }

        void ApplyGravity(float dt)
        {
            foreach (var d in Destination.All)
            {
                if (d.gravity <= 0f || !controlsEnabled) continue;
                Vector3 off = d.transform.position - transform.position;
                float dist = off.magnitude;
                float reach = d.bodyRadius * 12f;
                if (dist > reach || dist < 0.01f) continue;
                float k = d.gravity * Mathf.Pow(d.bodyRadius * 2f / Mathf.Max(dist, d.bodyRadius), 2f);
                Velocity += off / dist * k * dt;
            }
        }

        void PushOutOfBodies()
        {
            foreach (var d in Destination.All)
            {
                if (!d.solid) continue;
                Vector3 off = transform.position - d.transform.position;
                float r = d.SafeRadius;
                if (off.sqrMagnitude < r * r)
                {
                    Vector3 n = off.sqrMagnitude > 1e-6f ? off.normalized : Vector3.up;
                    transform.position = d.transform.position + n * r;
                    Velocity = Vector3.ProjectOnPlane(Velocity, n);
                }
            }
        }

        void UpdateEffects(float throttle)
        {
            for (int i = 0; i < engineGlows.Length; i++)
            {
                if (!engineGlows[i]) continue;
                float flicker = 1f + Mathf.Sin(Time.time * 40f + i) * 0.05f;
                engineGlows[i].localScale = Vector3.Lerp(engineGlows[i].localScale,
                    glowBaseScales[i] * (0.4f + throttle * 1.1f) * flicker, 10f * Time.deltaTime);
            }
            foreach (var t in trails)
                if (t) t.emitting = Speed > 15f;
        }
    }
}
