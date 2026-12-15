using UnityEngine;

namespace HollowMall.Core
{
    /// <summary>All tunable round rules in one asset (Create > Hollow Mall > Round Config).</summary>
    [CreateAssetMenu(menuName = "Hollow Mall/Round Config", fileName = "RoundConfig")]
    public class RoundConfig : ScriptableObject
    {
        [Header("General")]
        [Tooltip("Fixed shuffle-bag seed. 0 = pick a random seed when the first round starts.")]
        public int seed;

        [Tooltip("Length of one round in seconds.")]
        public float roundSeconds = 600f;

        [Tooltip("Seconds of the monster reveal countdown.")]
        public int countdownSeconds = 5;

        [Header("Normal Mode")]
        [Tooltip("Fuses the monkeys must collect to open the exit.")]
        public int fusesRequired = 5;

        [Header("Be the Monster")]
        [Tooltip("Hand separation speed (m/s) needed before a joint starts taking damage.")]
        public float ripSpeed = 2.5f;

        [Tooltip("How fast pull damage builds once rip speed is exceeded.")]
        public float ripDamageRate = 1.2f;

        [Header("Gore")]
        public bool fullGore = true;

        [Tooltip("Hard cap on active blood decals. Trail decals recycle last.")]
        public int maxBloodDecals = 300;
    }
}
