using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Progress
{
    /// <summary>
    /// Estado de la partida actual (la "run"): Cristales de Sangre, pociones que se llevan, arma y armadura
    /// equipadas con su durabilidad y la mejora de la Forja. Viaja contigo entre el Hub y las zonas; solo se
    /// pierde al morir, al abandonar la partida, al terminar el juego o al empezar una partida nueva.
    /// No se guarda en disco.
    ///
    /// Desde el juego:
    ///   RunState.AddCrystals(5);            // al recoger cristales
    ///   RunState.UseWeaponHit();            // cada golpe que da el arma (la de la mano)
    ///   RunState.EquipWeapon(id, golpes);    // coger un arma (hasta dos; F cambia con SwapWeapon)
    ///   RunState.ResetRun();                // al morir, abandonar o empezar partida nueva
    /// </summary>
    public static class RunState
    {
        public const int MaxPotions = 3;

        public static event Action Changed;

        public static int Crystals { get; private set; }

        // Dos huecos de arma, cada una con su desgaste. WeaponId/WeaponHits/WeaponMaxHits son los de la que se
        // lleva en la mano (la activa): la Forja, el HUD y el daño trabajan con ella.
        public const int WeaponSlots = 2;
        private static readonly string[] _weaponIds = { "espada_sangre", null };
        private static readonly int[] _weaponHits = { 60, 0 };
        private static readonly int[] _weaponMaxHits = { 60, 0 };

        /// <summary>Hueco del arma que se lleva en la mano (0 o 1).</summary>
        public static int ActiveWeaponSlot { get; private set; }

        public static string WeaponId => _weaponIds[ActiveWeaponSlot];
        public static int WeaponHits => _weaponHits[ActiveWeaponSlot];
        public static int WeaponMaxHits => _weaponMaxHits[ActiveWeaponSlot];

        public static string WeaponIdAt(int slot) => _weaponIds[slot];
        public static int WeaponHitsAt(int slot) => _weaponHits[slot];
        public static int WeaponMaxHitsAt(int slot) => _weaponMaxHits[slot];

        /// <summary>Ya lleva esta arma en alguno de los dos huecos.</summary>
        public static bool HasWeapon(string id) => id != null && Array.IndexOf(_weaponIds, id) >= 0;

        /// <summary>Le queda un hueco de arma libre.</summary>
        public static bool HasFreeWeaponSlot => Array.IndexOf(_weaponIds, null) >= 0;

        public static string ArmorId { get; private set; } = "armadura_sangre";
        public static int ArmorHits { get; private set; } = 20;
        public static int ArmorMaxHits { get; private set; } = 20;

        /// <summary>Mejora de la Forja: la siguiente poción cura o dura un 50 % más.</summary>
        public static bool PotionBoost { get; private set; }

        /// <summary>Vida máxima extra de la Poción de vida temporal. Dura hasta salir de la zona (escena).</summary>
        public static int TempMaxHealth { get; private set; }
        private static string _tempMaxHealthScene;

        /// <summary>Orden en que salen las pociones en los 3 huecos del HUD.</summary>
        public static readonly string[] PotionOrder =
            { "pocion_vida", "pocion_corrupcion", "pocion_vida_temporal", "pocion_escudo", "aceite_fuego" };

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

        /// <summary>Las pociones que lleva, una por hueco (como mucho 3), en el orden de PotionOrder.</summary>
        public static List<string> PotionSlots()
        {
            var slots = new List<string>(MaxPotions);
            foreach (string id in PotionOrder)
                for (int i = 0; i < PotionCount(id); i++) slots.Add(id);
            // Pociones que no están en PotionOrder (añadidas al catálogo después).
            foreach (KeyValuePair<string, int> pair in Potions)
                if (System.Array.IndexOf(PotionOrder, pair.Key) < 0)
                    for (int i = 0; i < pair.Value; i++) slots.Add(pair.Key);
            return slots;
        }

        public static void AddTempMaxHealth(int amount)
        {
            TempMaxHealth += Mathf.Max(0, amount);
            _tempMaxHealthScene = SceneManager.GetActiveScene().name;
            Changed?.Invoke();
        }

        /// <summary>Quita la vida temporal si ya no estamos en la zona donde se tomó la poción.</summary>
        public static void ClearTempMaxHealthIfLeftZone()
        {
            if (TempMaxHealth <= 0 || _tempMaxHealthScene == SceneManager.GetActiveScene().name) return;
            TempMaxHealth = 0;
            Changed?.Invoke();
        }

        /// <summary>Avisos del HUD: un arma o la armadura se queda sin golpes ("arma" / "armadura" e id).</summary>
        public static event Action<string, string> EquipmentBroke;
        /// <summary>Avisos del HUD: las pociones llegan al máximo (o no cabe otra).</summary>
        public static event Action PotionsFull;

        public static bool AddPotion(string id)
        {
            if (TotalPotions >= MaxPotions)
            {
                PotionsFull?.Invoke();
                return false;
            }
            Potions[id] = PotionCount(id) + 1;
            Changed?.Invoke();
            if (TotalPotions >= MaxPotions) PotionsFull?.Invoke();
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

        /// <summary>
        /// Coge un arma: va al hueco libre (y pasa a la mano); si los dos están llenos sustituye a la de la mano.
        /// Si ya la llevaba, solo la pone en la mano. Devuelve el arma que suelta (id null si no suelta ninguna).
        /// hits &lt; 0 = nueva (con todos sus golpes).
        /// </summary>
        public static (string id, int hits, int maxHits) EquipWeapon(string id, int maxHits, int hits = -1)
        {
            int ya = Array.IndexOf(_weaponIds, id);
            if (ya >= 0)
            {
                ActiveWeaponSlot = ya;
                Changed?.Invoke();
                return (null, 0, 0);
            }

            int hueco = Array.IndexOf(_weaponIds, null);
            (string, int, int) suelta = (null, 0, 0);
            if (hueco < 0)
            {
                hueco = ActiveWeaponSlot;
                suelta = (_weaponIds[hueco], _weaponHits[hueco], _weaponMaxHits[hueco]);
            }
            _weaponIds[hueco] = id;
            _weaponMaxHits[hueco] = Mathf.Max(1, maxHits);
            _weaponHits[hueco] = hits < 0 ? _weaponMaxHits[hueco] : Mathf.Clamp(hits, 0, _weaponMaxHits[hueco]);
            ActiveWeaponSlot = hueco;
            Changed?.Invoke();
            return suelta;
        }

        /// <summary>Pasa a la mano el arma del otro hueco (si hay). Devuelve si cambió.</summary>
        public static bool SwapWeapon()
        {
            int otro = 1 - ActiveWeaponSlot;
            if (_weaponIds[otro] == null) return false;
            ActiveWeaponSlot = otro;
            Changed?.Invoke();
            return true;
        }

        public static void EquipArmor(string id, int maxHits)
        {
            ArmorId = id;
            ArmorMaxHits = ArmorHits = Mathf.Max(1, maxHits);
            Changed?.Invoke();
        }

        public static void UseWeaponHit()
        {
            bool sana = WeaponHits > 0;
            _weaponHits[ActiveWeaponSlot] = Mathf.Max(0, WeaponHits - 1);
            Changed?.Invoke();
            if (sana && WeaponHits == 0) EquipmentBroke?.Invoke("arma", WeaponId);
        }

        public static void UseArmorHit()
        {
            bool sana = ArmorHits > 0;
            ArmorHits = Mathf.Max(0, ArmorHits - 1);
            Changed?.Invoke();
            if (sana && ArmorHits == 0 && !string.IsNullOrEmpty(ArmorId)) EquipmentBroke?.Invoke("armadura", ArmorId);
        }

        public static void RepairWeapon()
        {
            _weaponHits[ActiveWeaponSlot] = WeaponMaxHits;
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
            TempMaxHealth = 0;
            _weaponIds[0] = "espada_sangre";
            _weaponMaxHits[0] = _weaponHits[0] = 60;
            _weaponIds[1] = null;
            _weaponMaxHits[1] = _weaponHits[1] = 0;
            ActiveWeaponSlot = 0;
            ArmorId = "armadura_sangre";
            ArmorMaxHits = ArmorHits = 20;
            Changed?.Invoke();
        }
    }
}
