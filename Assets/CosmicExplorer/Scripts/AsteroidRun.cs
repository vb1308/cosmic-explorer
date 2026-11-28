using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// The Asteroid Run: a timed race through gold rings in a field of rocks.
    /// The course is generated when the game starts, along an arc of the asteroid belt.
    /// </summary>
    public class AsteroidRun : MonoBehaviour
    {
        public Material rockMat;
        public Material ringMat;
        public float radius = 215f;
        public float startAngle = 20f;
        public float endAngle = 150f;
        public int ringCount = 12;
        public float timeLimit = 45f;

        public bool Running { get; private set; }

        readonly List<Vector3> ringPos = new List<Vector3>();
        readonly List<LineRenderer> rings = new List<LineRenderer>();
        readonly List<(Transform t, float r)> rocks = new List<(Transform, float)>();
        Material pendingMat, nextMat, doneMat;
        int next;
        float timer, penalty, hitCooldown;

        const float RingSize = 10f;

        void Start()
        {
            pendingMat = new Material(ringMat); pendingMat.SetColor("_BaseColor", new Color(1.2f, 0.9f, 0.3f, 0.35f));
            nextMat = new Material(ringMat); nextMat.SetColor("_BaseColor", new Color(4f, 2.8f, 0.8f, 1f));
            doneMat = new Material(ringMat); doneMat.SetColor("_BaseColor", new Color(0.4f, 1.6f, 0.6f, 0.5f));
            BuildCourse();
            ShowRings(false);
        }

        Vector3 PathPoint(float u)
        {
            float a = Mathf.Lerp(startAngle, endAngle, u) * Mathf.Deg2Rad;
            float r = radius + 30f * Mathf.Sin(u * 17f);
            float y = 22f + 20f * Mathf.Sin(u * 11f + 1f);
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        void BuildCourse()
        {
            for (int i = 0; i < ringCount; i++)
            {
                float u = (i + 1f) / ringCount;
                Vector3 p = PathPoint(u);
                Vector3 dir = (PathPoint(Mathf.Min(1f, u + 0.01f)) - PathPoint(Mathf.Max(0f, u - 0.01f))).normalized;
                ringPos.Add(p);
                var go = new GameObject("Run Ring " + (i + 1));
                go.transform.SetParent(transform, true);
                go.transform.position = p;
                go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.positionCount = 48;
                lr.widthMultiplier = 1.4f;
                for (int k = 0; k < 48; k++)
                {
                    float a = k / 48f * Mathf.PI * 2f;
                    lr.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * RingSize);
                }
                lr.sharedMaterial = pendingMat;
                rings.Add(lr);
            }

            var rng = new System.Random(21);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int k = 0; k < 170; k++)
            {
                float u = R(0.02f, 1f);
                Vector3 c = PathPoint(u);
                Vector3 fwd = (PathPoint(Mathf.Min(1f, u + 0.01f)) - PathPoint(Mathf.Max(0f, u - 0.01f))).normalized;
                Vector3 side = Vector3.Cross(fwd, Vector3.up).normalized;
                Vector3 up = Vector3.Cross(side, fwd);
                float ang = R(0f, Mathf.PI * 2f);
                float off = k % 4 == 0 ? R(3f, 9f) : R(11f, 40f);
                Vector3 pos = c + (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * off;
                bool nearRing = false;
                foreach (var rp in ringPos) if ((rp - pos).sqrMagnitude < 14f * 14f) { nearRing = true; break; }
                if (nearRing) continue;
                float s = R(1.5f, 4.5f);
                var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(rock.GetComponent<Collider>());
                rock.name = "Run Rock";
                rock.transform.SetParent(transform, true);
                rock.transform.position = pos;
                rock.transform.rotation = Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360));
                rock.transform.localScale = new Vector3(s * R(0.8f, 1.3f), s * R(0.7f, 1f), s * R(0.8f, 1.3f)) * 2f;
                rock.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
                var spin = rock.AddComponent<Spin>();
                spin.degreesPerSecond = R(-20f, 20f);
                rocks.Add((rock.transform, s));
            }
        }

        void ShowRings(bool running)
        {
            for (int i = 0; i < rings.Count; i++)
                rings[i].sharedMaterial = !running ? pendingMat : i < next ? doneMat : i == next ? nextMat : pendingMat;
        }

        public void Begin()
        {
            var gm = GameManager.I;
            Vector3 start = PathPoint(0f);
            Vector3 dir = (PathPoint(0.03f) - start).normalized;
            gm.ship.Teleport(start - dir * 25f, Quaternion.LookRotation(dir, Vector3.up));
            gm.ship.SetVelocity(Vector3.zero);
            gm.chaseCamera.Snap();
            next = 0; timer = 0f; penalty = 0f; hitCooldown = 0f;
            Running = true;
            ShowRings(true);
            AudioManager.Play("warp", 0.6f);
            gm.ui.Say("GO! Fly through the glowing gold rings!", 2.5f);
        }

        void Update()
        {
            if (!Running) return;
            var gm = GameManager.I;
            if (gm == null) return;
            if (gm.Current != GameManager.State.Flying) return;

            float dt = Time.deltaTime;
            timer += dt;
            hitCooldown -= dt;
            Vector3 ship = gm.ship.transform.position;

            if ((ringPos[next] - ship).sqrMagnitude < (RingSize + 1f) * (RingSize + 1f))
            {
                next++;
                AudioManager.Play("click", 1f);
                if (next >= ringPos.Count) { Finish(true); return; }
                ShowRings(true);
            }

            if (hitCooldown <= 0f)
            {
                foreach (var (t, r) in rocks)
                {
                    Vector3 d = ship - t.position;
                    if (d.sqrMagnitude < (r * 1.1f + 2.5f) * (r * 1.1f + 2.5f))
                    {
                        penalty += 3f;
                        hitCooldown = 0.8f;
                        AudioManager.Play("wrong", 0.8f);
                        gm.ship.transform.position = t.position + d.normalized * (r * 1.1f + 4f);
                        gm.ship.SetVelocity(d.normalized * 25f);
                        gm.ui.Say("Ouch! +3 seconds", 1.2f);
                        break;
                    }
                }
            }

            float total = timer + penalty;
            gm.ui.SetChallenge($"ASTEROID RUN   Ring {next + 1}/{ringPos.Count}   Time {total:0.0}s / {timeLimit:0}s",
                total > timeLimit ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.85f, 0.35f));

            if (total > timeLimit + 30f) Finish(false, "Out of time!");
            else if ((ringPos[next] - ship).sqrMagnitude > 320f * 320f) Finish(false, "You left the course!");
        }

        void Finish(bool completed, string why = "")
        {
            Running = false;
            ShowRings(false);
            var gm = GameManager.I;
            gm.ui.SetChallenge("", Color.white);
            gm.OnAsteroidRunFinished(completed, timer + penalty, timeLimit, why);
        }

        public void Abort()
        {
            if (!Running) return;
            Running = false;
            ShowRings(false);
            GameManager.I.ui.SetChallenge("", Color.white);
        }
    }
}
