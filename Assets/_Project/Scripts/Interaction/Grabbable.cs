using System.Collections;
using HollowMall.Gore;
using UnityEngine;

namespace HollowMall.Interaction
{
    /// <summary>Anything a hand can grab. Enforces nothing itself - the rules live in GrabPolicy.</summary>
    public class Grabbable : MonoBehaviour
    {
        [SerializeField] GrabbableKind kind = GrabbableKind.WorldProp;
        [SerializeField] Transform grabPoint;

        [Tooltip("Optional joint this grab pulls on (monkey limbs).")]
        [SerializeField] SeverableJoint joint;

        [Tooltip("Renderer flashed red when a grab is rejected by the rules.")]
        [SerializeField] Renderer feedbackRenderer;

        [SerializeField] Color rejectedColor = new(1f, 0.15f, 0.1f);

        Rigidbody _body;
        bool _wasKinematic;
        MaterialPropertyBlock _mpb;
        Color _baseColor = Color.white;
        Coroutine _flash;

        public GrabbableKind Kind => kind;
        public Transform GrabPoint => grabPoint != null ? grabPoint : transform;
        public SeverableJoint Joint => joint;
        public Transform OwnerRoot { get; private set; }

        void Awake()
        {
            OwnerRoot = transform.root;
            _body = GetComponentInParent<Rigidbody>();
            _mpb = new MaterialPropertyBlock();
            if (feedbackRenderer != null && feedbackRenderer.sharedMaterial != null &&
                feedbackRenderer.sharedMaterial.HasProperty("_BaseColor"))
                _baseColor = feedbackRenderer.sharedMaterial.GetColor("_BaseColor");
        }

        public void OnGrabbed(HandGrabber hand)
        {
            // Player body parts are held through the grab anchor, never re-parented or frozen -
            // that would break Gorilla-style locomotion. Only props go kinematic.
            if (kind != GrabbableKind.WorldProp && kind != GrabbableKind.Ragdoll) return;
            if (_body == null) return;
            _wasKinematic = _body.isKinematic;
            _body.isKinematic = true;
        }

        public void OnReleased(HandGrabber hand)
        {
            if (kind != GrabbableKind.WorldProp && kind != GrabbableKind.Ragdoll) return;
            if (_body != null) _body.isKinematic = _wasKinematic;
        }

        public void NotifyGrabRejected(GrabberKind by)
        {
            if (feedbackRenderer == null) return;
            if (_flash != null) StopCoroutine(_flash);
            _flash = StartCoroutine(FlashRejected());
        }

        IEnumerator FlashRejected()
        {
            feedbackRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", rejectedColor);
            feedbackRenderer.SetPropertyBlock(_mpb);
            yield return new WaitForSeconds(0.12f);
            _mpb.SetColor("_BaseColor", _baseColor);
            feedbackRenderer.SetPropertyBlock(_mpb);
            _flash = null;
        }
    }
}
