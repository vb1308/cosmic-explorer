using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// A hidden object (not on the map, not counted as a stop). Fly close to discover it
    /// for a fun fact, bonus Stardust and an achievement.
    /// </summary>
    public class SecretSpot : MonoBehaviour
    {
        public static readonly List<SecretSpot> All = new List<SecretSpot>();

        public string id;
        public string title;
        [TextArea] public string message;
        public float radius = 25f;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Current != GameManager.State.Flying || gm.Progress == null) return;
            if (gm.Progress.secrets.Contains(id)) return;
            if ((gm.ship.transform.position - transform.position).sqrMagnitude < radius * radius)
                gm.FoundSecret(this);
        }
    }
}
