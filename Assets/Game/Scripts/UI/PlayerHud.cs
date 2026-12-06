using System;
using System.Collections.Generic;
using _Scripts.Player;
using Game.Combat;
using Game.Progress;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// HUD del jugador (guía de UI, lienzo de 480 × 270):
    ///   - Barras de Vida y Corrupción: 1 px por punto, así crecen al comprar Vitalidad o Corrupción.
    ///     Marco = máximo + 4. La estela de daño va detrás y baja con 0,4 s de retraso.
    ///   - 3 huecos de pociones (el elegido con hud_hueco_activo). Q cambia, R toma.
    ///   - 2 huecos de habilidades (Z y V) con la recarga encima (alfa 0,65, de arriba abajo).
    ///   - Arma y armadura con su durabilidad debajo (roja con un 30 % de hits o menos).
    /// Lo construye el menú Blood and Essence > Combate (prefab HudJugador).
    /// </summary>
    public class PlayerHud : MonoBehaviour
    {
        [Serializable]
        public class Bar
        {
            public RectTransform frame;
            public RectTransform fill;
            public RectTransform trail;
        }

        [Serializable]
        public class Slot
        {
            public Image frame;
            public Image icon;
            [Tooltip("Solo habilidades: sombra de recarga (Filled Vertical).")]
            public Image cooldown;
            [Tooltip("Solo arma y armadura: barra de durabilidad.")]
            public RectTransform durabilityFill;
            public float durabilityWidth = 16f;
        }

        [Header("Barras")]
        [SerializeField] private Bar _health;
        [SerializeField] private Bar _corruption;
        [SerializeField] private float _trailDelay = 0.4f;
        [SerializeField] private float _trailSpeed = 90f;

        [Header("Estados")]
        [SerializeField] private GameObject _shieldIcon;
        [SerializeField] private GameObject _fireOilIcon;
        [SerializeField] private GameObject _drainIcon;

        [Header("Huecos")]
        [SerializeField] private Slot[] _potions = new Slot[3];
        [SerializeField] private Slot[] _abilities = new Slot[2];
        [SerializeField] private Slot _weapon;
        [SerializeField] private Slot _armor;

        [Header("Sprites de los huecos")]
        [SerializeField] private Sprite _slotNormal;
        [SerializeField] private Sprite _slotActive;
        [SerializeField] private Sprite _slotEmpty;

        [Header("Iconos (catálogos)")]
        [SerializeField] private MerchantCatalog _merchantCatalog;
        [SerializeField] private ShopCatalog _shopCatalog;

        private static readonly Color Broken = new Color32(0xe2, 0x41, 0x4f, 0xff); // guía de UI: #e2414f
        private static readonly Color Dimmed = new Color(1f, 1f, 1f, 0.35f);

        private PlayerHealth _player;
        private float _trailValue = -1f;
        private float _trailTimer;
        private int _lastHealth = -1;
        private readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>();

        private void Update()
        {
            if (_player == null)
            {
                _player = FindFirstObjectByType<PlayerHealth>();
                if (_player == null) return;
            }

            UpdateHealth();
            UpdateCorruption();
            UpdateStates();
            UpdatePotions();
            UpdateAbilities();
            UpdateEquipment();
        }

        // ------------------------------------------------------------------ barras

        private void UpdateHealth()
        {
            int current = _player.CurrentHealth;
            int max = _player.MaxHealth;
            SetBar(_health, current, max);

            if (_trailValue < 0f || current > _trailValue) _trailValue = current;
            if (_lastHealth >= 0 && current < _lastHealth) _trailTimer = _trailDelay;
            _lastHealth = current;

            float dt = Time.unscaledDeltaTime;
            if (_trailTimer > 0f) _trailTimer -= dt;
            else _trailValue = Mathf.MoveTowards(_trailValue, current, _trailSpeed * dt);

            if (_health.trail != null)
                _health.trail.sizeDelta = new Vector2(Mathf.Round(_trailValue), _health.trail.sizeDelta.y);
        }

        private void UpdateCorruption()
        {
            PlayerCorruption corruption = PlayerCorruption.Instance;
            if (corruption == null) SetBar(_corruption, 0, PlayerProgress.MaxCorruption);
            else SetBar(_corruption, corruption.Current, corruption.Max);
        }

        private static void SetBar(Bar bar, int current, int max)
        {
            if (bar == null) return;
            if (bar.frame != null) bar.frame.sizeDelta = new Vector2(max + 4, bar.frame.sizeDelta.y);
            if (bar.fill != null) bar.fill.sizeDelta = new Vector2(Mathf.Clamp(current, 0, max), bar.fill.sizeDelta.y);
        }

        private void UpdateStates()
        {
            SetActive(_shieldIcon, _player.HasShield);
            SetActive(_fireOilIcon, PlayerPotions.FireOilActive);
            SetActive(_drainIcon, PlayerAbilities.Instance != null && PlayerAbilities.Instance.DrainReady);
        }

        // ------------------------------------------------------------------ huecos

        private void UpdatePotions()
        {
            List<string> slots = RunState.PotionSlots();
            int selected = PlayerPotions.Instance != null ? PlayerPotions.Instance.Selected : 0;

            for (int i = 0; i < _potions.Length; i++)
            {
                Slot slot = _potions[i];
                if (slot == null) continue;
                bool has = i < slots.Count;
                if (slot.frame != null)
                    slot.frame.sprite = !has ? (_slotEmpty != null ? _slotEmpty : _slotNormal)
                        : i == selected ? (_slotActive != null ? _slotActive : _slotNormal) : _slotNormal;
                SetIcon(slot.icon, has ? MerchantIcon(slots[i]) : null);
            }
        }

        private void UpdateAbilities()
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            for (int i = 0; i < _abilities.Length; i++)
            {
                Slot slot = _abilities[i];
                if (slot == null) continue;

                string id = PlayerAbilities.Equipped(i);
                Sprite icon = string.IsNullOrEmpty(id) ? null : ShopIcon(id);
                SetIcon(slot.icon, icon);
                if (slot.icon != null && icon != null)
                    slot.icon.color = abilities != null && abilities.CanAfford(id) ? Color.white : Dimmed;

                if (slot.cooldown != null)
                {
                    float fraction = abilities != null ? abilities.CooldownFraction(id) : 0f;
                    slot.cooldown.enabled = fraction > 0f;
                    slot.cooldown.fillAmount = fraction;
                }
            }
        }

        private void UpdateEquipment()
        {
            UpdateEquipmentSlot(_weapon, RunState.WeaponId, RunState.WeaponHits, RunState.WeaponMaxHits);
            UpdateEquipmentSlot(_armor, RunState.ArmorId, RunState.ArmorHits, RunState.ArmorMaxHits);
        }

        private void UpdateEquipmentSlot(Slot slot, string id, int hits, int maxHits)
        {
            if (slot == null) return;
            SetIcon(slot.icon, MerchantIcon(id) ?? ShopIcon(id));

            if (slot.durabilityFill == null) return;
            float fraction = maxHits > 0 ? Mathf.Clamp01(hits / (float)maxHits) : 0f;
            slot.durabilityFill.sizeDelta = new Vector2(Mathf.Round(slot.durabilityWidth * fraction), slot.durabilityFill.sizeDelta.y);
            Image image = slot.durabilityFill.GetComponent<Image>();
            if (image != null) image.color = fraction <= 0.3f ? Broken : Color.white;
        }

        // ------------------------------------------------------------------ utilidades

        private static void SetIcon(Image image, Sprite sprite)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        private Sprite MerchantIcon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_iconCache.TryGetValue("m_" + id, out Sprite cached)) return cached;
            MerchantItem item = _merchantCatalog != null ? _merchantCatalog.Find(id) : null;
            return _iconCache["m_" + id] = item != null ? item.icon : null;
        }

        private Sprite ShopIcon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_iconCache.TryGetValue("s_" + id, out Sprite cached)) return cached;
            ShopItem item = _shopCatalog != null ? _shopCatalog.Find(id) : null;
            return _iconCache["s_" + id] = item != null ? item.icon : null;
        }
    }
}
