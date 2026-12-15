using System.Collections.Generic;
using UnityEngine;

namespace HollowMall.Gore
{
    /// <summary>
    /// Pools blood decals with a hard cap. Streak decals (left while moving)
    /// are kept for the whole round so trails stay readable; old dots recycle first.
    /// </summary>
    public class BloodDecalManager : MonoBehaviour
    {
        public static BloodDecalManager Instance { get; private set; }

        [SerializeField] BloodDecal decalPrefab;
        [SerializeField] int maxDecals = 300;

        readonly LinkedList<BloodDecal> _active = new();
        readonly Stack<BloodDecal> _pool = new();

        public int ActiveCount => _active.Count;

        void Awake() => Instance = this;

        public BloodDecal Spawn(Vector3 position, Vector3 normal, Vector3 motion, float size, bool trail, float opacity = 1f)
        {
            if (decalPrefab == null) return null;

            BloodDecal decal = _pool.Count > 0 ? _pool.Pop() : Instantiate(decalPrefab, transform);
            decal.gameObject.SetActive(true);
            decal.Initialize(position, normal, motion, size, trail, opacity);
            _active.AddLast(decal);
            Trim();
            return decal;
        }

        void Trim()
        {
            while (_active.Count > maxDecals)
            {
                LinkedListNode<BloodDecal> node = FindOldestNonTrail() ?? _active.First;
                if (node == null) return;
                _active.Remove(node);
                node.Value.Release();
                _pool.Push(node.Value);
            }
        }

        LinkedListNode<BloodDecal> FindOldestNonTrail()
        {
            for (var n = _active.First; n != null; n = n.Next)
                if (!n.Value.IsTrail) return n;
            return null;
        }

        /// <summary>Wipes every decal (round end or the debug panel button).</summary>
        public void ClearAll()
        {
            foreach (var decal in _active)
            {
                decal.Release();
                _pool.Push(decal);
            }
            _active.Clear();
        }
    }
}
