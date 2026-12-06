using System;
using Game.Progress;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Barra de corrupción del jugador (High Concept): máximo 50 + 15 por nivel de Corrupción (Altares).
    /// Se llena al golpear enemigos (+5 por golpe, +2 con la Vestidura corrupta) o con la Poción de corrupción,
    /// y se gasta al usar habilidades. Empieza llena en cada escena.
    /// Va en el jugador (lo añade el menú Blood and Essence > Combate).
    /// </summary>
    public class PlayerCorruption : MonoBehaviour
    {
        [Tooltip("Corrupción que da cada golpe de la espada que acierta.")]
        [SerializeField] private int _perHit = 5;

        public static PlayerCorruption Instance { get; private set; }

        public event Action Changed;

        public int Current { get; private set; }
        public int Max => PlayerProgress.MaxCorruption;
        public bool IsFull => Current >= Max;

        private void Awake()
        {
            Instance = this;
            Current = Max;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Add(int amount)
        {
            if (amount <= 0) return;
            int before = Current;
            Current = Mathf.Min(Max, Current + amount);
            if (Current != before) Changed?.Invoke();
        }

        public bool CanSpend(int amount) => Current >= amount;

        public bool TrySpend(int amount)
        {
            if (Current < amount) return false;
            Current -= amount;
            Changed?.Invoke();
            return true;
        }

        /// <summary>La espada acertó: +5 (más el extra de la armadura).</summary>
        public void OnSwordHit() => Add(_perHit + EquipmentStats.CurrentArmor.ExtraCorruption);
    }
}
