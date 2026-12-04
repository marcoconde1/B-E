using Game.Progress;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Forja de Sangre: reparar arma o armadura y mejorar la siguiente poción, pagando Cristales de Sangre.
    /// Va en la raíz del prefab "MenuForja". Se abre con un ShopTrigger. E usar, Q salir.
    /// </summary>
    public class ForgeMenu : ShopPanel
    {
        [Tooltip("Nombres e iconos del arma y la armadura equipadas.")]
        [SerializeField] private MerchantCatalog _catalog;

        [Header("Equipo")]
        [SerializeField] private Image _weaponIcon;
        [SerializeField] private TMP_Text _weaponName;
        [SerializeField] private Image _weaponBar;
        [SerializeField] private TMP_Text _weaponHits;
        [SerializeField] private Image _armorIcon;
        [SerializeField] private TMP_Text _armorName;
        [SerializeField] private Image _armorBar;
        [SerializeField] private TMP_Text _armorHits;

        [Header("Acciones (Reparar arma, Reparar armadura, Mejorar poción)")]
        [SerializeField] private ShopRow _repairWeaponRow;
        [SerializeField] private ShopRow _repairArmorRow;
        [SerializeField] private ShopRow _potionRow;

        [Header("Precios en Cristales")]
        [SerializeField] private int _repairWeaponCost = 30;
        [SerializeField] private int _repairArmorCost = 30;
        [SerializeField] private int _potionBoostCost = 40;

        [Header("Pie")]
        [SerializeField] private TMP_Text _crystalsText;

        private ShopRow _current;

        protected override GameObject DefaultSelection =>
            _current != null ? _current.gameObject : (_repairWeaponRow != null ? _repairWeaponRow.gameObject : null);

        protected override void Awake()
        {
            base.Awake();

            Setup(_repairWeaponRow, RepairWeapon);
            Setup(_repairArmorRow, RepairArmor);
            Setup(_potionRow, BoostPotion);

            Link(_repairWeaponRow, _potionRow, _repairArmorRow);
            Link(_repairArmorRow, _repairWeaponRow, _potionRow);
            Link(_potionRow, _repairArmorRow, _repairWeaponRow);
        }

        private void Setup(ShopRow row, UnityEngine.Events.UnityAction action)
        {
            if (row == null) return;
            row.Button.onClick.AddListener(action);
            row.Selected += r =>
            {
                if (_current != r) ClearMessage();
                _current = r;
            };
        }

        private static void Link(ShopRow row, ShopRow up, ShopRow down)
        {
            if (row == null) return;
            row.Button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up != null ? up.Button : null,
                selectOnDown = down != null ? down.Button : null
            };
        }

        private void OnEnable() => RunState.Changed += Refresh;
        private void OnDisable() => RunState.Changed -= Refresh;

        protected override void OnOpened()
        {
            _current = null;
            Refresh();
            Select(DefaultSelection);
        }

        private void RepairWeapon()
        {
            if (RunState.WeaponHits >= RunState.WeaponMaxHits) ShowMessage("Tu arma no tiene daños.", false);
            else if (Pay(_repairWeaponCost)) { RunState.RepairWeapon(); ShowMessage("Arma reparada.", true); }
        }

        private void RepairArmor()
        {
            if (RunState.ArmorHits >= RunState.ArmorMaxHits) ShowMessage("Tu armadura no tiene daños.", false);
            else if (Pay(_repairArmorCost)) { RunState.RepairArmor(); ShowMessage("Armadura reparada.", true); }
        }

        private void BoostPotion()
        {
            if (RunState.PotionBoost) ShowMessage("La mejora ya está aplicada.", false);
            else if (Pay(_potionBoostCost)) { RunState.SetPotionBoost(); ShowMessage("Tu siguiente poción será un 50 % más fuerte.", true); }
        }

        private bool Pay(int cost)
        {
            if (RunState.TrySpend(cost)) return true;
            ShowMessage($"Te faltan {cost - RunState.Crystals} Cristales.", false);
            return false;
        }

        private void Refresh()
        {
            if (!IsOpen) return;

            if (_crystalsText != null) _crystalsText.text = RunState.Crystals.ToString();

            ShowGear(RunState.WeaponId, RunState.WeaponHits, RunState.WeaponMaxHits, _weaponIcon, _weaponName, _weaponBar, _weaponHits);
            ShowGear(RunState.ArmorId, RunState.ArmorHits, RunState.ArmorMaxHits, _armorIcon, _armorName, _armorBar, _armorHits);

            Price(_repairWeaponRow, _repairWeaponCost, RunState.WeaponHits < RunState.WeaponMaxHits);
            Price(_repairArmorRow, _repairArmorCost, RunState.ArmorHits < RunState.ArmorMaxHits);
            Price(_potionRow, _potionBoostCost, !RunState.PotionBoost);
        }

        private void ShowGear(string id, int hits, int maxHits, Image icon, TMP_Text name, Image bar, TMP_Text hitsText)
        {
            MerchantItem item = _catalog != null ? _catalog.Find(id) : null;
            if (icon != null)
            {
                icon.sprite = item?.icon;
                icon.enabled = item?.icon != null;
            }
            if (name != null) name.text = item != null ? item.displayName : id;
            if (bar != null) bar.fillAmount = maxHits > 0 ? (float)hits / maxHits : 0f;
            if (hitsText != null) hitsText.text = $"{hits}/{maxHits} hits";
        }

        private static void Price(ShopRow row, int cost, bool available)
        {
            if (row == null) return;
            row.SetLocked(!available);
            row.SetPrice(cost.ToString(), cost <= RunState.Crystals ? UiColors.Bone : UiColors.NoMoney);
        }
    }
}
