using System.Collections.Generic;
using HollowMall.Core;
using HollowMall.Networking;
using UnityEngine;

namespace HollowMall.Spawning
{
    /// <summary>
    /// Scatters the avatars when the monster is announced: the monster goes to its
    /// spawn, monkeys go to shuffled spawn points with their Rigidbody motion cleared.
    /// </summary>
    public class PlayerSpawnManager : MonoBehaviour
    {
        [SerializeField] RoundManager round;
        [SerializeField] Transform monsterSpawn;
        [SerializeField] Transform[] monkeySpawns;

        [Tooltip("Fallback root for the local player when the session avatar is not assigned.")]
        [SerializeField] Transform localPlayerRoot;

        readonly List<Transform> _spawnBag = new();

        void OnEnable()
        {
            if (round != null) round.MonsterAnnounced += OnMonsterAnnounced;
        }

        void OnDisable()
        {
            if (round != null) round.MonsterAnnounced -= OnMonsterAnnounced;
        }

        void OnMonsterAnnounced(int monsterId)
        {
            if (round == null) return;

            ShuffleMonkeySpawns();
            int monkeyIndex = 0;

            foreach (var player in round.Players)
            {
                if (player == null) continue;

                Transform avatar = ResolveAvatar(player);
                if (avatar == null) continue;

                bool isMonster = player.Id == monsterId || player.Role == PlayerRole.Monster;
                Transform target = isMonster ? monsterSpawn : NextMonkeySpawn(ref monkeyIndex);
                Teleport(avatar, target);
            }
        }

        Transform ResolveAvatar(SessionPlayer player)
        {
            if (player.Avatar != null) return player.Avatar.transform;

            var local = NetworkSession.Instance != null ? NetworkSession.Instance.LocalPlayer : null;
            return player == local ? localPlayerRoot : null;
        }

        Transform NextMonkeySpawn(ref int index)
        {
            if (_spawnBag.Count == 0) return null;

            Transform spawn = _spawnBag[index % _spawnBag.Count];
            index++;
            return spawn;
        }

        void ShuffleMonkeySpawns()
        {
            _spawnBag.Clear();
            if (monkeySpawns != null)
                foreach (var spawn in monkeySpawns)
                    if (spawn != null) _spawnBag.Add(spawn);

            // Fisher-Yates so no monkey keeps its previous spot.
            for (int i = _spawnBag.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (_spawnBag[i], _spawnBag[j]) = (_spawnBag[j], _spawnBag[i]);
            }
        }

        static void Teleport(Transform avatar, Transform target)
        {
            if (avatar == null || target == null) return;

            avatar.SetPositionAndRotation(target.position, target.rotation);

            foreach (var rigidbody in avatar.GetComponentsInChildren<Rigidbody>(true))
            {
                rigidbody.linearVelocity = Vector3.zero;
                rigidbody.angularVelocity = Vector3.zero;
            }
        }
    }
}
