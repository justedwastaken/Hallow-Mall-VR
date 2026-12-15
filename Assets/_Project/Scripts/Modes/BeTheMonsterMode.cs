using HollowMall.Core;

namespace HollowMall.Modes
{
    /// <summary>
    /// The bloodbath mode: one random monster with full ripping powers.
    /// Monkeys win by surviving the timer; the monster wins by shredding everyone.
    /// </summary>
    public class BeTheMonsterMode : GameModeBase
    {
        RoundManager _round;

        public override GameModeType Type => GameModeType.BeTheMonster;
        public override bool MonsterCanRip => true;

        public override void Configure(RoundManager round, RoundConfig config) => _round = round;

        public override void OnRoundStart() { }

        public override RoundOutcome EvaluateOutcome()
        {
            if (_round == null) return RoundOutcome.Ongoing;
            return CountActiveMonkeys(_round) == 0 ? RoundOutcome.MonsterWins : RoundOutcome.Ongoing;
        }
    }
}
