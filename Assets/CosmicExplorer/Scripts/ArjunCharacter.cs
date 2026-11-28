using System.Collections;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Arjun, the young explorer, for the launch-pad intro.
    /// Simple code animation: walking (legs and arms swing), waving and climbing.
    /// </summary>
    public class ArjunCharacter : MonoBehaviour
    {
        public Transform legL, legR, armL, armR, body, head;

        static bool Skip => GameManager.I != null && GameManager.I.SkipRequested;

        void ResetPose()
        {
            legL.localRotation = legR.localRotation = Quaternion.identity;
            armL.localRotation = Quaternion.Euler(0, 0, -6f);
            armR.localRotation = Quaternion.Euler(0, 0, 6f);
            if (body) body.localPosition = Vector3.zero;
        }

        void Start() { ResetPose(); }

        void Update()
        {
            // Gentle breathing when standing still.
            if (body) body.localScale = new Vector3(1f, 1f + Mathf.Sin(Time.time * 2f) * 0.01f, 1f);
        }

        public IEnumerator WalkTo(Vector3 target, float speed = 2.6f)
        {
            float phase = 0f;
            while (!Skip)
            {
                Vector3 to = target - transform.position;
                to.y = 0f;
                if (to.magnitude < 0.05f) break;
                Vector3 dir = to.normalized;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-10f * Time.deltaTime));
                transform.position += dir * Mathf.Min(speed * Time.deltaTime, to.magnitude);
                phase += Time.deltaTime * speed * 3.2f;
                float s = Mathf.Sin(phase);
                legL.localRotation = Quaternion.Euler(s * 32f, 0, 0);
                legR.localRotation = Quaternion.Euler(-s * 32f, 0, 0);
                armL.localRotation = Quaternion.Euler(-s * 28f, 0, -6f);
                armR.localRotation = Quaternion.Euler(s * 28f, 0, 6f);
                if (body) body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(phase)) * 0.06f, 0);
                yield return null;
            }
            ResetPose();
        }

        public IEnumerator ClimbTo(Vector3 target, float speed = 1.6f)
        {
            float phase = 0f;
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(flat.normalized);
            while (!Skip && (transform.position - target).magnitude > 0.05f)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                phase += Time.deltaTime * 6f;
                float s = Mathf.Sin(phase);
                legL.localRotation = Quaternion.Euler(-20f + s * 25f, 0, 0);
                legR.localRotation = Quaternion.Euler(-20f - s * 25f, 0, 0);
                armL.localRotation = Quaternion.Euler(-120f + s * 30f, 0, 0);
                armR.localRotation = Quaternion.Euler(-120f - s * 30f, 0, 0);
                yield return null;
            }
            ResetPose();
        }

        public IEnumerator Wave(float seconds = 2f)
        {
            float t = 0f;
            while (t < seconds && !Skip)
            {
                t += Time.deltaTime;
                armR.localRotation = Quaternion.Euler(0, 0, 150f + Mathf.Sin(t * 12f) * 20f);
                yield return null;
            }
            ResetPose();
        }

        public void FaceTowards(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d.normalized);
        }
    }
}
