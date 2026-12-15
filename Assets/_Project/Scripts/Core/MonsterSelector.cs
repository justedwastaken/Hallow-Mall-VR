using System.Collections.Generic;

namespace HollowMall.Core
{
    /// <summary>
    /// Shuffle bag: every participant becomes the monster once before anyone repeats.
    /// Runs on the host only; the seed is broadcast so every client can verify the result.
    /// </summary>
    public class MonsterSelector
    {
        readonly List<int> _bag = new();
        readonly System.Random _rng;

        public MonsterSelector(int seed)
        {
            _rng = new System.Random(seed);
        }

        public int Remaining => _bag.Count;
        public bool IsEmpty => _bag.Count == 0;

        /// <summary>Fills the bag with the current player ids and shuffles it (Fisher-Yates).</summary>
        public void Refill(IEnumerable<int> playerIds)
        {
            _bag.Clear();
            _bag.AddRange(playerIds);
            for (int i = _bag.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
            }
        }

        /// <summary>Removes and returns one player id, or -1 when the bag is empty.</summary>
        public int PickNext()
        {
            if (_bag.Count == 0) return -1;
            int index = _bag.Count - 1;
            int picked = _bag[index];
            _bag.RemoveAt(index);
            return picked;
        }

        /// <summary>Removes a player who left before being picked.</summary>
        public void Remove(int playerId) => _bag.Remove(playerId);
    }
}
