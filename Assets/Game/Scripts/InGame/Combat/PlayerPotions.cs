using Game.Audio;
using System;
using System.Collections.Generic;
using _Scripts.Player;
using Game.Progress;
using Game.UI;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Pociones de la run (se llevan hasta 3): Q elige el hueco y R toma la poción elegida.
    /// Efectos (High Concept), un 50 % más fuertes o largos si se compró "Mejorar poción" en la Forja:
    ///   - Poción de vida:           +40 de vida.
    ///   - Poción de corrupción:     +30 de corrupción.
    ///   - Poción de vida temporal:  +25 de vida máxima hasta salir de la zona (y cura lo mismo).
    ///   - Poción de escudo:         anula por completo el siguiente golpe.
    ///   - Aceite de fuego:          30 s con +5 de daño y quemadura de 2 por segundo durante 3 s.
    /// Las de vida y corrupción no se gastan si ya estás al máximo.
    /// Va en el jugador (lo añade el menú Blood and Essence > Combate).
    /// </summary>
    public class PlayerPotions : MonoBehaviour
    {
        [SerializeField] private KeyCode _selectKey = KeyCode.Q;
        [SerializeField] private KeyCode _useKey = KeyCode.R;

        public const int FireOilBonusDamage = 5;
        public const int BurnDamagePerSecond = 2;
        public const float BurnDuration = 3f;

        private const float BoostMultiplier = 1.5f;

        public static PlayerPotions Instance { get; private set; }

        /// <summary>Segundos que le quedan al Aceite de fuego (0 = apagado).</summary>
        public static float FireOilTimeLeft { get; private set; }
        public static float FireOilDuration { get; private set; } = 30f;
        public static bool FireOilActive => FireOilTimeLeft > 0f;

        /// <summary>Se lanza al cambiar de hueco elegido o al tomar una poción (id de la poción tomada o null).</summary>
        public event Action<string> Changed;

        public KeyCode SelectKey => _selectKey;
        public KeyCode UseKey => _useKey;

        /// <summary>Hueco elegido (0, 1 o 2).</summary>
        public int Selected { get; private set; }

        public List<string> Slots => RunState.PotionSlots();

        private PlayerHealth _health;

        private void Awake()
        {
            Instance = this;
            FireOilTimeLeft = 0f;
            _health = GetComponent<PlayerHealth>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (FireOilTimeLeft > 0f) FireOilTimeLeft = Mathf.Max(0f, FireOilTimeLeft - Time.deltaTime);

            if (PauseMenu.IsPaused || UiModal.BlocksInput || Time.timeScale <= 0f) return;
            if (_health != null && _health.IsDead) return;

            int count = Slots.Count;
            if (Selected >= Mathf.Max(1, count)) Selected = Mathf.Max(0, count - 1);

            if (Input.GetKeyDown(_selectKey) && count > 1)
            {
                Selected = (Selected + 1) % count;
                Changed?.Invoke(null);
            }

            if (Input.GetKeyDown(_useKey)) UseSelected();

            // 1, 2 y 3 (como los números del HUD): toma directamente la poción de ese hueco.
            for (int i = 0; i < RunState.MaxPotions && i < count; i++)
            {
                if (!Input.GetKeyDown(KeyCode.Alpha1 + i) && !Input.GetKeyDown(KeyCode.Keypad1 + i)) continue;
                Selected = i;
                UseSelected();
                break;
            }
        }

        public bool UseSelected()
        {
            List<string> slots = Slots;
            if (slots.Count == 0) return false;
            Selected = Mathf.Clamp(Selected, 0, slots.Count - 1);
            string id = slots[Selected];

            float boost = RunState.PotionBoost ? BoostMultiplier : 1f;
            if (!Apply(id, boost)) return false;

            RunState.UsePotion(id); // también gasta la mejora de la Forja
            Sonido.Efecto(Sonido.Sfx.Pocion);
            int left = RunState.PotionSlots().Count;
            if (Selected >= left) Selected = Mathf.Max(0, left - 1);
            Changed?.Invoke(id);
            return true;
        }

        private bool Apply(string id, float boost)
        {
            PlayerCorruption corruption = PlayerCorruption.Instance;
            switch (id)
            {
                case "pocion_vida":
                    if (_health == null || _health.IsFull) return false;
                    _health.Heal(Mathf.RoundToInt(40 * boost));
                    return true;

                case "pocion_corrupcion":
                    if (corruption == null || corruption.IsFull) return false;
                    corruption.Add(Mathf.RoundToInt(30 * boost));
                    return true;

                case "pocion_vida_temporal":
                    if (_health == null) return false;
                    _health.AddTemporaryMaxHealth(Mathf.RoundToInt(25 * boost));
                    return true;

                case "pocion_escudo":
                    if (_health == null || _health.HasShield) return false;
                    _health.GiveShield();
                    return true;

                case "aceite_fuego":
                    FireOilDuration = 30f * boost;
                    FireOilTimeLeft = FireOilDuration;
                    return true;

                default:
                    Debug.LogWarning($"PlayerPotions: la poción '{id}' no tiene efecto programado.");
                    return false;
            }
        }
    }
}
