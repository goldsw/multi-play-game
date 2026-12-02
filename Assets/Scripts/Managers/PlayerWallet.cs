using System;
using UnityEngine;

namespace MushroomSurvival
{
    // This peer's coins, saved locally in PlayerPrefs.
    public static class PlayerWallet
    {
        private const string BalanceKey = "MushroomSurvival.Wallet.Balance";

        public static int Balance => Mathf.Max(0, PlayerPrefs.GetInt(LocalSaveKey.For(BalanceKey), 0));

        public static void Grant(int amount)
        {
            if (amount <= 0)
                return;
            Save((int)Math.Min((long)Balance + amount, int.MaxValue));
        }

        public static bool TryPurchase(int price)
        {
            if (price < 0 || price > Balance)
                return false;
            Save(Balance - price);
            return true;
        }

        private static void Save(int balance)
        {
            PlayerPrefs.SetInt(LocalSaveKey.For(BalanceKey), balance);
            PlayerPrefs.Save();
        }
    }
}
