using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Progress
{
    public enum PurchaseResult
    {
        Ok,
        Initial,
        AlreadyOwned,
        MaxLevel,
        NotEnoughEssences
    }

    /// <summary>
    /// Progreso permanente (se conserva al morir): Esencias de los Caídos y lo comprado en la tienda.
    /// Se guarda en PlayerPrefs, en una de las tres partidas (ranuras): cada clave lleva delante "Partida{n}_".
    ///   PlayerProgress.Resumen(1)            // lo que muestra la pantalla de partidas
    ///   PlayerProgress.NuevaPartida(1)       // borra la ranura 1 y la deja como partida activa
    ///   PlayerProgress.Usar(1)               // continuar la partida 1
    ///   PlayerProgress.Borrar(1)
    ///
    /// Desde el juego:
    ///   PlayerProgress.AddEssences(3);              // al vencer a un minijefe
    ///   PlayerProgress.MaxHealth / MaxCorruption    // vida y corrupción máximas con las mejoras
    ///   PlayerProgress.IsUnlocked("dagas_gemelas")  // si el Mercader puede venderlas
    /// </summary>
    public static class PlayerProgress
    {
        private const string KeyEssences = "Essences";
        private const string LevelPrefix = "Shop_";

        public const int BaseHealth = 100;
        public const int HealthPerLevel = 20;
        public const int BaseCorruption = 50;
        public const int CorruptionPerLevel = 15;

        /// <summary>Se lanza cada vez que cambian las Esencias o se compra algo.</summary>
        public static event Action Changed;

        public static int Essences => PlayerPrefs.GetInt(K(KeyEssences), 0);

        public static int MaxHealth => BaseHealth + HealthPerLevel * GetLevel(ShopCatalog.IdVitalidad);
        public static int MaxCorruption => BaseCorruption + CorruptionPerLevel * GetLevel(ShopCatalog.IdCorrupcion);

        public static void AddEssences(int amount)
        {
            PlayerPrefs.SetInt(K(KeyEssences), Mathf.Max(0, Essences + amount));
            Guardar();
            Changed?.Invoke();
        }

        public static int GetLevel(string id) => PlayerPrefs.GetInt(K(LevelPrefix + id), 0);

        private const string ZonePrefix = "Zone_";

        /// <summary>Zona superada (se vence a su jefe). Se conserva al morir; desbloquea la siguiente zona.</summary>
        public static bool IsZoneCompleted(string zoneId) => PlayerPrefs.GetInt(K(ZonePrefix + zoneId), 0) == 1;

        public static void MarkZoneCompleted(string zoneId)
        {
            if (IsZoneCompleted(zoneId)) return;
            PlayerPrefs.SetInt(K(ZonePrefix + zoneId), 1);
            Guardar();
            Changed?.Invoke();
            ZoneCompleted?.Invoke(zoneId);
        }

        /// <summary>Avisos del HUD: se acaba de superar una zona (se desbloquea la siguiente).</summary>
        public static event System.Action<string> ZoneCompleted;

        public static bool IsOwned(ShopItem item) => item.IsInitial || GetLevel(item.id) > 0;

        public static bool IsUnlocked(string id, ShopCatalog catalog = null)
        {
            if (catalog != null)
            {
                foreach (ShopItem item in catalog.items)
                {
                    if (item.id == id) return IsOwned(item);
                }
            }
            return GetLevel(id) > 0;
        }

        /// <summary>Costo del siguiente nivel, o -1 si ya no se puede comprar.</summary>
        public static int NextCost(ShopItem item)
        {
            if (item.IsInitial) return -1;
            int level = GetLevel(item.id);
            return level < item.MaxLevel ? item.levelCosts[level] : -1;
        }

        public static PurchaseResult CanBuy(ShopItem item)
        {
            if (item.IsInitial) return PurchaseResult.Initial;

            int cost = NextCost(item);
            if (cost < 0) return item.MaxLevel > 1 ? PurchaseResult.MaxLevel : PurchaseResult.AlreadyOwned;
            if (cost > Essences) return PurchaseResult.NotEnoughEssences;
            return PurchaseResult.Ok;
        }

        public static PurchaseResult TryBuy(ShopItem item)
        {
            PurchaseResult result = CanBuy(item);
            if (result != PurchaseResult.Ok) return result;

            int cost = NextCost(item);
            PlayerPrefs.SetInt(K(KeyEssences), Essences - cost);
            PlayerPrefs.SetInt(K(LevelPrefix + item.id), GetLevel(item.id) + 1);
            Guardar();

            Changed?.Invoke();
            return PurchaseResult.Ok;
        }

        // ---- Habilidades equipadas (huecos I y II) ----

        private const string EquipPrefix = "Equip_";
        public const string DefaultSkill = "disparo_corrupcion";

        /// <summary>Id de la habilidad equipada en el hueco 0 (I) o 1 (II); "" si está vacío.</summary>
        public static string GetEquipped(int slot) =>
            PlayerPrefs.GetString(K(EquipPrefix + slot), slot == 0 ? DefaultSkill : "");

        /// <summary>Hueco (0 o 1) donde está equipada la habilidad, o -1.</summary>
        public static int EquippedSlot(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            if (GetEquipped(0) == id) return 0;
            if (GetEquipped(1) == id) return 1;
            return -1;
        }

        /// <summary>
        /// Rota la habilidad por los huecos: sin equipar → I (o II si I está ocupado y II libre) → II → sin equipar.
        /// </summary>
        public static void CycleEquip(string id)
        {
            int slot = EquippedSlot(id);
            if (slot == 0)
            {
                string other = GetEquipped(1);
                SetEquipped(1, id);
                SetEquipped(0, other);
            }
            else if (slot == 1)
            {
                SetEquipped(1, "");
            }
            else if (GetEquipped(0) != "" && GetEquipped(1) == "")
            {
                SetEquipped(1, id);
            }
            else
            {
                SetEquipped(0, id);
            }
            Guardar();
            Changed?.Invoke();
        }

        private static void SetEquipped(int slot, string id) => PlayerPrefs.SetString(K(EquipPrefix + slot), id);

        /// <summary>Borra las Esencias y todo lo comprado de la partida activa (para pruebas).</summary>
        public static void ResetAll(ShopCatalog catalog) => NuevaPartida(RanuraActiva);

        // ------------------------------------------------------------------ partidas (tres ranuras)

        public const int Ranuras = 3;
        private const string KeyActiva = "PartidaActiva";
        private const string KeyUsada = "Usada";
        private const string KeyFecha = "Fecha";
        private const string KeyMigrado = "PartidasMigradas";
        private static readonly string[] Zonas = { "zona1", "zona2" };

        /// <summary>Partida en la que se guarda ahora (0, 1 o 2).</summary>
        public static int RanuraActiva => Mathf.Clamp(PlayerPrefs.GetInt(KeyActiva, 0), 0, Ranuras - 1);

        private static string K(string clave) => K(RanuraActiva, clave);

        // ------------------------------------------------------------------ guías (una vez por partida)
        private const string GuiaPrefix = "Guia_";
        /// <summary>Guías que salen la primera vez (GuiaPrimeraVez). Se borran con la partida.</summary>
        public static readonly string[] Guias = { "Hub", "Zona 1", "Zona 2" };
        public static bool GuiaVista(string id) => PlayerPrefs.GetInt(K(GuiaPrefix + id), 0) == 1;
        public static void MarcarGuia(string id) { PlayerPrefs.SetInt(K(GuiaPrefix + id), 1); PlayerPrefs.Save(); }
        private static string K(int ranura, string clave) { Migrar(); return $"Partida{ranura}_{clave}"; }

        /// <summary>Lo que se ve de una partida en la pantalla de partidas.</summary>
        public struct ResumenPartida
        {
            public bool existe;
            public int esencias;
            public int zonas;      // zonas superadas (0, 1 o 2)
            public int mejoras;    // niveles comprados en los Altares
            public string fecha;   // última vez que se guardó
        }

        public static bool Existe(int ranura) => PlayerPrefs.GetInt(K(ranura, KeyUsada), 0) == 1;

        public static ResumenPartida Resumen(int ranura)
        {
            var r = new ResumenPartida { existe = Existe(ranura) };
            if (!r.existe) return r;
            r.esencias = PlayerPrefs.GetInt(K(ranura, KeyEssences), 0);
            foreach (string z in Zonas) if (PlayerPrefs.GetInt(K(ranura, ZonePrefix + z), 0) == 1) r.zonas++;
            foreach (string id in IdsTienda()) r.mejoras += PlayerPrefs.GetInt(K(ranura, LevelPrefix + id), 0);
            r.fecha = PlayerPrefs.GetString(K(ranura, KeyFecha), "");
            return r;
        }

        /// <summary>Continuar una partida: a partir de ahora todo se guarda en ella.</summary>
        public static void Usar(int ranura)
        {
            PlayerPrefs.SetInt(KeyActiva, Mathf.Clamp(ranura, 0, Ranuras - 1));
            PlayerPrefs.SetInt(K(KeyUsada), 1);
            Guardar();
        }

        /// <summary>Partida nueva en esa ranura (borra lo que hubiera) y la deja activa.</summary>
        public static void NuevaPartida(int ranura)
        {
            Borrar(ranura);
            Usar(ranura);
        }

        /// <summary>Borra la partida de esa ranura.</summary>
        public static void Borrar(int ranura)
        {
            PlayerPrefs.DeleteKey(K(ranura, KeyUsada));
            PlayerPrefs.DeleteKey(K(ranura, KeyFecha));
            foreach (string clave in ClavesDePartida()) PlayerPrefs.DeleteKey(K(ranura, clave));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void Guardar()
        {
            PlayerPrefs.SetString(K(KeyFecha), DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            PlayerPrefs.Save();
        }

        /// <summary>Todas las claves que guarda una partida (sin el prefijo de la ranura).</summary>
        private static List<string> ClavesDePartida()
        {
            var claves = new List<string> { KeyEssences, EquipPrefix + 0, EquipPrefix + 1 };
            foreach (string z in Zonas) claves.Add(ZonePrefix + z);
            foreach (string g in Guias) claves.Add(GuiaPrefix + g);
            foreach (string id in IdsTienda()) claves.Add(LevelPrefix + id);
            return claves;
        }

        private static List<string> _idsTienda;

        private static List<string> IdsTienda()
        {
            if (_idsTienda != null) return _idsTienda;
            var catalogo = ScriptableObject.CreateInstance<ShopCatalog>();
            catalogo.ResetToDesignValues();
            _idsTienda = new List<string>();
            foreach (ShopItem item in catalogo.items) _idsTienda.Add(item.id);
            if (Application.isPlaying) UnityEngine.Object.Destroy(catalogo); else UnityEngine.Object.DestroyImmediate(catalogo);
            return _idsTienda;
        }

        private static bool _migrando, _migrado;

        /// <summary>
        /// Antes no había partidas: el progreso estaba guardado sin prefijo. La primera vez lo pasa a la partida 1.
        /// </summary>
        private static void Migrar()
        {
            if (_migrado || _migrando) return;
            if (PlayerPrefs.GetInt(KeyMigrado, 0) == 1) { _migrado = true; return; }
            _migrando = true;
            bool habia = false;
            foreach (string clave in ClavesDePartida())
            {
                if (!PlayerPrefs.HasKey(clave)) continue;
                habia = true;
                string destino = $"Partida0_{clave}";
                if (clave.StartsWith(EquipPrefix)) PlayerPrefs.SetString(destino, PlayerPrefs.GetString(clave));
                else PlayerPrefs.SetInt(destino, PlayerPrefs.GetInt(clave));
                PlayerPrefs.DeleteKey(clave);
            }
            if (habia)
            {
                PlayerPrefs.SetInt("Partida0_" + KeyUsada, 1);
                PlayerPrefs.SetString("Partida0_" + KeyFecha, DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            }
            PlayerPrefs.SetInt(KeyMigrado, 1);
            PlayerPrefs.Save();
            _migrando = false;
            _migrado = true;
        }
    }
}
