using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Progress
{
    /// <summary>
    /// Estado de la partida actual (la "run"): Cristales de Sangre, pociones que se llevan, arma y armadura
    /// equipadas con su durabilidad y la mejora de la Forja. Se pierde al morir o al abandonar la run.
    /// No se guarda en disco.
    ///
    /// Desde el juego:
    ///   RunState.AddCrystals(5);            // al recoger cristales
    ///   RunState.UseWeaponHit();            // cada golpe que da el arma
    ///   RunState.ResetRun();                // al morir o empezar otra run
    /// </summary>
    public static class RunState
    {
        public const int MaxPotions = 3;

        public static event Action Changed;

        public static int Crystals { get; private set; }

        public static string WeaponId { get; private set; } = "espada_sangre";
        public static int WeaponHits { get; private set; } = 60;
        public static int WeaponMaxHits { get; private set; } = 60;

        public static string ArmorId { get; private set; } = "armadura_sangre";
        public static int ArmorHits { get; private set; } = 20;
        public static int ArmorMaxHits { get; private set; } = 20;

        /// <summary>Mejora de la Forja: la siguiente poción cura o dura un 50 % más.</summary>
        public static bool PotionBoost { get; private set; }

        private static readonly Dictionary<string, int> Potions = new Dictionary<string, int>();

        public static int PotionCount(string id) => Potions.TryGetValue(id, out int n) ? n : 0;

        public static int TotalPotions
        {
            get
            {
                int total = 0;
                foreach (int n in Potions.Values) total += n;
                return total;
            }
        }

        public static void AddCrystals(int amount)
        {
            Crystals = Mathf.Max(0, Crystals + amount);
            Changed?.Invoke();
        }

        public static bool TrySpend(int amount)
        {
            if (amount > Crystals) return false;
            Crystals -= amount;
            Changed?.Invoke();
            return true;
        }

        public static bool AddPotion(string id)
        {
            if (TotalPotions >= MaxPotions) return false;
            Potions[id] = PotionCount(id) + 1;
            Changed?.Invoke();
            return true;
        }

        public static bool UsePotion(string id)
        {
            if (PotionCount(id) <= 0) return false;
            Potions[id] = PotionCount(id) - 1;
            PotionBoost = false;
            Changed?.Invoke();
            return true;
        }

        public static void EquipWeapon(string id, int maxHits)
        {
            WeaponId = id;
            WeaponMaxHits = WeaponHits = Mathf.Max(1, maxHits);
            Changed?.Invoke();
        }

        public static void EquipArmor(string id, int maxHits)
        {
            ArmorId = id;
            ArmorMaxHits = ArmorHits = Mathf.Max(1, maxHits);
            Changed?.Invoke();
        }

        public static void UseWeaponHit()
        {
            WeaponHits = Mathf.Max(0, WeaponHits - 1);
            Changed?.Invoke();
        }

        public static void UseArmorHit()
        {
            ArmorHits = Mathf.Max(0, ArmorHits - 1);
            Changed?.Invoke();
        }

        public static void RepairWeapon()
        {
            WeaponHits = WeaponMaxHits;
            Changed?.Invoke();
        }

        public static void RepairArmor()
        {
            ArmorHits = ArmorMaxHits;
            Changed?.Invoke();
        }

        public static void SetPotionBoost()
        {
            PotionBoost = true;
            Changed?.Invoke();
        }

        /// <summary>Vuelve al inicio de una run: sin cristales ni pociones, con el equipo inicial nuevo.</summary>
        public static void ResetRun()
        {
            Crystals = 0;
            Potions.Clear();
            PotionBoost = false;
            WeaponId = "espada_sangre";
            WeaponMaxHits = WeaponHits = 60;
            ArmorId = "armadura_sangre";
            ArmorMaxHits = ArmorHits = 20;
            Changed?.Invoke();
        }
    }
}
