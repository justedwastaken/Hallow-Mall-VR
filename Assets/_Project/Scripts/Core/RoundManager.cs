using System;
using System.Collections.Generic;
using HollowMall.Networking;
using UnityEngine;

namespace HollowMall.Core
{
    public enum RoundPhase
    {
        Lobby,
        Countdown,
        Playing,
        RoundOver
    }

    /// <summary>
    /// Host-authoritative round flow: picks the monster with the shuffle bag,
    /// assigns roles, runs the countdown, ticks the timer and ends the round.
    /// Online transport (Photon Fusion) plugs in behind NetworkSession later.
    /// </summary>
    public class RoundManager : MonoBehaviour
    {
        [SerializeField] RoundConfig config;
        [SerializeField] NetworkSession session;
        [SerializeField] Modes.GameModeBase[] modes;

        public RoundPhase Phase { get; private set; } = RoundPhase.Lobby;
        public GameModeType ModeType { get; private set; } = GameModeType.Normal;
        public float TimeRemaining { get; private set; }
        public int MonsterPlayerId { get; private set; } = -1;
        public int Seed { get; private set; }

        /// <summary>Fired on every client when the round phase changes.</summary>
        public event Action<RoundPhase> PhaseChanged;

        /// <summary>Fired with the id of the randomly picked monster.</summary>
        public event Action<int> MonsterAnnounced;

        public event Action<Modes.RoundOutcome> RoundEnded;

        /// <summary>Roles were assigned or changed (also used by the debug panel).</summary>
        public event Action RolesChanged;

        MonsterSelector _selector;
        Modes.GameModeBase _activeMode;
        float _countdownRemaining;

        public bool IsHost => session == null || session.IsHost;
        public IReadOnlyList<SessionPlayer> Players => session != null ? session.Players : Array.Empty<SessionPlayer>();
        public RoundConfig Config => config;
        public Modes.GameModeBase ActiveMode => _activeMode;

        public void SetMode(GameModeType mode) => ModeType = mode;

        public void StartRound()
        {
            if (!IsHost || Phase == RoundPhase.Countdown || Phase == RoundPhase.Playing) return;
            if (Players.Count == 0) return;

            if (_selector == null)
            {
                Seed = config != null && config.seed != 0 ? config.seed : System.Environment.TickCount;
                _selector = new MonsterSelector(Seed);
            }

            if (_selector.IsEmpty)
            {
                var ids = new List<int>();
                foreach (var p in Players) ids.Add(p.Id);
                _selector.Refill(ids);
            }

            MonsterPlayerId = _selector.PickNext();
            foreach (var p in Players)
                p.Role = p.Id == MonsterPlayerId ? PlayerRole.Monster : PlayerRole.Monkey;

            RolesChanged?.Invoke();
            MonsterAnnounced?.Invoke(MonsterPlayerId);

            _activeMode = GetMode(ModeType);
            _activeMode?.Configure(this, config);
            TimeRemaining = config != null ? config.roundSeconds : 600f;

            _countdownRemaining = config != null ? config.countdownSeconds : 5f;
            SetPhase(RoundPhase.Countdown);
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Advances the round by dt. Called from Update; also used by the self-test.</summary>
        public void Tick(float dt)
        {
            if (Phase == RoundPhase.Countdown)
            {
                _countdownRemaining -= dt;
                if (_countdownRemaining > 0f) return;
                SetPhase(RoundPhase.Playing);
                _activeMode?.OnRoundStart();
                return;
            }

            if (Phase != RoundPhase.Playing) return;

            TimeRemaining -= dt;
            Modes.RoundOutcome outcome = _activeMode != null ? _activeMode.EvaluateOutcome() : Modes.RoundOutcome.Ongoing;

            // Out of time with no other result: the monkeys survived.
            if (outcome == Modes.RoundOutcome.Ongoing && TimeRemaining <= 0f) outcome = Modes.RoundOutcome.MonkeysWin;
            if (outcome != Modes.RoundOutcome.Ongoing) EndRound(outcome);
        }

        public void EndRound(Modes.RoundOutcome outcome)
        {
            if (Phase != RoundPhase.Playing) return;
            SetPhase(RoundPhase.RoundOver);
            RoundEnded?.Invoke(outcome);
        }

        public void ReturnToLobby() => SetPhase(RoundPhase.Lobby);

        // ------------------------------------------------------------
        // Debug hooks (start-room panel). Host only.
        // ------------------------------------------------------------
        public void DebugAssignMonster(int playerId) => SetRole(playerId, PlayerRole.Monster);
        public void DebugAssignMonkey(int playerId) => SetRole(playerId, PlayerRole.Monkey);

        void SetRole(int playerId, PlayerRole role)
        {
            if (!IsHost) return;
            foreach (var p in Players)
            {
                if (p.Id != playerId) continue;
                p.Role = role;
                RolesChanged?.Invoke();
                return;
            }
        }

        void SetPhase(RoundPhase phase)
        {
            if (Phase == phase) return;
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        Modes.GameModeBase GetMode(GameModeType type)
        {
            if (modes == null) return null;
            foreach (var m in modes)
                if (m != null && m.Type == type) return m;
            return null;
        }
    }
}
