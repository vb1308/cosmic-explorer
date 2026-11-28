using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    /// <summary>
    /// A glowing portal. Fly through it to warp to another zone of the galaxy.
    /// The galactic-centre gate stays locked until every other stop is explored.
    /// </summary>
    public class WarpGate : MonoBehaviour
    {
        public static readonly List<WarpGate> All = new List<WarpGate>();

        public string label = "Warp Gate";
        public int zone;
        public int targetZone;
        public Transform exit;
        public float radius = 22f;
        public bool requiresAllOtherStops;
        [TextArea] public string arrivalMessage;

        float lockedMessageCooldown;
        Vector3 prevShipPos;
        bool hasPrev;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public bool IsOpen => !requiresAllOtherStops || (GameManager.I != null && GameManager.I.AllExploredExcept(targetZone));

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Current != GameManager.State.Flying) { hasPrev = false; return; }
            lockedMessageCooldown -= Time.deltaTime;

            // Work in world units (ignores any scale on the gate) and check the path flown since last frame,
            // so a fast ship can't skip over the thin gate between two frames.
            Vector3 pos = gm.ship.transform.position;
            if (hasPrev && (pos - prevShipPos).sqrMagnitude > 300f * 300f) hasPrev = false; // teleported
            Vector3 n = transform.forward;
            float dNow = Vector3.Dot(pos - transform.position, n);
            float dPrev = hasPrev ? Vector3.Dot(prevShipPos - transform.position, n) : dNow;
            Vector3 hit = pos;
            bool crossed = false;
            if (Mathf.Abs(dNow) < 8f) crossed = true;
            else if (hasPrev && Mathf.Sign(dNow) != Mathf.Sign(dPrev))
            {
                float f = dPrev / (dPrev - dNow);
                hit = Vector3.Lerp(prevShipPos, pos, f);
                crossed = true;
            }
            prevShipPos = pos; hasPrev = true;
            if (!crossed) return;
            Vector3 flat = Vector3.ProjectOnPlane(hit - transform.position, n);
            if (flat.magnitude > radius) return;

            if (!IsOpen)
            {
                if (lockedMessageCooldown <= 0f)
                {
                    gm.ui.Say("This gate is locked! Explore every other stop first, then come back.", 4f);
                    lockedMessageCooldown = 5f;
                }
                return;
            }
            gm.Warp(this);
        }
    }
}
