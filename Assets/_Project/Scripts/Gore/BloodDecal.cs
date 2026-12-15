using UnityEngine;

namespace HollowMall.Gore
{
    /// <summary>
    /// One projected blood quad.
    /// Still source -> round dot. Moving source -> streak stretched along the motion direction,
    /// so the monster can follow a trail.
    /// </summary>
    public class BloodDecal : MonoBehaviour
    {
        [SerializeField] Renderer quadRenderer;

        public bool IsTrail { get; private set; }
        public float Size { get; private set; }
        public bool InUse { get; private set; }

        MaterialPropertyBlock _mpb;
        float _stretch = 1f;

        public void Initialize(Vector3 position, Vector3 normal, Vector3 motion, float size, bool trail, float opacity = 1f)
        {
            InUse = true;
            IsTrail = trail;
            Size = Mathf.Max(0.01f, size);

            Vector3 planar = Vector3.ProjectOnPlane(motion, normal);
            _stretch = Mathf.Clamp(1f + planar.magnitude * 0.35f, 1f, 4.5f);

            transform.position = position + normal * 0.01f;

            // Quad faces the surface; local up follows the travel direction so Y-scaling = streak.
            Quaternion facing = Quaternion.LookRotation(-normal, Vector3.up);
            transform.rotation = planar.sqrMagnitude > 0.0001f
                ? facing * Quaternion.Euler(0f, 0f, -Vector3.SignedAngle(Vector3.up, planar.normalized, normal))
                : facing;

            transform.localScale = new Vector3(Size, Size * _stretch, 1f);

            if (quadRenderer != null)
            {
                _mpb ??= new MaterialPropertyBlock();
                quadRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", new Color(0.3f, 0.015f, 0.015f, opacity));
                quadRenderer.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>Grows the decal in place - used for the pool under a downed player.</summary>
        public void Grow(float amount)
        {
            Size = Mathf.Max(0.01f, Size + amount);
            transform.localScale = new Vector3(Size, Size * _stretch, 1f);
        }

        public void Release()
        {
            InUse = false;
            gameObject.SetActive(false);
        }
    }
}
