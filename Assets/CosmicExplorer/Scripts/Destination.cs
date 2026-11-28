using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// A place the player can explore. The id links it to an entry in
    /// Resources/destinations.json (facts and quiz).
    /// </summary>
    public class Destination : MonoBehaviour
    {
        public static readonly List<Destination> All = new List<Destination>();

        public string id;
        [Tooltip("Visual radius of the body in world units.")]
        public float bodyRadius = 1f;
        [Tooltip("How close the ship must be to explore it.")]
        public float exploreRange = 20f;
        [Tooltip("Solid bodies push the ship away.")]
        public bool solid = true;
        [Tooltip("What the camera looks at while the info card is open (defaults to this object).")]
        public Transform focusPoint;
        public float focusDistance = 0f;
        public ConstellationViewer constellation;
        [Tooltip("Pulls the ship in when close (black hole).")]
        public float gravity = 0f;
        [Tooltip("Bonus stop (moons): fact card only, no quiz, not needed to finish the game.")]
        public bool optional;

        public int Zone => GameManager.ZoneOf(transform.position);

        public DestinationInfo Info { get; set; }
        public string DisplayName => Info != null ? Info.name : id;
        public float SafeRadius => bodyRadius * 1.25f + 1.5f;
        public Transform Focus => focusPoint ? focusPoint : transform;
        public float FocusDistance => focusDistance > 0 ? focusDistance : Mathf.Max(14f, bodyRadius * 3.2f);

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }
    }
}
