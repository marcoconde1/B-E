using System.Collections.Generic;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Crea Resources/ArtePantallas.asset con el arte de UI/Pantallas y las fuentes, y prueba cada pantalla en Play.
    /// </summary>
    public static class PruebasPantallas
    {
        private const string Ruta = "Assets/Game/Resources/ArtePantallas.asset";
        private const string Raiz = "Assets/Game/Sprites/UI";

        [MenuItem("Blood and Essence/Pantallas/Probar los avisos (en Play)")]
        public static void ProbarAvisos()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            Pantallas.Aviso("¡ARMA ROTA! DAÑO A LA MITAD", PlayerHud.Icono(Game.Progress.RunState.WeaponId), Pantallas.TipoAviso.Peligro);
            Pantallas.Aviso("POCIONES LLENAS (3/3)", PlayerHud.Icono("pocion_vida"));
            Pantallas.Aviso("ZONA II DESBLOQUEADA", null, Pantallas.TipoAviso.Esencia);
        }

        [MenuItem("Blood and Essence/Pantallas/Probar los números flotantes (en Play)")]
        public static void ProbarNumeros()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var j = Object.FindAnyObjectByType<_Scripts.Player.PlayerHealth>();
            if (j == null) return;
            Vector3 p = j.transform.position;
            Pantallas.Numero(p + new Vector3(-2.5f, 1.8f), 15, Pantallas.TipoNumero.Cristales);
            Pantallas.Numero(p + new Vector3(0f, 2.2f), 12, Pantallas.TipoNumero.Dano);
            Pantallas.Numero(p + new Vector3(2.5f, 1.8f), 1, Pantallas.TipoNumero.Esencias);
        }

        [MenuItem("Blood and Essence/Pantallas/Probar la viñeta, vida al 20 % (en Play)")]
        public static void ProbarVineta()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var j = Object.FindAnyObjectByType<_Scripts.Player.PlayerHealth>();
            if (j == null) return;
            var campo = typeof(_Scripts.Player.PlayerHealth).GetField("currentHealth",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            campo?.SetValue(j, Mathf.Max(1, Mathf.RoundToInt(j.MaxHealth * 0.2f)));
        }

        [MenuItem("Blood and Essence/Pantallas/Probar la barra del jefe, 60 de daño (en Play)")]
        public static void ProbarBarraJefe()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            BossBase jefe = BossBase.Actual != null ? BossBase.Actual : Object.FindAnyObjectByType<BossBase>();
            if (jefe == null) { Debug.LogWarning("No hay ningún jefe en la escena."); return; }
            jefe.RecibirDano(60f, false); // lo activa si no lo estaba
        }

        [MenuItem("Blood and Essence/Pantallas/Crear o actualizar el arte")]
        public static void CrearArte()
        {
            var arte = AssetDatabase.LoadAssetAtPath<ArtePantallas>(Ruta);
            bool nuevo = arte == null;
            if (nuevo) arte = ScriptableObject.CreateInstance<ArtePantallas>();

            arte.fuentePeque = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Fonts/BE_Peque.asset");
            arte.fuenteTitulo = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Fonts/BE_Titulo.asset");
            arte.logo = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Game/Sprites/MainMenu/menu_titulo.png");
            arte.tramado = new Sprite[17];
            for (int i = 0; i <= 16; i++) arte.tramado[i] = S($"transicion_tramado_{i:00}");
            arte.oscurecer = S("pantalla_oscurecer");
            arte.iconoCristal = S("hud_icono_cristal");
            arte.iconoEsencia = S("hud_icono_esencia");
            arte.cristalCarga = new Sprite[4];
            for (int i = 0; i < 4; i++) arte.cristalCarga[i] = S($"carga_cristal_{i + 1}");
            arte.muerteTitulo = S("pantalla_muerte_titulo");
            arte.victoriaFondo = S("pantalla_victoria_fondo");
            arte.victoriaTitulo1 = S("pantalla_victoria_titulo_1");
            arte.victoriaTitulo2 = S("pantalla_victoria_titulo_2");
            arte.creditosTitulo = S("creditos_titulo");
            arte.creditosGracias = S("creditos_gracias");
            arte.marcoSangre = S("hud_marco_9slice_sangre");
            arte.siNormal = S("dialogo_boton_si_normal");
            arte.siHover = S("dialogo_boton_si_hover");
            arte.siPulsado = S("dialogo_boton_si_pulsado");
            arte.noNormal = S("dialogo_boton_no_normal");
            arte.noHover = S("dialogo_boton_no_hover");
            arte.noPulsado = S("dialogo_boton_no_pulsado");
            arte.avisoNormal = S("aviso_marco_normal");
            arte.avisoPeligro = S("aviso_marco_peligro");
            arte.avisoEsencia = S("aviso_marco_esencia");
            arte.tecla = S("hud_tecla");
            arte.jefeMarco = S("hud_jefe_marco");
            arte.jefeRelleno = S("hud_barra_relleno_jefe");
            arte.estela = S("hud_barra_relleno_estela");
            arte.vineta = S("hud_vineta_vida");

            if (nuevo) AssetDatabase.CreateAsset(arte, Ruta);
            EditorUtility.SetDirty(arte);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Pantallas] Arte {(nuevo ? "creado" : "actualizado")} en {Ruta}.");
        }

        private static Sprite S(string nombre)
        {
            foreach (string guid in AssetDatabase.FindAssets($"{nombre} t:Sprite", new[] { Raiz }))
            {
                string ruta = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(ruta) != nombre) continue;
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(ruta);
                if (s != null) return s;
            }
            Debug.LogWarning($"[Pantallas] No encuentro el sprite {nombre}.");
            return null;
        }

        private static bool EnPlay()
        {
            if (EditorApplication.isPlaying) { Pantallas.SinFundido = true; return true; }
            Debug.LogWarning("Esta prueba solo funciona en Play.");
            return false;
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: carga (recarga la escena, en Play)")]
        public static void Carga()
        {
            if (EnPlay()) Pantallas.CargarEscena(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: muerte (en Play)")]
        public static void Muerte()
        {
            if (EnPlay()) Pantallas.Muerte(137, 9, () => Debug.Log("[Pantallas] E en la muerte"));
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: victoria (en Play)")]
        public static void Victoria()
        {
            if (EnPlay()) Pantallas.Victoria();
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: créditos (en Play)")]
        public static void Creditos()
        {
            if (EnPlay()) Pantallas.Creditos(() => Debug.Log("[Pantallas] créditos cerrados"));
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: abandonar la run (en Play)")]
        public static void Confirmar()
        {
            if (EnPlay())
                Pantallas.Confirmar("¿ABANDONAR LA RUN?", Game.UI.PauseMenu.TextoAbandonar,
                    () => Debug.Log("[Pantallas] Sí"), () => Debug.Log("[Pantallas] No"));
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: guía de esta escena (en Play)")]
        public static void ProbarGuia()
        {
            if (!EnPlay()) return;
            string escena = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (escena != "Hub" && escena != "Zona 1" && escena != "Zona 2")
            {
                Debug.Log("[Guía] Cargando el Hub: vuelve a usar este menú cuando esté cargado.");
                UnityEngine.SceneManagement.SceneManager.LoadScene("Hub");
                return;
            }
            Game.UI.GuiaPrimeraVez.MostrarOtraVez();
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: altares en la Armería con el arco (en Play)")]
        public static void ProbarAltaresArco()
        {
            if (!EnPlay()) return;
            var menu = Object.FindAnyObjectByType<ShopMenu>(FindObjectsInactive.Include);
            if (menu == null)
            {
                Debug.Log("[Altares] Cargando el Hub: vuelve a usar este menú cuando esté cargado.");
                UnityEngine.SceneManagement.SceneManager.LoadScene("Hub");
                return;
            }
            menu.Open();
            menu.ShowTab(2);
            foreach (ShopRow r in menu.GetComponentsInChildren<ShopRow>())
                if (r.name.Contains("arco")) UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(r.gameObject);
            Debug.Log("[Altares] Armería abierta con el arco.");
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: abrir Opciones (en Play)")]
        public static void ProbarOpciones()
        {
            if (!EnPlay()) return;
            var o = Object.FindAnyObjectByType<OptionsMenu>(FindObjectsInactive.Include);
            if (o == null) { Debug.LogWarning("[Controles] No hay menú de opciones en esta escena."); return; }
            o.Open();
            Debug.Log("[Controles] Opciones abiertas.");
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: cambiar teclado o mando (en Play)")]
        private static void CambiarMando()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Pantallas] Dale a Play primero."); return; }
            Controles.ForzarMando(!Controles.UsandoMando);
            Debug.Log("[Pantallas] La UI enseña " + (Controles.UsandoMando ? "el mando." : "el teclado."));
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: pantalla de controles (en Play)")]
        public static void ProbarControles()
        {
            if (!EnPlay()) return;
            Pantallas.PantallaControles(() => Debug.Log("[Controles] Cerrada."));
            Debug.Log("[Controles] " + string.Join(", ", System.Array.ConvertAll(Controles.Todas,
                a => $"{Controles.Nombre(a)}={Controles.TextoTecla(Controles.Tecla(a))}/{Controles.TextoBoton(Controles.Boton(a))}")));
        }

        [MenuItem("Blood and Essence/Pantallas/Diagnóstico del HUD (en Play)")]
        public static void DiagnosticoHud()
        {
            if (!EnPlay()) return;
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (var ph in Object.FindObjectsByType<_Scripts.Player.PlayerHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Debug.Log($"[HUD] PlayerHealth en {ph.gameObject.scene.name}/{ph.name} activo={ph.gameObject.activeInHierarchy} enabled={ph.enabled}");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                Debug.Log("[HUD] escena cargada: " + UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name);
            foreach (PlayerHud h in Object.FindObjectsByType<PlayerHud>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var t = typeof(PlayerHud);
                var sb = new System.Text.StringBuilder($"[HUD] {h.name} activo={h.isActiveAndEnabled} ");
                sb.Append($"player={(t.GetField("_player", F).GetValue(h) != null)} ");
                sb.Append($"merchantCat={(t.GetField("_merchantCatalog", F).GetValue(h) != null)} shopCat={(t.GetField("_shopCatalog", F).GetValue(h) != null)} ");
                sb.Append($"arma0={Game.Progress.RunState.WeaponIdAt(0)} armadura={Game.Progress.RunState.ArmorId} timeScale={Time.timeScale}");
                foreach (Image img in h.GetComponentsInChildren<Image>(true))
                    if (img.name == "Icono") sb.Append($"\n   {img.transform.parent.name}/Icono enabled={img.enabled} activo={img.gameObject.activeInHierarchy} sprite={(img.sprite != null ? img.sprite.name : "-")}");
                Debug.Log(sb.ToString());
            }
        }

        [MenuItem("Blood and Essence/Pantallas/Foto de la pantalla (en Play)")]
        public static void FotoPantalla()
        {
            if (!EnPlay()) return;
            Camera cam = Camera.main;
            const int W = 480, H = 270;
            var rt = new RenderTexture(W, H, 24);
            var canvases = new List<(Canvas c, RenderMode m, Camera cam, float d)>();
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvases.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = cam.nearClipPlane + 0.1f + 0.01f * (100 - Mathf.Clamp(c.sortingOrder, 0, 99));
                }
            RenderTexture antes = cam.targetTexture;
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = antes;
            foreach (var x in canvases) { x.c.renderMode = x.m; x.c.worldCamera = x.cam; x.c.planeDistance = x.d; }
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath, "../Logs/pantalla.png"), tex.EncodeToPNG());
            Object.Destroy(tex); Object.Destroy(rt);
            Debug.Log("[Pantallas] Foto en Logs/pantalla.png");
        }

        [MenuItem("Blood and Essence/Pantallas/Probar: partidas (en Play)")]
        public static void ProbarPartidas()
        {
            if (!EnPlay()) return;
            Pantallas.Partidas((r, nueva) => Debug.Log($"[Partidas] Jugar partida {r + 1} ({(nueva ? "nueva" : "continuar")})"),
                () => Debug.Log("[Partidas] Volver"));
        }

        [MenuItem("Blood and Essence/Pantallas/Pulsar E en la pantalla (en Play)")]
        public static void PulsarE()
        {
            if (!EnPlay()) return;
            var p = Object.FindAnyObjectByType<Pantallas>();
            var f = typeof(Pantallas).GetField("_alPulsar", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var a = p != null ? f.GetValue(p) as System.Action : null;
            if (a == null) { Debug.LogWarning("[Pantallas] Nada que pulsar."); return; }
            f.SetValue(p, null);
            a();
        }
    }
}
