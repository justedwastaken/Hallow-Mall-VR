using HollowMall.Core;

namespace HollowMall.Modes
{
    /// <summary>
    /// The escape mode: the monster downs and drags, it does not rip.
    /// Monkeys collect fuses to open the exit, or survive the timer.
    /// </summary>
    public class NormalMode : GameModeBase
    {
        RoundManager _round;
        RoundConfig _config;
        int _fuses;

        public override GameModeType Type => GameModeType.Normal;
        public override bool MonsterCanRip => false;

        public int FusesCollected => _fuses;
        public int FusesRequired => _config != null ? _config.fusesRequired : 5;

        public override void Configure(RoundManager round, RoundConfig config)
        {
            _round = round;
            _config = config;
        }

        public override void OnRoundStart() => _fuses = 0;

        /// <summary>Called by fuse pickups placed around the mall.</summary>
        public void CollectFuse()
        {
            _fuses++;
            if (_fuses >= FusesRequired) _round?.EndRound(RoundOutcome.MonkeysWin);
        }

        public override RoundOutcome EvaluateOutcome()
        {
            if (_round == null) return RoundOutcome.Ongoing;
            return CountActiveMonkeys(_round) == 0 ? RoundOutcome.MonsterWins : RoundOutcome.Ongoing;
        }
    }
}
