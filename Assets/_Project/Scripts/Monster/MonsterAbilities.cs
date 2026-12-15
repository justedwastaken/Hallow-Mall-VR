using System.Collections.Generic;
using UnityEngine;

namespace HollowMall.Monster
{
    /// <summary>
    /// Monster-only extras: a forward lunge, a roar that shoves nearby monkeys and a
    /// grab strength multiplier other scripts can read. The input methods are public
    /// so XR buttons can be wired to them later.
    /// </summary>
    public class MonsterAbilities : MonoBehaviour
    {
        [Header("Lunge")]
        [Tooltip("Body the lunge impulse is applied to.")]
        [SerializeField] Rigidbody body;

        [Tooltip("Direction source for the lunge. Falls back to this transform.")]
        [SerializeField] Transform lungeDirection;

        [SerializeField] float lungeImpulse = 6f;
        [SerializeField] float lungeCooldown = 1.5f;

        [Header("Roar")]
        [SerializeField] AudioSource roarAudio;
        [SerializeField] AudioClip roarClip;

        [Tooltip("Origin of the shove. Falls back to this transform.")]
        [SerializeField] Transform roarOrigin;

        [SerializeField] float roarRadius = 8f;

        [Tooltip("Velocity change applied to each monkey Rigidbody caught in the roar.")]
        [SerializeField] float roarForce = 5f;

        [Tooltip("Only colliders on these layers are shoved - set it to the monkey layer.")]
        [SerializeField] LayerMask monkeyMask = ~0;

        [Header("Grab")]
        [Tooltip("Multiplier other scripts read when computing grab / rip strength.")]
        [SerializeField] float grabStrengthMultiplier = 1f;

        float _nextLungeTime;

        /// <summary>Strength factor applied to grabs and rips (1 = normal).</summary>
        public float GrabStrengthMultiplier => grabStrengthMultiplier;

        /// <summary>Dashes the monster forward. Ignored while the lunge is on cooldown.</summary>
        public void Lunge()
        {
            if (body == null || Time.time < _nextLungeTime) return;

            _nextLungeTime = Time.time + Mathf.Max(0f, lungeCooldown);
            Vector3 direction = lungeDirection != null ? lungeDirection.forward : transform.forward;
            body.AddForce(direction * lungeImpulse, ForceMode.VelocityChange);
        }

        /// <summary>Plays the roar and shoves every monkey Rigidbody within the radius away.</summary>
        public void Roar()
        {
            if (roarAudio != null)
            {
                if (roarClip != null) roarAudio.PlayOneShot(roarClip);
                else roarAudio.Play();
            }

            Vector3 origin = roarOrigin != null ? roarOrigin.position : transform.position;
            var hits = Physics.OverlapSphere(origin, roarRadius, monkeyMask, QueryTriggerInteraction.Ignore);
            var pushed = new HashSet<Rigidbody>();

            foreach (var hit in hits)
            {
                var rb = hit.attachedRigidbody;
                if (rb == null || rb == body || !pushed.Add(rb)) continue;
                if (rb.transform.IsChildOf(transform)) continue; // never shove ourselves

                Vector3 away = rb.worldCenterOfMass - origin;
                away.y = Mathf.Max(0f, away.y);
                if (away.sqrMagnitude < 0.0001f) away = transform.forward;

                rb.AddForce(away.normalized * roarForce, ForceMode.VelocityChange);
            }
        }
    }
}
