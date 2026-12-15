using HollowMall.Core;
using UnityEngine;

namespace HollowMall.Modes
{
    public enum RoundOutcome
    {
        Ongoing,
        MonkeysWin,
        MonsterWins
    }

    /// <summary>Base class for a game mode. One component per mode on the RoundManager object.</summary>
    public abstract class GameModeBase : MonoBehaviour
    {
        public abstract GameModeType Type { get; }

        /// <summary>Whether the monster can dismember players in this mode.</summary>
        public abstract bool MonsterCanRip { get; }

        public abstract void Configure(RoundManager round, RoundConfig config);
        public abstract void OnRoundStart();
        public abstract RoundOutcome EvaluateOutcome();

        protected static int CountActiveMonkeys(RoundManager round)
        {
            if (round == null) return 0;
            int count = 0;
            foreach (var p in round.Players)
                if (p.Role == PlayerRole.Monkey && !p.IsEliminated) count++;
            return count;
        }
    }
}
