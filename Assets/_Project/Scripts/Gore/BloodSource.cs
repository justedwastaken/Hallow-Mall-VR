using UnityEngine;

namespace HollowMall.Gore
{
    /// <summary>
    /// Emits blood decals from a stump (or any bleeding part).
    /// Moving body -> streaks. Still body -> growing pool of dots.
    /// </summary>
    public class BloodSource : MonoBehaviour
    {
        [SerializeField] Transform dripPoint;
        [SerializeField] Rigidbody body;
        [SerializeField] float dripsPerSecond = 6f;
        [SerializeField] float dotSize = 0.18f;
        [SerializeField] float streakSize = 0.24f;
        [SerializeField] float poolGrowthPerSecond = 0.06f;
        [SerializeField] LayerMask floorMask = ~0;

        [Tooltip("Seconds of bleeding. -1 = until cleaned up.")]
        [SerializeField] float bleedDuration = -1f;

        public bool Bleeding { get; set; }

        float _timer;
        float _bleedTime;
        BloodDecal _poolDecal;

        void Update()
        {
            if (!Bleeding) return;

            _bleedTime += Time.deltaTime;
            if (bleedDuration >= 0f && _bleedTime > bleedDuration)
            {
                Bleeding = false;
                return;
            }

            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 1f / Mathf.Max(0.1f, dripsPerSecond);

            Vector3 origin = dripPoint != null ? dripPoint.position : transform.position;
            Vector3 velocity = body != null ? body.linearVelocity : Vector3.zero;
            bool moving = velocity.magnitude > 0.5f;

            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3f, floorMask, QueryTriggerInteraction.Ignore)) return;

            BloodDecalManager.Instance?.Spawn(
                hit.point,
                hit.normal,
                moving ? velocity : Vector3.zero,
                moving ? streakSize : dotSize,
                trail: moving);

            if (!moving) GrowPool(hit);
        }

        void GrowPool(RaycastHit hit)
        {
            if (_poolDecal == null || !_poolDecal.InUse)
            {
                _poolDecal = BloodDecalManager.Instance?.Spawn(hit.point, hit.normal, Vector3.zero, dotSize, trail: false);
                return;
            }
            _poolDecal.Grow(poolGrowthPerSecond * Time.deltaTime * 10f);
        }
    }
}
