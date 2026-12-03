using UnityEngine;

namespace MushroomSurvival
{
    // Pays one match result into the local wallet at most once, even if the result is shown again.
    public static class ResultRewardLedger
    {
        private const string PaidResultKey = "MushroomSurvival.Wallet.LastPaidResult";

        public static bool TryPay(long resultId, int coins)
        {
            string key = LocalSaveKey.For(PaidResultKey);
            string id = resultId.ToString();
            if (resultId == 0 || coins <= 0 || PlayerPrefs.GetString(key, string.Empty) == id)
                return false;
            PlayerPrefs.SetString(key, id);
            PlayerWallet.Grant(coins);
            return true;
        }
    }
}
