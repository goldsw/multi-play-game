using UnityEngine;

namespace MushroomSurvival
{
    // Coins each peer earns for its own rank at the end of a match (index 0 = 1st place).
    [CreateAssetMenu(menuName = "Mushroom Survival/Result/Reward Table")]
    public sealed class ResultRewardTable : ScriptableObject
    {
        [SerializeField, Min(0)] private int[] coinsByRank = { 300, 200, 100, 50 };

        public int CoinsForRank(int rank) =>
            coinsByRank != null && rank >= 1 && rank <= coinsByRank.Length ? Mathf.Max(0, coinsByRank[rank - 1]) : 0;
    }
}
