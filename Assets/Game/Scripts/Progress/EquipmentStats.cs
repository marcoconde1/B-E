using System.Collections.Generic;

namespace Game.Progress
{
    /// <summary>
    /// Valores de combate de armas y armaduras (tablas de Progresión permanente del High Concept).
    /// La durabilidad (hits) y los precios están en el catálogo del Mercader; aquí solo lo que usa el combate.
    /// </summary>
    public static class EquipmentStats
    {
        public readonly struct WeaponStats
        {
            /// <summary>Daño del golpe normal (el cargado lo multiplica PlayerAttack).</summary>
            public readonly int Damage;
            /// <summary>Multiplica el tiempo entre ataques: menos de 1 = más rápida.</summary>
            public readonly float Cooldown;
            /// <summary>Multiplica el tamaño del golpe: x = alcance, y = altura (arco).</summary>
            public readonly float ReachX, ReachY;

            public WeaponStats(int damage, float cooldown, float reachX = 1f, float reachY = 1f)
            {
                Damage = damage;
                Cooldown = cooldown;
                ReachX = reachX;
                ReachY = reachY;
            }
        }

        public readonly struct ArmorStats
        {
            /// <summary>Porcentaje de daño que se quita (0,1 = 10 %).</summary>
            public readonly float Protection;
            /// <summary>Multiplica la velocidad de movimiento.</summary>
            public readonly float Speed;
            /// <summary>Corrupción extra por cada golpe que acierta el jugador.</summary>
            public readonly int ExtraCorruption;

            public ArmorStats(float protection, float speed = 1f, int extraCorruption = 0)
            {
                Protection = protection;
                Speed = speed;
                ExtraCorruption = extraCorruption;
            }
        }

        // Velocidad: Media = 1, Muy rápida = 0,55, Lenta = 1,5 (tiempo entre ataques).
        private static readonly Dictionary<string, WeaponStats> Weapons = new Dictionary<string, WeaponStats>
        {
            { "espada_sangre", new WeaponStats(10, 1f) },
            { "dagas_gemelas", new WeaponStats(6, 0.55f) },
            { "hacha_verdugo", new WeaponStats(18, 1.5f) },
            { "lanza_hueso", new WeaponStats(12, 1f, reachX: 1.4f) },          // más alcance
            { "guadana_maldita", new WeaponStats(15, 1f, 1.15f, 1.6f) },       // golpe en arco
            { "arco_espinas", new WeaponStats(8, 1f) },                        // daño por flecha (a distancia)
        };

        private static readonly Dictionary<string, ArmorStats> Armors = new Dictionary<string, ArmorStats>
        {
            { "armadura_sangre", new ArmorStats(0.10f) },
            { "cota_hueso", new ArmorStats(0.20f) },
            { "manto_penitente", new ArmorStats(0.05f, speed: 1.10f) },
            { "coraza_caido", new ArmorStats(0.30f, speed: 0.90f) },
            { "vestidura_corrupta", new ArmorStats(0.15f, extraCorruption: 2) },
        };

        public static WeaponStats Weapon(string id) =>
            id != null && Weapons.TryGetValue(id, out WeaponStats w) ? w : Weapons["espada_sangre"];

        public static ArmorStats Armor(string id) =>
            id != null && Armors.TryGetValue(id, out ArmorStats a) ? a : Armors["armadura_sangre"];

        /// <summary>Arma equipada en la run.</summary>
        public static WeaponStats CurrentWeapon => Weapon(RunState.WeaponId);

        /// <summary>Armadura equipada en la run.</summary>
        public static ArmorStats CurrentArmor => Armor(RunState.ArmorId);

        /// <summary>Protección real: 0 si la armadura está rota (0 hits).</summary>
        public static float CurrentProtection => RunState.ArmorHits > 0 ? CurrentArmor.Protection : 0f;
    }
}
