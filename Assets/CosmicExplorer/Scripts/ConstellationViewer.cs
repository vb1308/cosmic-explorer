using System.Collections;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Plays the constellation reveal: stars flare up one by one, then the
    /// connecting lines draw themselves. Lines stay once revealed.
    /// </summary>
    public class ConstellationViewer : MonoBehaviour
    {
        public Transform[] stars;
        public Vector2Int[] lines;
        public Material lineMaterial;
        public Material dimLineMaterial;
        public string constellationName = "Orion";
        public string[] starNames;
        public float lineWidth = 2f;

        LineRenderer[] renderers;
        Vector3[] baseScales;
        bool revealed;

        void Awake()
        {
            baseScales = new Vector3[stars.Length];
            for (int i = 0; i < stars.Length; i++) baseScales[i] = stars[i].localScale;

            // Faint outline always visible, so players can tell it's a constellation.
            if (dimLineMaterial != null)
                for (int i = 0; i < lines.Length; i++)
                {
                    var dg = new GameObject("Dim Line " + i);
                    dg.transform.SetParent(transform, false);
                    var d = dg.AddComponent<LineRenderer>();
                    d.sharedMaterial = dimLineMaterial;
                    d.positionCount = 2;
                    d.useWorldSpace = true;
                    d.widthMultiplier = lineWidth * 0.6f;
                    d.SetPosition(0, stars[lines[i].x].position);
                    d.SetPosition(1, stars[lines[i].y].position);
                }

            renderers = new LineRenderer[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                var go = new GameObject("Line " + i);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = lineMaterial;
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.widthMultiplier = lineWidth;
                lr.startColor = lr.endColor = new Color(0.55f, 0.8f, 1f, 0.9f);
                lr.enabled = false;
                renderers[i] = lr;
            }
        }

        void LateUpdate()
        {
            if (!revealed) return;
            // Keep lines glued to the stars (the whole constellation may move).
            for (int i = 0; i < lines.Length; i++)
            {
                if (!renderers[i].enabled) continue;
                renderers[i].SetPosition(0, stars[lines[i].x].position);
                renderers[i].SetPosition(1, stars[lines[i].y].position);
            }
        }

        public void Play()
        {
            StopAllCoroutines();
            StartCoroutine(Reveal());
        }

        IEnumerator Reveal()
        {
            revealed = false;
            foreach (var lr in renderers) lr.enabled = false;

            // Stars flare in sequence.
            for (int i = 0; i < stars.Length; i++)
            {
                StartCoroutine(Flare(i));
                yield return new WaitForSeconds(0.25f);
            }
            yield return new WaitForSeconds(0.4f);

            // Lines draw from one star to the next.
            for (int i = 0; i < lines.Length; i++)
            {
                var lr = renderers[i];
                Vector3 a = stars[lines[i].x].position;
                Vector3 b = stars[lines[i].y].position;
                lr.enabled = true;
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / 0.35f;
                    lr.SetPosition(0, a);
                    lr.SetPosition(1, Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t)));
                    yield return null;
                }
                lr.SetPosition(1, b);
            }
            revealed = true;
        }

        IEnumerator Flare(int i)
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.6f;
                float k = 1f + Mathf.Sin(t * Mathf.PI) * 1.2f;
                stars[i].localScale = baseScales[i] * k;
                yield return null;
            }
            stars[i].localScale = baseScales[i];
        }
    }
}
