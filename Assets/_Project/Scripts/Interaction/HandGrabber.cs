using HollowMall.Input;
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

        [Header("Input")]
        [Tooltip("Grab while the grip button is held.")]
        [SerializeField] bool grabWithGrip = true;
        [Tooltip("Grab while the trigger is held.")]
        [SerializeField] bool grabWithTrigger = true;

        [Header("Collision")]
        [Tooltip("Adds a kinematic sphere collider so the hand collides with the world and pushes props.")]
        [SerializeField] bool physicsHand = true;
        [SerializeField, Min(0.01f)] float handRadius = 0.06f;

        static readonly Collider[] Hits = new Collider[32];

        SimpleXRDriver _driver;
        bool _isLeft;
        SphereCollider _handCollider;

        Grabbable _held;
        bool _parented;

        public bool IsLeftHand => _isLeft;
        public SphereCollider HandCollider => _handCollider;

        void Awake()
        {
            // The rig driver is the source of grip/trigger states; handedness comes
            // from which of its hand transforms this grabber sits on.
            _driver = GetComponentInParent<SimpleXRDriver>();
            _isLeft = _driver != null && _driver.LeftHand == transform;
            SetupPhysicsHand();
        }

        void Update()
        {
            if (_driver == null) return;

            bool pressed = _isLeft
                ? (grabWithGrip && _driver.LeftGripPressed) || (grabWithTrigger && _driver.LeftTriggerPressed)
                : (grabWithGrip && _driver.RightGripPressed) || (grabWithTrigger && _driver.RightTriggerPressed);

            if (pressed && _held == null) TryGrab();
            else if (!pressed && _held != null) Release();
        }

        /// <summary>
        /// A kinematic body (not just a collider) so the hand is its own physics
        /// object instead of joining the player capsule's compound rigidbody.
        /// The Player layer is excluded so it never fights our own body.
        /// </summary>
        void SetupPhysicsHand()
        {
            if (!physicsHand) return;

            var go = new GameObject("HandPhysicsCollider");
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            _handCollider = go.AddComponent<SphereCollider>();
            _handCollider.radius = handRadius;
            _handCollider.isTrigger = false;
            _handCollider.excludeLayers = 1 << gameObject.layer;
        }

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
