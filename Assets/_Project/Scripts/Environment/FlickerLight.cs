using UnityEngine;

namespace HollowMall.Environment
{
    /// <summary>Flickers a Light like a dying fluorescent tube.</summary>
    public class FlickerLight : MonoBehaviour
    {
        [SerializeField] Light target;
        [SerializeField] float baseIntensity = 1f;
        [Tooltip("Chance to start flickering once the on-timer expires.")]
        [SerializeField] float flickerChance = 0.35f;
        [SerializeField] float minOnTime = 2f;
        [SerializeField] float maxOnTime = 12f;
        [SerializeField] float flickerDuration = 0.4f;

        float _onTimer;
        float _flickerTimer;
        bool _flickering;

        void Awake()
        {
            if (target == null) target = GetComponent<Light>();
            _onTimer = Random.Range(minOnTime, maxOnTime);
        }

        void Update()
        {
            if (target == null) return;

            if (_flickering)
            {
                _flickerTimer -= Time.deltaTime;
                bool off = _flickerTimer <= 0f || Random.value > 0.5f;
                target.intensity = off ? 0f : baseIntensity;

                if (_flickerTimer <= 0f)
                {
                    _flickering = false;
                    target.intensity = baseIntensity;
                    _onTimer = Random.Range(minOnTime, maxOnTime);
                }
                return;
            }

            _onTimer -= Time.deltaTime;
            if (_onTimer > 0f) return;

            if (Random.value > flickerChance)
            {
                _onTimer = 1f;
                return;
            }

            _flickering = true;
            _flickerTimer = flickerDuration;
        }
    }
}
