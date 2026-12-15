using System;
using System.Collections.Generic;
using HollowMall.Core;
using UnityEngine;

namespace HollowMall.Networking
{
    [Serializable]
    public class SessionPlayer
    {
        public int Id;
        public string Name = "Player";
        public PlayerRole Role = PlayerRole.Monkey;
        public bool IsEliminated;
        public GameObject Avatar;
    }

    /// <summary>
    /// Thin session layer. Local (host runs the lobby on one headset) by default.
    /// The online transport (Photon Fusion free tier) plugs in behind this same API later,
    /// so gameplay code never talks to the transport directly.
    /// </summary>
    public class NetworkSession : MonoBehaviour
    {
        public static NetworkSession Instance { get; private set; }

        [SerializeField] bool startAsHost = true;
        [SerializeField] string localName = "Player";

        public bool IsHost { get; private set; }
        public List<SessionPlayer> Players { get; } = new();
        public SessionPlayer LocalPlayer { get; private set; }

        public event Action PlayersChanged;

        int _nextId;

        void Awake()
        {
            Instance = this;
            IsHost = startAsHost;
        }

        void Start()
        {
            if (Players.Count == 0) AddPlayer(localName, isLocal: true);
        }

        public SessionPlayer AddPlayer(string name, bool isLocal = false)
        {
            var p = new SessionPlayer { Id = _nextId++, Name = name };
            Players.Add(p);
            if (isLocal || LocalPlayer == null) LocalPlayer = p;
            PlayersChanged?.Invoke();
            return p;
        }

        public void RemovePlayer(int id)
        {
            int index = Players.FindIndex(p => p.Id == id);
            if (index < 0) return;
            if (Players[index] == LocalPlayer) LocalPlayer = null;
            Players.RemoveAt(index);
            PlayersChanged?.Invoke();
        }

        public SessionPlayer GetPlayer(int id) => Players.Find(p => p.Id == id);

        /// <summary>Host migration placeholder - the host stays authoritative for now.</summary>
        public void SetHost(bool host) => IsHost = host;
    }
}
