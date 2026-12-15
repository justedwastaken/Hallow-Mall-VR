using System;
using System.Collections.Generic;
using UnityEngine;

namespace HollowMall.Gore
{
    /// <summary>Positional, pitch-varied gore sounds: rips, cracks, squelches.</summary>
    public class GoreAudioDirector : MonoBehaviour
    {
        public static GoreAudioDirector Instance { get; private set; }

        [Serializable]
        public class Entry
        {
            public GoreEvent evt;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 1f;
            public Vector2 pitchRange = new(0.85f, 1.15f);
        }

        [SerializeField] Entry[] entries;
        [SerializeField] int sourcePoolSize = 6;

        readonly Dictionary<GoreEvent, Entry> _map = new();
        readonly List<AudioSource> _sources = new();
        int _next;

        void Awake()
        {
            Instance = this;
            if (entries != null)
                foreach (var entry in entries)
                    if (entry != null) _map[entry.evt] = entry;

            for (int i = 0; i < sourcePoolSize; i++)
            {
                var go = new GameObject($"GoreSource_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                _sources.Add(src);
            }
        }

        public void Play(GoreEvent evt, Vector3 position)
        {
            if (!_map.TryGetValue(evt, out Entry entry)) return;
            if (entry.clips == null || entry.clips.Length == 0 || _sources.Count == 0) return;

            AudioSource src = _sources[_next];
            _next = (_next + 1) % _sources.Count;

            src.transform.position = position;
            src.pitch = UnityEngine.Random.Range(entry.pitchRange.x, entry.pitchRange.y);
            src.PlayOneShot(entry.clips[UnityEngine.Random.Range(0, entry.clips.Length)], entry.volume);
        }
    }
}
