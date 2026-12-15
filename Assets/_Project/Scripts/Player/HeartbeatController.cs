using UnityEngine;

namespace HollowMall.Player
{
    /// <summary>Heartbeat that gets faster and louder as injury severity rises (0 = silent).</summary>
    public class HeartbeatController : MonoBehaviour
    {
        [SerializeField] AudioSource source;
        [SerializeField] AudioClip[] beats;
        [Range(0f, 1f)][SerializeField] float severity;

        float _timer;

        public void SetSeverity(float value) => severity = Mathf.Clamp01(value);

        void Update()
        {
            if (severity <= 0.01f || source == null || beats == null || beats.Length == 0) return;

            _timer -= Time.deltaTime;
            if (_timer > 0f) return;

            _timer = Mathf.Lerp(1.1f, 0.45f, severity);
            source.PlayOneShot(beats[Random.Range(0, beats.Length)], Mathf.Lerp(0.3f, 1f, severity));
        }
    }
}
