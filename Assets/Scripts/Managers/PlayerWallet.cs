using System;
using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival
{
    // This peer's coins and bought items, saved locally in PlayerPrefs. The only coin store: the shop spends from it
    // and match rewards are granted into it.
    public static class PlayerWallet
    {
        public const int StartingBalance = 1000;
        private const string BalanceKey = "MushroomSurvival.Wallet.Balance";
        private const string ItemsKey = "MushroomSurvival.Wallet.Items";
        private const char Separator = '\n';

        // Raised after the balance or the owned items changed.
        public static event Action Changed;

        public static int Balance => Mathf.Max(0, PlayerPrefs.GetInt(LocalSaveKey.For(BalanceKey), StartingBalance));

        public static bool Owns(string itemId) => !string.IsNullOrEmpty(itemId) && Array.IndexOf(Items(), itemId) >= 0;

        // Adds earned coins. Zero or negative amounts are ignored.
        public static void Grant(int amount)
        {
            if (amount > 0)
                Save((int)Math.Min((long)Balance + amount, int.MaxValue), Items());
        }

        // Spends coins without recording an item.
        public static bool TryPurchase(int price)
        {
            if (price < 0 || price > Balance)
                return false;
            Save(Balance - price, Items());
            return true;
        }

        // Takes the price and records the item in one step. False if it is owned already or the coins do not cover it.
        public static bool TryPurchase(string itemId, int price)
        {
            if (string.IsNullOrEmpty(itemId) || price < 0 || price > Balance || Owns(itemId))
                return false;
            Save(Balance - price, new List<string>(Items()) { itemId });
            return true;
        }

        // Takes over the values of an older save. Ignored once the wallet has been written.
        public static void ImportOnce(int balance, IEnumerable<string> ownedItemIds)
        {
            if (!PlayerPrefs.HasKey(LocalSaveKey.For(BalanceKey)))
                Save(Mathf.Max(0, balance), ownedItemIds ?? Array.Empty<string>());
        }

        private static string[] Items() => PlayerPrefs.GetString(LocalSaveKey.For(ItemsKey), string.Empty)
            .Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries);

        private static void Save(int balance, IEnumerable<string> items)
        {
            PlayerPrefs.SetString(LocalSaveKey.For(ItemsKey), string.Join(Separator.ToString(), items));
            PlayerPrefs.SetInt(LocalSaveKey.For(BalanceKey), balance);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
