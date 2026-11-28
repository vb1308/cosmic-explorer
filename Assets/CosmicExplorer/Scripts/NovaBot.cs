using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Nova, the little robot guide. She is not always with the ship:
    /// she flies in for the intro and whenever Arjun explores a place, tells him about it,
    /// then flies away again.
    /// </summary>
    public class NovaBot : MonoBehaviour
    {
        public enum Mode { Hidden, BesideShip, BesideCamera, Follow }

        public Transform followTarget;
        public Vector3 followOffset = new Vector3(1.1f, 2.4f, 0.3f);

        public ShipController ship;
        public Vector3 shipOffset = new Vector3(3.0f, 1.6f, 0.5f);
        public Renderer[] eyes;
        public Color eyeColor = new Color(0.5f, 2.2f, 4f);
        public Transform halo;

        public Mode Current { get; private set; } = Mode.Hidden;
        bool leaving;
        Vector3 vel;
        Material[] eyeMats;
        Renderer[] all;
        float blink;

        void Awake()
        {
            all = GetComponentsInChildren<Renderer>(true);
            eyeMats = new Material[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) eyeMats[i] = eyes[i].material;
            SetVisible(false);
        }

        void SetVisible(bool v)
        {
            foreach (var r in all) r.enabled = v;
        }

        Vector3 OffscreenPoint()
        {
            var cam = Camera.main;
            if (cam == null) return transform.position;
            var c = cam.transform;
            return c.position + c.forward * 8f - c.right * 22f + c.up * 6f;
        }

        Vector3 TargetPoint()
        {
            var cam = Camera.main;
            if (Current == Mode.BesideCamera && cam != null)
            {
                var c = cam.transform;
                float t = Time.time;
                return c.position + c.forward * 6f - c.right * 4.3f - c.up * 0.6f + c.up * Mathf.Sin(t * 2f) * 0.15f;
            }
            if (Current == Mode.Follow && followTarget != null)
                return followTarget.TransformPoint(followOffset) + Vector3.up * Mathf.Sin(Time.time * 2.1f) * 0.15f;
            var st = ship.transform;
            return st.TransformPoint(shipOffset) + st.up * Mathf.Sin(Time.time * 2.1f) * 0.25f;
        }

        /// <summary>Fly in and hover beside the ship or beside the camera.</summary>
        public void Appear(Mode mode)
        {
            if (Current == Mode.Hidden)
            {
                transform.position = OffscreenPoint();
                vel = Vector3.zero;
                SetVisible(true);
            }
            Current = mode;
            leaving = false;
        }

        public void HideNow()
        {
            Current = Mode.Hidden;
            leaving = false;
            SetVisible(false);
        }

        /// <summary>Fly away off screen, then disappear.</summary>
        public void Leave()
        {
            if (Current != Mode.Hidden) leaving = true;
        }

        void LateUpdate()
        {
            if (Current == Mode.Hidden || ship == null) return;
            Vector3 target = leaving ? OffscreenPoint() : TargetPoint();
            if ((Current == Mode.BesideShip || Current == Mode.Follow) && (transform.position - target).sqrMagnitude > 900f && !leaving)
                transform.position = target;
            transform.position = Vector3.SmoothDamp(transform.position, target, ref vel, leaving ? 0.35f : 0.25f);
            if (leaving && (transform.position - target).sqrMagnitude < 4f)
            {
                Current = Mode.Hidden;
                leaving = false;
                SetVisible(false);
                return;
            }

            bool talking = GameManager.I != null && GameManager.I.ui != null && GameManager.I.ui.IsTalking;
            var cam = Camera.main;
            Vector3 look = cam ? cam.transform.position - transform.position : ship.transform.forward;
            if (Current == Mode.BesideShip && !talking) look = ship.transform.forward;
            if (look.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look, cam ? cam.transform.up : Vector3.up), 1f - Mathf.Exp(-6f * Time.deltaTime));

            float time = Time.time;
            blink -= Time.deltaTime;
            if (blink < -0.12f) blink = Random.Range(2.5f, 5f);
            bool open = blink >= 0f;
            float k = talking ? 1.2f + 0.8f * Mathf.Abs(Mathf.Sin(time * 12f)) : 1f;
            foreach (var m in eyeMats) m.SetColor("_BaseColor", eyeColor * k * (open ? 1f : 0.1f));
            foreach (var e in eyes)
            {
                var s = e.transform.localScale;
                e.transform.localScale = new Vector3(s.x, Mathf.Lerp(s.y, open ? s.x * 1.3f : s.x * 0.15f, 0.5f), s.z);
            }
            if (halo) halo.Rotate(Vector3.up, 60f * Time.deltaTime, Space.Self);
        }
    }
}
