using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Progress
{
    public enum ShopCategory
    {
        Mejoras,
        Habilidades,
        Armas,
        Armaduras
    }

    [Serializable]
    public class ShopItem
    {
        [Tooltip("Identificador interno. No lo cambies después de publicar: es la clave del guardado.")]
        public string id;

        public string displayName;
        public ShopCategory category;

        [TextArea(2, 4)] public string description;

        [Tooltip("Datos que se muestran en dos columnas, uno por línea con el formato \"Etiqueta: valor\" (por ejemplo \"Daño: 18\").")]
        [TextArea(1, 4)] public string stats;

        [Tooltip("Icono de 16 × 16 (Assets/Game/Sprites/UI/Iconos).")]
        public Sprite icon;

        [Tooltip("Costo en Esencias de cada nivel. Un solo valor = se desbloquea una vez. Vacío = viene desbloqueado desde el inicio.")]
        public int[] levelCosts = new int[0];

        public bool IsInitial => levelCosts == null || levelCosts.Length == 0;
        public int MaxLevel => IsInitial ? 0 : levelCosts.Length;

        public ShopItem() { } // necesario para que Unity pueda crear elementos desde el Inspector

        public ShopItem(string id, string displayName, ShopCategory category, string description, string stats,
            params int[] levelCosts)
        {
            this.id = id;
            this.displayName = displayName;
            this.category = category;
            this.description = description;
            this.stats = stats;
            this.levelCosts = levelCosts;
        }
    }

    /// <summary>
    /// Lo que se vende en la tienda (los Altares del Hub). Se edita desde el Inspector:
    /// Assets/Game/Data/CatalogoTienda.asset. Los valores por defecto salen del High Concept.
    /// </summary>
    [CreateAssetMenu(fileName = "CatalogoTienda", menuName = "Blood and Essence/Catálogo de la tienda")]
    public class ShopCatalog : ScriptableObject
    {
        // Identificadores que también usa el juego (PlayerProgress).
        public const string IdVitalidad = "vitalidad";
        public const string IdCorrupcion = "corrupcion";

        public List<ShopItem> items = new List<ShopItem>();

        public ShopItem Find(string id)
        {
            foreach (ShopItem item in items)
            {
                if (item != null && item.id == id) return item;
            }
            return null;
        }

        public IEnumerable<ShopItem> ItemsIn(ShopCategory category)
        {
            foreach (ShopItem item in items)
            {
                if (item != null && item.category == category)
                    yield return item;
            }
        }

        public static string CategoryName(ShopCategory category)
        {
            switch (category)
            {
                case ShopCategory.Mejoras: return "Mejoras";
                case ShopCategory.Habilidades: return "Habilidades";
                case ShopCategory.Armas: return "Armas";
                default: return "Armaduras";
            }
        }

        /// <summary>Rellena el catálogo con los valores del High Concept.</summary>
        public void ResetToDesignValues()
        {
            items = new List<ShopItem>
            {
                // --- Mejoras permanentes (pestañas Vitalidad y Corrupción de los Altares) ---
                new ShopItem(IdVitalidad, "Vitalidad", ShopCategory.Mejoras,
                    "+20 de vida máxima por nivel.",
                    "", 3, 5, 8),
                new ShopItem(IdCorrupcion, "Corrupción", ShopCategory.Mejoras,
                    "+15 de corrupción máxima por nivel.",
                    "", 3, 5, 8),

                // --- Habilidades (se equipan hasta dos) ---
                new ShopItem("disparo_corrupcion", "Disparo de corrupción", ShopCategory.Habilidades,
                    "Dispara un cristal que atraviesa enemigos y hace 15 de daño.",
                    "Corrupción: 10\nRecarga: 1 s"),
                new ShopItem("embestida_sangrienta", "Embestida sangrienta", ShopCategory.Habilidades,
                    "Dash horizontal que hace 10 de daño. Eres invulnerable durante el recorrido.",
                    "Corrupción: 15\nRecarga: 3 s", 4),
                new ShopItem("estallido", "Estallido", ShopCategory.Habilidades,
                    "Onda alrededor del guerrero: 20 de daño y empuja a los enemigos.",
                    "Corrupción: 25\nRecarga: 6 s", 5),
                new ShopItem("drenar", "Drenar", ShopCategory.Habilidades,
                    "El siguiente golpe cura el 50 % del daño que hace.",
                    "Corrupción: 20\nRecarga: 8 s", 6),
                new ShopItem("lluvia_cristales", "Lluvia de cristales", ShopCategory.Habilidades,
                    "5 cristales caen frente al guerrero, 12 de daño cada uno.",
                    "Corrupción: 35\nRecarga: 10 s", 8),

                // --- Armas (se desbloquean aquí y se compran al Mercader) ---
                new ShopItem("espada_sangre", "Espada de sangre", ShopCategory.Armas,
                    "El arma inicial del guerrero.",
                    "Daño: 10\nVelocidad: Media\nHits: 60"),
                new ShopItem("dagas_gemelas", "Dagas gemelas", ShopCategory.Armas,
                    "Dos hojas ligeras para golpear muy rápido.",
                    "Daño: 6\nVelocidad: Muy rápida\nHits: 90", 4),
                new ShopItem("hacha_verdugo", "Hacha del verdugo", ShopCategory.Armas,
                    "Lenta, pero cada golpe pesa.",
                    "Daño: 18\nVelocidad: Lenta\nHits: 40", 5),
                new ShopItem("lanza_hueso", "Lanza de hueso", ShopCategory.Armas,
                    "Golpea desde más lejos.",
                    "Daño: 12\nVelocidad: Media\nAlcance: Largo\nHits: 50", 6),
                new ShopItem("guadana_maldita", "Guadaña maldita", ShopCategory.Armas,
                    "Golpe en arco que alcanza a varios enemigos.",
                    "Daño: 15\nVelocidad: Media\nHits: 45", 8),
                new ShopItem("arco_espinas", "Arco de espinas", ShopCategory.Armas,
                    "Dispara flechas desde lejos. El tercer disparo es una ráfaga de tres.",
                    "Daño: 8 por flecha\nVelocidad: Media\nAlcance: A distancia\nHits: 70", 10),

                // --- Armaduras (se desbloquean aquí y se compran al Mercader) ---
                new ShopItem("armadura_sangre", "Armadura de sangre", ShopCategory.Armaduras,
                    "La armadura inicial del guerrero.",
                    "Protección: 10 %\nHits: 20"),
                new ShopItem("cota_hueso", "Cota de hueso", ShopCategory.Armaduras,
                    "Más protección, sin penalizaciones.",
                    "Protección: 20 %\nHits: 25", 4),
                new ShopItem("manto_penitente", "Manto del penitente", ShopCategory.Armaduras,
                    "Poca protección, pero te mueves más rápido.",
                    "Protección: 5 %\nHits: 15\nVelocidad: +10 %", 5),
                new ShopItem("coraza_caido", "Coraza del caído", ShopCategory.Armaduras,
                    "La mayor protección, a costa de velocidad.",
                    "Protección: 30 %\nHits: 30\nVelocidad: -10 %", 7),
                new ShopItem("vestidura_corrupta", "Vestidura corrupta", ShopCategory.Armaduras,
                    "Cada golpe alimenta tu corrupción.",
                    "Protección: 15 %\nHits: 20\nCorrupción: +2 por golpe", 8),
            };
        }
    }
}
