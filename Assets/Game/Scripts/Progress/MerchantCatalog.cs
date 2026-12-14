using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Progress
{
    public enum MerchantItemKind
    {
        Pocion,
        Arma,
        Armadura
    }

    [Serializable]
    public class MerchantItem
    {
        [Tooltip("Para armas y armaduras, el mismo id que en el CatalogoTienda (se desbloquean en los Altares).")]
        public string id;
        public string displayName;
        public MerchantItemKind kind;
        [TextArea(2, 4)] public string description;
        public Sprite icon;

        [Tooltip("Precio en Cristales de Sangre.")]
        public int price;

        [Tooltip("Hits de durabilidad (solo armas y armaduras).")]
        public int maxHits;

        [Tooltip("Si es false no aparece en el Mercader (por ejemplo el equipo inicial), pero la Forja lo usa para mostrar nombre e icono.")]
        public bool forSale = true;

        public MerchantItem() { }

        public MerchantItem(string id, string displayName, MerchantItemKind kind, string description, int price,
            int maxHits = 0, bool forSale = true)
        {
            this.id = id;
            this.displayName = displayName;
            this.kind = kind;
            this.description = description;
            this.price = price;
            this.maxHits = maxHits;
            this.forSale = forSale;
        }
    }

    /// <summary>
    /// Lo que vende el Mercader Errante (con Cristales, durante la run) y los datos del equipo que usa la Forja.
    /// Se edita desde el Inspector: Assets/Game/Data/CatalogoMercader.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "CatalogoMercader", menuName = "Blood and Essence/Catálogo del Mercader")]
    public class MerchantCatalog : ScriptableObject
    {
        public List<MerchantItem> items = new List<MerchantItem>();

        public MerchantItem Find(string id)
        {
            foreach (MerchantItem item in items)
            {
                if (item != null && item.id == id) return item;
            }
            return null;
        }

        public IEnumerable<MerchantItem> ForSale()
        {
            foreach (MerchantItem item in items)
            {
                if (item != null && item.forSale) yield return item;
            }
        }

        /// <summary>Valores del High Concept (precios de las armas y armaduras = los que indica el CatalogoTienda).</summary>
        public void ResetToDesignValues()
        {
            items = new List<MerchantItem>
            {
                new MerchantItem("pocion_vida", "Poción de vida", MerchantItemKind.Pocion,
                    "Recupera 40 de vida.", 25),
                new MerchantItem("pocion_corrupcion", "Poción de corrupción", MerchantItemKind.Pocion,
                    "Recupera 30 de corrupción.", 20),
                new MerchantItem("pocion_vida_temporal", "Poción de vida temporal", MerchantItemKind.Pocion,
                    "+25 de vida máxima hasta el final de la zona.", 50),
                new MerchantItem("pocion_escudo", "Poción de escudo", MerchantItemKind.Pocion,
                    "Anula por completo el siguiente golpe recibido.", 40),
                new MerchantItem("aceite_fuego", "Aceite de fuego", MerchantItemKind.Pocion,
                    "Tu arma quema durante 30 s: +5 de daño y quemadura de 2 por segundo durante 3 s.", 35),

                new MerchantItem("espada_sangre", "Espada de sangre", MerchantItemKind.Arma,
                    "El arma inicial del guerrero.", 0, 60, forSale: false),
                new MerchantItem("dagas_gemelas", "Dagas gemelas", MerchantItemKind.Arma,
                    "Dos hojas ligeras para golpear muy rápido.", 50, 90),
                new MerchantItem("hacha_verdugo", "Hacha del verdugo", MerchantItemKind.Arma,
                    "Lenta, pero cada golpe pesa.", 70, 40),
                new MerchantItem("lanza_hueso", "Lanza de hueso", MerchantItemKind.Arma,
                    "Golpea desde más lejos.", 80, 50),
                new MerchantItem("guadana_maldita", "Guadaña maldita", MerchantItemKind.Arma,
                    "Golpe en arco que alcanza a varios enemigos.", 100, 45),
                new MerchantItem("arco_espinas", "Arco de espinas", MerchantItemKind.Arma,
                    "Dispara flechas desde lejos. El tercer disparo es una ráfaga de tres.", 150, 70),

                new MerchantItem("armadura_sangre", "Armadura de sangre", MerchantItemKind.Armadura,
                    "La armadura inicial del guerrero.", 0, 20, forSale: false),
                new MerchantItem("cota_hueso", "Cota de hueso", MerchantItemKind.Armadura,
                    "Más protección, sin penalizaciones.", 60, 25),
                new MerchantItem("manto_penitente", "Manto del penitente", MerchantItemKind.Armadura,
                    "Poca protección, pero te mueves más rápido.", 60, 15),
                new MerchantItem("coraza_caido", "Coraza del caído", MerchantItemKind.Armadura,
                    "La mayor protección, a costa de velocidad.", 90, 30),
                new MerchantItem("vestidura_corrupta", "Vestidura corrupta", MerchantItemKind.Armadura,
                    "Cada golpe alimenta tu corrupción.", 90, 20),
            };
        }
    }
}
