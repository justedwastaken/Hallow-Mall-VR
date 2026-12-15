using UnityEngine;

namespace HollowMall.Interaction
{
    /// <summary>
    /// One VR hand. Finds the nearest valid grabbable in reach,
    /// attaches it, and exposes hand velocity for rip damage.
    /// </summary>
    public class HandGrabber : MonoBehaviour
    {
        [SerializeField] GrabberKind ownerKind = GrabberKind.MonkeyHand;
        [SerializeField] Transform attachPoint;
        [SerializeField] HandVelocityEstimator velocityEstimator;
        [SerializeField] float grabRadius = 0.12f;
        [SerializeField] LayerMask grabMask = ~0;

        static readonly Collider[] Hits = new Collider[32];

        Grabbable _held;
        bool _parented;

        public bool HasTarget => _held != null;
        public Grabbable Target => _held;
        public GrabberKind OwnerKind => ownerKind;

        /// <summary>Switches the grabbing rules (monkey hand vs monster hand) at runtime.</summary>
        public void SetOwnerKind(GrabberKind kind) => ownerKind = kind;
        public Vector3 HandVelocity => velocityEstimator != null ? velocityEstimator.LinearVelocity : Vector3.zero;

        Transform Attach => attachPoint != null ? attachPoint : transform;

        public void TryGrab()
        {
            if (_held != null) return;

            int count = Physics.OverlapSphereNonAlloc(Attach.position, grabRadius, Hits, grabMask, QueryTriggerInteraction.Collide);

            Grabbable best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var candidate = Hits[i].GetComponentInParent<Grabbable>();
                if (candidate == null || candidate == _held) continue;

                if (!GrabPolicy.CanGrab(ownerKind, candidate.Kind))
                {
                    candidate.NotifyGrabRejected(ownerKind);
                    continue;
                }

                float distance = (candidate.GrabPoint.position - Attach.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            if (best == null) return;
            _held = best;
            _held.OnGrabbed(this);
            _held.transform.SetParent(Attach, worldPositionStays: true);
        }

        public void Release()
        {
            if (_held == null) return;
            _held.transform.SetParent(null, worldPositionStays: true);
            _held.OnReleased(this);
            _held = null;
        }

        void OnDisable() => Release();
    }
}
