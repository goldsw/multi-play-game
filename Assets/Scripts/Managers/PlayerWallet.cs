using System;
using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival
{
    // This PC's coins and bought items, saved in PlayerPrefs. Not networked: every player owns their own wallet.
    public static class PlayerWallet
    {
        public const int StartingBalance = 1000;
        private const string BalanceKey = "MushroomSurvival.Wallet.Balance";
        private const string ItemsKey = "MushroomSurvival.Wallet.Items";
        private const char Separator = '\n';

        // Raised after the balance or the owned items changed.
        public static event Action Changed;

        public static int Balance => Mathf.Max(0, PlayerPrefs.GetInt(BalanceKey, StartingBalance));

        public static bool Owns(string itemId) => !string.IsNullOrEmpty(itemId) && Array.IndexOf(Items(), itemId) >= 0;

        // Takes the price and records the item in one step. False if it is owned already or the coins do not cover it.
        public static bool TryPurchase(string itemId, int price)
        {
            if (string.IsNullOrEmpty(itemId) || price < 0 || Owns(itemId) || Balance < price)
                return false;
            Save(Balance - price, new List<string>(Items()) { itemId });
            return true;
        }

        // Adds earned coins. Zero or negative amounts are ignored.
        public static void Grant(int amount)
        {
            if (amount > 0)
                Save((int)Math.Min(int.MaxValue, (long)Balance + amount), Items());
        }

        // Takes over the values of an older save. Ignored once the wallet has been written.
        public static void ImportOnce(int balance, IEnumerable<string> ownedItemIds)
        {
            if (!PlayerPrefs.HasKey(BalanceKey))
                Save(Mathf.Max(0, balance), ownedItemIds ?? Array.Empty<string>());
        }

        private static string[] Items() =>
            PlayerPrefs.GetString(ItemsKey, "").Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries);

        private static void Save(int balance, IEnumerable<string> items)
        {
            PlayerPrefs.SetString(ItemsKey, string.Join(Separator.ToString(), items));
            PlayerPrefs.SetInt(BalanceKey, balance);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
