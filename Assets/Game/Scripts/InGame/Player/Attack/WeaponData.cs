using UnityEngine;

namespace _Scripts.Player.Attack
{
    public enum WeaponType
    {
        Sword,
        TwinDaggers,
        Scythe,
        Axe,
        Spear,
        Bow     // arco: dispara flechas (al final para no cambiar los valores guardados de las demás)
    }

    [CreateAssetMenu(fileName = "NewWeaponData", menuName = "Combat/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        public WeaponType weaponType = WeaponType.Sword;
        public string weaponName = "Espada";

        [Header("Light Combo")]
        public int lightDamage = 1;
        public float lightKnockback = 5f;
        public float attackCooldown = 0.35f;
        public float comboResetTime = 0.85f;
        public float hitboxActiveDuration = 0.15f;

        [Header("Heavy Charged Attack")]
        public int heavyDamage = 3;
        public float heavyKnockback = 10f;
        public float chargeTimeRequired = 0.75f;
        public float heavyCooldown = 0.6f;
    }
}