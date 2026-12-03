using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    // Each peer pays itself the coins for its own rank as soon as the host-confirmed result is ready, so
    // leaving during the camera move does not lose them.
    [DisallowMultipleComponent]
    public sealed class ResultCoinPayout : MonoBehaviour
    {
        [SerializeField] private ResultRewardTable rewards;

        private MatchResultStore store;

        public ResultRewardTable Rewards => rewards;
        // What this scene instance added to the local wallet.
        public int PayCount { get; private set; }
        public int PaidCoins { get; private set; }
        public int BalanceBeforePay { get; private set; }

        private void Start()
        {
            store = FindFirstObjectByType<MatchResultStore>();
            if (store == null)
                return;
            store.Changed += Pay;
            Pay();
        }

        private void OnDestroy()
        {
            if (store != null)
                store.Changed -= Pay;
        }

        // Safe to call again: the ledger refuses a result that was already paid.
        public void Pay()
        {
            var network = NetworkManager.Singleton;
            if (rewards == null || store == null || !store.IsReady || network == null || !network.IsListening)
                return;

            foreach (var entry in store.Entries)
            {
                if (entry.ClientId != network.LocalClientId)
                    continue;
                int before = PlayerWallet.Balance;
                int coins = rewards.CoinsForRank(entry.Rank);
                if (ResultRewardLedger.TryPay(store.ResultId, coins))
                {
                    BalanceBeforePay = before;
                    PaidCoins += coins;
                    PayCount++;
                    Debug.Log($"ResultCoinPayout: rank {entry.Rank} earned {coins} coins; balance {PlayerWallet.Balance}.");
                }
                return;
            }
        }
    }
}
