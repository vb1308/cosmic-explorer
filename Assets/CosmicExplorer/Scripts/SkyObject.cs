using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// A famous far-away object painted on the sky (nebula, pulsar, distant black hole, galaxy).
    /// It sits on the SkyLayer, which follows the camera, so it can be seen but never reached.
    /// </summary>
    public class SkyObject : MonoBehaviour
    {
        public static readonly List<SkyObject> All = new List<SkyObject>();

        public string displayName;
        [TextArea] public string description;
        public float labelOffset = 200f;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }
    }
}
