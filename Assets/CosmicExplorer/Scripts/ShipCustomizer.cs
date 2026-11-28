using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>Applies bought upgrades to the ship: engine speed, hull colour and trail colour.</summary>
    public class ShipCustomizer : MonoBehaviour
    {
        ShipController ship;
        float baseBoost, baseCruise;
        readonly List<Material> hullMats = new List<Material>();
        readonly List<Material> glowMats = new List<Material>();
        readonly List<Material> trailMats = new List<Material>();

        void Awake()
        {
            ship = GetComponent<ShipController>();
            baseBoost = ship.boostSpeed;
            baseCruise = ship.cruiseSpeed;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is TrailRenderer tr)
                {
                    trailMats.Add(tr.material);
                    continue;
                }
                foreach (var m in r.materials)
                {
                    if (m.name.StartsWith("Ship_Hull") || m.name.StartsWith("Ship Hull")) hullMats.Add(m);
                    else if (m.name.StartsWith("Engine Glow")) glowMats.Add(m);
                }
            }
        }

        public void Apply(ProgressData p)
        {
            int lvl = p.owned.Contains("engine2") ? 2 : p.owned.Contains("engine1") ? 1 : 0;
            ship.boostSpeed = baseBoost * (1f + 0.35f * lvl);
            ship.cruiseSpeed = baseCruise * (1f + 0.15f * lvl);

            var hull = Shop.Get(p.hull);
            if (hull != null)
                foreach (var m in hullMats) m.SetColor("_BaseColor", hull.color);

            var trail = Shop.Get(p.trail);
            if (trail != null)
            {
                foreach (var m in glowMats) m.SetColor("_BaseColor", trail.color);
                var tc = trail.color * 0.6f;
                tc.a = 0.5f;
                foreach (var m in trailMats) m.SetColor("_BaseColor", tc);
            }
        }
    }
}
