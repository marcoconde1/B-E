using _Scripts.Player;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Pruebas de las armas del jugador en Play (escriben en la consola).</summary>
    public static class PruebasArmas
    {
        [MenuItem("Blood and Essence/Jugador/Pruebas/Ir a la Zona 1 (en Play)")]
        public static void IrZona1() { if (!EditorApplication.isPlaying) return; UnityEngine.SceneManagement.SceneManager.LoadScene("Zona 1"); }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Dar espada y soltar unas dagas compradas (en Play)")]
        public static void SoltarDagas()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            if (jugador == null) { Debug.LogWarning("[Armas] No hay jugador."); return; }
            if (!jugador.HasWeapon) jugador.EquipSword();
            var config = jugador.ConfigDe("dagas_gemelas");
            WeaponPickup.SoltarCompra("dagas_gemelas", 40, jugador.SpriteDeArma("dagas_gemelas"));
            Debug.Log($"[Armas] dagas soltadas; sprite={(config != null && config.weaponSprite ? config.weaponSprite.name : "ninguno")}");
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Poner las dagas en la mano (en Play)")]
        public static void DagasEnMano()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            Game.Progress.RunState.EquipWeapon("dagas_gemelas", 40);
            Estado();
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Estado del arma (en Play)")]
        public static void Estado()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            if (jugador == null) { Debug.LogWarning("[Armas] No hay jugador."); return; }
            var anim = jugador.GetComponentInChildren<Animator>();
            var R = typeof(Game.Progress.RunState);
            string txt = $"[Armas] run: hueco0={Game.Progress.RunState.WeaponIdAt(0)}({Game.Progress.RunState.WeaponHitsAt(0)}/{Game.Progress.RunState.WeaponMaxHitsAt(0)}) " +
                         $"hueco1={Game.Progress.RunState.WeaponIdAt(1)}({Game.Progress.RunState.WeaponHitsAt(1)}/{Game.Progress.RunState.WeaponMaxHitsAt(1)}) mano={Game.Progress.RunState.ActiveWeaponSlot} | " +
                         $"run={Game.Progress.RunState.WeaponId} tieneArma={jugador.HasWeapon} activa={jugador.ActiveSlotIndex} " +
                         $"huecos=[{Nombre(jugador.InventorySlots[0])}, {Nombre(jugador.InventorySlots[1])}] " +
                         $"animator={(anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.name : "-")}";
            foreach (var h in jugador.GetComponentsInChildren<SwordHitbox>(true))
            {
                if (!h.gameObject.activeInHierarchy) continue;
                var sr = h.GetComponentInChildren<SpriteRenderer>(true);
                txt += $"\n  {h.gameObject.name}: activo={h.gameObject.activeInHierarchy} " +
                       (sr == null ? "sin SpriteRenderer" :
                           $"sprite={(sr.sprite ? sr.sprite.name : "NINGUNO")} visible={sr.enabled} color={sr.color} orden={sr.sortingOrder} " +
                           $"pos={h.transform.localPosition} escala={h.transform.lossyScale}");
            }
            Debug.Log(txt);
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Matar al enemigo más cercano (en Play)")]
        public static void MatarEnemigo()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            EnemyHealth cerca = null; float mejor = float.MaxValue;
            foreach (var e in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            {
                if (e.IsDead) continue;
                float d = jugador != null ? Vector2.Distance(e.transform.position, jugador.transform.position) : 0f;
                if (d < mejor) { mejor = d; cerca = e; }
            }
            if (cerca == null) { Debug.LogWarning("[Botín] No hay enemigos vivos."); return; }
            int antes = Object.FindObjectsByType<Game.Loot.CurrencyPickup>(FindObjectsSortMode.None).Length;
            cerca.TakeDamage(99999, Vector2.zero, 0f);
            int despues = Object.FindObjectsByType<Game.Loot.CurrencyPickup>(FindObjectsSortMode.None).Length;
            var loot = cerca.GetComponent<Game.Loot.EnemyLoot>();
            Debug.Log($"[Botín] maté a {cerca.name} (a {mejor:0.0} u) muerto={cerca.IsDead} EnemyLoot={(loot ? loot.Crystals.ToString() : "NO")} " +
                      $"piezas antes={antes} después={despues} cristales={Game.Progress.RunState.Crystals}");
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Golpear al enemigo más cercano con el arma (en Play)")]
        public static void GolpearConArma()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            if (jugador == null) return;
            EnemyHealth cerca = null; float mejor = float.MaxValue;
            foreach (var e in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            {
                if (e.IsDead) continue;
                float d = Vector2.Distance(e.transform.position, jugador.transform.position);
                if (d < mejor) { mejor = d; cerca = e; }
            }
            if (cerca == null) return;
            jugador.transform.position = cerca.transform.position + Vector3.left * 0.5f;
            var t = jugador.transform; t.localScale = new Vector3(Mathf.Abs(t.localScale.x), t.localScale.y, 1f);
            SwordHitbox hb = null;
            foreach (var h in jugador.GetComponentsInChildren<SwordHitbox>()) { hb = h; break; }
            if (hb == null) { Debug.LogWarning("[Botín] no hay hitbox activo"); return; }
            int antes = Game.Progress.RunState.Crystals;
            hb.PrepareAttack(999, 0f);
            hb.EnableHitbox();
            int frames = 0;
            EditorApplication.CallbackFunction cb = null;
            cb = () =>
            {
                if (++frames < 30 && !cerca.IsDead) return;
                EditorApplication.update -= cb;
                hb.DisableHitbox();
                int piezas = Object.FindObjectsByType<Game.Loot.CurrencyPickup>(FindObjectsSortMode.None).Length;
                Debug.Log($"[Botín] golpe con {hb.name} a {cerca.name}: muerto={cerca.IsDead} piezas={piezas} cristales {antes}->{Game.Progress.RunState.Crystals}");
            };
            EditorApplication.update += cb;
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Armas en la escena (en Play)")]
        public static void ArmasEnEscena()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            string t = "[Armas] en la escena:";
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sr.sprite == null || !sr.sprite.name.StartsWith("arma_")) continue;
                string ruta = sr.name; for (var p = sr.transform.parent; p != null; p = p.parent) ruta = p.name + "/" + ruta;
                t += $"\n  {ruta} [{sr.gameObject.scene.name}] sprite={sr.sprite.name} activo={sr.gameObject.activeInHierarchy} visible={sr.enabled} pos={(Vector2)sr.transform.position}";
            }
            Debug.Log(t);
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Tamaño de las E (en Play)")]
        public static void TamanoE()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            string t = "[E] tamaño en el mundo:";
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (sr.sprite == null || !sr.sprite.name.StartsWith("indicador_interactuar")) continue;
                bool antes = sr.gameObject.activeSelf;
                sr.gameObject.SetActive(true);
                sr.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                t += $"\n  {sr.transform.parent?.name}/{sr.name}: {sr.bounds.size.x:0.000} x {sr.bounds.size.y:0.000} (IndicadorE={(sr.GetComponent<IndicadorE>() != null)})";
                sr.gameObject.SetActive(antes);
            }
            Debug.Log(t);
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Arco/Dar el arco (en Play)")]
        public static void DarArco()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            if (jugador == null) return;
            Game.Progress.RunState.EquipWeapon("arco_espinas", 70);
            if (!jugador.HasWeapon) jugador.EquipSword();
            Estado();
        }

        private static void Disparar(int flechas, bool cargado)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            if (jugador == null) return;
            typeof(PlayerAttack).GetMethod("DispararArco", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(jugador, new object[] { flechas, cargado });
        }

        private static void Campo(PlayerAttack j, string nombre, object valor) =>
            typeof(PlayerAttack).GetField(nombre, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(j, valor);

        [MenuItem("Blood and Essence/Jugador/Pruebas/Arco/Apuntar sin disparar (en Play)")]
        public static void Apuntar()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var j = Object.FindAnyObjectByType<PlayerAttack>();
            if (j != null) Campo(j, "apuntarHasta", Time.time + 60f);
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Arco/Cargar a medias (en Play)")]
        public static void CargarMedio() => Cargar(0.5f);

        [MenuItem("Blood and Essence/Jugador/Pruebas/Arco/Cargar del todo (en Play)")]
        public static void CargarTodo() => Cargar(2f);

        private static void Cargar(float segundos)
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var j = Object.FindAnyObjectByType<PlayerAttack>();
            if (j == null) return;
            Campo(j, "isCharging", true);
            Campo(j, "chargeTimer", segundos);
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Andar cargando la espada (en Play)")]
        public static void AndarCargando()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var j = Object.FindAnyObjectByType<PlayerAttack>();
            if (j == null) return;
            Campo(j, "isCharging", true);
            Campo(j, "isChargeAnimPlaying", true);
            Campo(j, "chargeTimer", 0.5f);
            var anim = j.GetComponentInChildren<Animator>();
            if (anim != null) { anim.SetBool("isCharging", true); anim.SetTrigger("chargeStart"); }
            PlayerMovement.PruebaAndar = 1f;
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Parar de andar y soltar (en Play)")]
        public static void PararDeAndar()
        {
            PlayerMovement.PruebaAndar = 0f;
            if (!EditorApplication.isPlaying) return;
            var j = Object.FindAnyObjectByType<PlayerAttack>();
            if (j == null) return;
            Campo(j, "isCharging", false);
            var anim = j.GetComponentInChildren<Animator>();
            if (anim != null) anim.SetBool("isCharging", false);
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Arco/Bajar el arco (en Play)")]
        public static void Bajar()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var j = Object.FindAnyObjectByType<PlayerAttack>();
            if (j == null) return;
            Campo(j, "apuntarHasta", 0f);
            typeof(PlayerAttack).GetMethod("ResetCharge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(j, null);
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Arco/Disparar una flecha (en Play)")]
        public static void Disparar1() => Disparar(1, false);

        [MenuItem("Blood and Essence/Jugador/Pruebas/Arco/Tercer disparo, tres seguidas (en Play)")]
        public static void Disparar3() => Disparar(3, false);

        [MenuItem("Blood and Essence/Jugador/Pruebas/Arco/Ráfaga cargada de seis (en Play)")]
        public static void DispararCargado() => Disparar(6, true);

        [MenuItem("Blood and Essence/Jugador/Pruebas/Cambiar de arma, como la F (en Play)")]
        public static void CambiarArma()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            if (jugador != null) jugador.SwapWeapon();
            Estado();
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Soltar un hacha comprada (en Play)")]
        public static void SoltarHacha()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            if (jugador == null) return;
            WeaponPickup.SoltarCompra("hacha_verdugo", 50, jugador.SpriteDeArma("hacha_verdugo"));
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Recoger el arma del suelo más cercana, como la E (en Play)")]
        public static void RecogerCercana()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            WeaponPickup cerca = null; float mejor = float.MaxValue;
            foreach (var p in Object.FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None))
            {
                float d = Vector2.Distance(p.transform.position, jugador.transform.position);
                if (d < mejor) { mejor = d; cerca = p; }
            }
            if (cerca == null) { Debug.LogWarning("[Armas] No hay armas en el suelo."); return; }
            var tipo = typeof(WeaponPickup);
            var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            tipo.GetField("playerInRange", f).SetValue(cerca, jugador);
            if (tipo.GetField("idCompra", f).GetValue(cerca) != null) tipo.GetMethod("RecogerCompra", f).Invoke(cerca, null);
            Estado();
            ArmasEnEscena();
        }

        [MenuItem("Blood and Essence/Jugador/Pruebas/Estado del botín (en Play)")]
        public static void EstadoBotin()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var jugador = Object.FindAnyObjectByType<PlayerAttack>();
            string t = $"[Botín] cristales={Game.Progress.RunState.Crystals} jugador={(jugador ? (Vector2)jugador.transform.position : Vector2.zero)}";
            foreach (var p in Object.FindObjectsByType<Game.Loot.CurrencyPickup>(FindObjectsSortMode.None))
            {
                var sr = p.GetComponent<SpriteRenderer>();
                t += $"\n  {p.name} {p.Currency} x{p.Amount} pos={(Vector2)p.transform.position} activo={p.isActiveAndEnabled} visible={(sr && sr.enabled && sr.sprite)} orden={(sr ? sr.sortingOrder : -1)}";
            }
            Debug.Log(t);
        }

        private static string Nombre(WeaponConfig c) => c == null ? "vacío" : $"{c.weaponId}({c.weaponType})";
    }
}
