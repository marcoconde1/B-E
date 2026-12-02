using System;
using UnityEngine;

namespace Game.Progress
{
    public enum PurchaseResult
    {
        Ok,
        Initial,
        AlreadyOwned,
        MaxLevel,
        NotEnoughEssences
    }

    /// <summary>
    /// Progreso permanente (se conserva al morir): Esencias de los Caídos y lo comprado en la tienda.
    /// Se guarda en PlayerPrefs.
    ///
    /// Desde el juego:
    ///   PlayerProgress.AddEssences(3);              // al vencer a un minijefe
    ///   PlayerProgress.MaxHealth / MaxCorruption    // vida y corrupción máximas con las mejoras
    ///   PlayerProgress.IsUnlocked("dagas_gemelas")  // si el Mercader puede venderlas
    /// </summary>
    public static class PlayerProgress
    {
        private const string KeyEssences = "Essences";
        private const string LevelPrefix = "Shop_";

        public const int BaseHealth = 100;
        public const int HealthPerLevel = 20;
        public const int BaseCorruption = 50;
        public const int CorruptionPerLevel = 15;

        /// <summary>Se lanza cada vez que cambian las Esencias o se compra algo.</summary>
        public static event Action Changed;

        public static int Essences => PlayerPrefs.GetInt(KeyEssences, 0);

        public static int MaxHealth => BaseHealth + HealthPerLevel * GetLevel(ShopCatalog.IdVitalidad);
        public static int MaxCorruption => BaseCorruption + CorruptionPerLevel * GetLevel(ShopCatalog.IdCorrupcion);

        public static void AddEssences(int amount)
        {
            PlayerPrefs.SetInt(KeyEssences, Mathf.Max(0, Essences + amount));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static int GetLevel(string id) => PlayerPrefs.GetInt(LevelPrefix + id, 0);

        public static bool IsOwned(ShopItem item) => item.IsInitial || GetLevel(item.id) > 0;

        public static bool IsUnlocked(string id, ShopCatalog catalog = null)
        {
            if (catalog != null)
            {
                foreach (ShopItem item in catalog.items)
                {
                    if (item.id == id) return IsOwned(item);
                }
            }
            return GetLevel(id) > 0;
        }

        /// <summary>Costo del siguiente nivel, o -1 si ya no se puede comprar.</summary>
        public static int NextCost(ShopItem item)
        {
            if (item.IsInitial) return -1;
            int level = GetLevel(item.id);
            return level < item.MaxLevel ? item.levelCosts[level] : -1;
        }

        public static PurchaseResult CanBuy(ShopItem item)
        {
            if (item.IsInitial) return PurchaseResult.Initial;

            int cost = NextCost(item);
            if (cost < 0) return item.MaxLevel > 1 ? PurchaseResult.MaxLevel : PurchaseResult.AlreadyOwned;
            if (cost > Essences) return PurchaseResult.NotEnoughEssences;
            return PurchaseResult.Ok;
        }

        public static PurchaseResult TryBuy(ShopItem item)
        {
            PurchaseResult result = CanBuy(item);
            if (result != PurchaseResult.Ok) return result;

            int cost = NextCost(item);
            PlayerPrefs.SetInt(KeyEssences, Essences - cost);
            PlayerPrefs.SetInt(LevelPrefix + item.id, GetLevel(item.id) + 1);
            PlayerPrefs.Save();

            Changed?.Invoke();
            return PurchaseResult.Ok;
        }

        /// <summary>Borra las Esencias y todo lo comprado (para pruebas o "Nueva partida").</summary>
        public static void ResetAll(ShopCatalog catalog)
        {
            PlayerPrefs.DeleteKey(KeyEssences);
            if (catalog != null)
            {
                foreach (ShopItem item in catalog.items)
                    PlayerPrefs.DeleteKey(LevelPrefix + item.id);
            }
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
