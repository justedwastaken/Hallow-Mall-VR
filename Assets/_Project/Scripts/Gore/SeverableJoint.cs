using HollowMall.Player;
using UnityEngine;

namespace HollowMall.Gore
{
    /// <summary>
    /// One rippable attachment point (shoulder, elbow, neck...).
    /// Pull damage accumulates while the monster separates the hands;
    /// at the threshold the limb severs: stump on the body, physics prop flies off.
    /// </summary>
    public class SeverableJoint : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] LimbId limb;
        [SerializeField] InjuryController victim;

        [Header("Visuals")]
        [Tooltip("The limb mesh on the victim, hidden when severed.")]
        [SerializeField] GameObject limbVisual;

        [Tooltip("Stump mesh spawned at the anchor (torn tissue, bone stub).")]
        [SerializeField] GameObject stumpPrefab;

        [SerializeField] Transform stumpAnchor;

        [Tooltip("Physics prop for the ripped-off limb.")]
        [SerializeField] GameObject severedLimbPrefab;

        [Header("Tuning")]
        [Tooltip("Accumulated damage needed to sever.")]
        [SerializeField] float severThreshold = 2.5f;

        [Tooltip("Damage lost per second when the pull stops.")]
        [SerializeField] float decayRate = 0.6f;

        [Header("Bleeding")]
        [SerializeField] BloodSource stumpBlood;

        float _damage;

        public LimbId Limb => limb;
        public bool IsSevered { get; private set; }

        /// <summary>Called every frame while the monster pulls. speed = hand separation speed (m/s).</summary>
        public void ApplySeparation(float speed, Vector3 direction, float dt)
        {
            if (IsSevered) return;

            float excess = speed - severThreshold * 0.35f;
            if (excess <= 0f)
            {
                _damage = Mathf.Max(0f, _damage - decayRate * dt);
                return;
            }

            _damage += excess * dt;
            if (_damage >= severThreshold) Sever(direction);
        }

        void Sever(Vector3 direction)
        {
            IsSevered = true;

            Vector3 anchorPosition = stumpAnchor != null ? stumpAnchor.position : transform.position;
            Quaternion anchorRotation = stumpAnchor != null ? stumpAnchor.rotation : transform.rotation;

            if (stumpPrefab != null)
            {
                var stump = Instantiate(stumpPrefab, anchorPosition, anchorRotation, transform);
                foreach (var stumpSource in stump.GetComponentsInChildren<BloodSource>())
                    stumpSource.Bleeding = true;
            }
            if (limbVisual != null) limbVisual.SetActive(false);

            if (severedLimbPrefab != null)
            {
                var prop = Instantiate(severedLimbPrefab, anchorPosition, anchorRotation);
                if (prop.TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.isKinematic = false;
                    rb.AddForce(direction * 2f + Vector3.up * 1.2f, ForceMode.VelocityChange);
                    rb.AddTorque(Random.insideUnitSphere * 4f, ForceMode.VelocityChange);
                }
            }

            if (stumpBlood != null) stumpBlood.Bleeding = true;

            GoreAudioDirector.Instance?.Play(EventFor(limb), anchorPosition);
            victim?.ApplyLimbLoss(limb);

            enabled = false;
        }

        static GoreEvent EventFor(LimbId id) => id switch
        {
            LimbId.Head => GoreEvent.HeadRip,
            LimbId.Jaw => GoreEvent.JawRip,
            LimbId.LeftArm or LimbId.RightArm => GoreEvent.ArmRip,
            _ => GoreEvent.LegRip
        };
    }
}
