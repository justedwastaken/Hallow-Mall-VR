using UnityEngine;

namespace HollowMall.Interaction
{
    /// <summary>Averages recent positional deltas into a stable hand velocity (m/s).</summary>
    public class HandVelocityEstimator : MonoBehaviour
    {
        [SerializeField, Min(1)] int samples = 6;

        Vector3[] _buffer;
        int _count;
        int _index;
        Vector3 _lastPosition;

        public Vector3 LinearVelocity { get; private set; }

        void Awake()
        {
            _buffer = new Vector3[Mathf.Max(1, samples)];
            _lastPosition = transform.position;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (dt <= 0f) return;

            Vector3 delta = (transform.position - _lastPosition) / dt;
            _lastPosition = transform.position;

            _buffer[_index] = delta;
            _index = (_index + 1) % _buffer.Length;
            _count = Mathf.Min(_count + 1, _buffer.Length);

            Vector3 sum = Vector3.zero;
            for (int i = 0; i < _count; i++) sum += _buffer[i];
            LinearVelocity = _count > 0 ? sum / _count : Vector3.zero;
        }
    }
}
