using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// Remembers where every rock of the asteroid belt is, so the ship can crash into them.
    /// Positions are local to the (slowly spinning) belt object.
    /// </summary>
    public class AsteroidField : MonoBehaviour
    {
        public Vector3[] positions;
        public float[] radii;
        public float innerRadius = 190f, outerRadius = 240f, halfHeight = 10f;

        const float ShipRadius = 2.2f;

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || positions == null || gm.Current != GameManager.State.Flying) return;
            var ship = gm.ship;
            if (!ship.controlsEnabled) return;

            Vector3 local = transform.InverseTransformPoint(ship.transform.position);
            float flat = new Vector2(local.x, local.z).magnitude;
            if (flat < innerRadius || flat > outerRadius || Mathf.Abs(local.y) > halfHeight) return;

            for (int i = 0; i < positions.Length; i++)
            {
                float reach = radii[i] + ShipRadius;
                Vector3 d = local - positions[i];
                if (d.sqrMagnitude < reach * reach)
                {
                    Vector3 rockWorld = transform.TransformPoint(positions[i]);
                    gm.ShipHitAsteroid(rockWorld, reach);
                    return;
                }
            }
        }
    }
}
