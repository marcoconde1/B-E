using _Scripts.Player;
using Game.Progress;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Pruebas en Play de lo que se ve del equipo: armaduras, rotura, escudo y aceite de fuego.</summary>
    public static class PruebasEquipo
    {
        private const string Menu = "Blood and Essence/Jugador/Pruebas/Equipo/";

        private static PlayerHealth Jugador() => Object.FindAnyObjectByType<PlayerHealth>();

        [MenuItem(Menu + "Poción de escudo (en Play)")]
        public static void Escudo() { if (!EditorApplication.isPlaying) return; var j = Jugador(); if (j != null) j.GiveShield(); }

        [MenuItem(Menu + "Quitar el escudo con un golpe (en Play)")]
        public static void Golpe()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var j = Jugador();
            if (j != null) j.TakeDamage(1, (Vector2)j.transform.position + Vector2.right);
        }

        [MenuItem(Menu + "Aceite de fuego (en Play)")]
        public static void Fuego()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var tipo = typeof(Game.Combat.PlayerPotions);
            tipo.GetProperty("FireOilDuration").SetValue(null, 30f);
            tipo.GetProperty("FireOilTimeLeft").SetValue(null, 30f);
        }

        [MenuItem(Menu + "Armadura de sangre (en Play)")] public static void A1() { if (!EditorApplication.isPlaying) return; RunState.EquipArmor("armadura_sangre", 20); }
        [MenuItem(Menu + "Cota de hueso (en Play)")] public static void A2() { if (!EditorApplication.isPlaying) return; RunState.EquipArmor("cota_hueso", 20); }
        [MenuItem(Menu + "Manto del penitente (en Play)")] public static void A3() { if (!EditorApplication.isPlaying) return; RunState.EquipArmor("manto_penitente", 20); }
        [MenuItem(Menu + "Coraza del caído (en Play)")] public static void A4() { if (!EditorApplication.isPlaying) return; RunState.EquipArmor("coraza_caido", 20); }
        [MenuItem(Menu + "Vestidura corrupta (en Play)")] public static void A5() { if (!EditorApplication.isPlaying) return; RunState.EquipArmor("vestidura_corrupta", 20); }

        [MenuItem(Menu + "Romper la armadura (en Play)")]
        public static void Romper() { if (!EditorApplication.isPlaying) return; while (RunState.ArmorHits > 0) RunState.UseArmorHit(); }

        /// <summary>Pinta al jugador con cada armadura (y rota) en Logs/armaduras.png.</summary>
        [MenuItem(Menu + "Foto de las armaduras (en Play)")]
        public static void Foto()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var j = Jugador();
            if (j == null) return;
            var efectos = j.GetComponent<EfectosEquipo>();
            string antes = RunState.ArmorId; int hits = RunState.ArmorHits;
            string[] ids = { "armadura_sangre", "cota_hueso", "manto_penitente", "coraza_caido", "vestidura_corrupta" };
            var partes = new System.Collections.Generic.List<SpriteRenderer>();
            foreach (var sr in j.GetComponentsInChildren<SpriteRenderer>())
                if (sr.sprite != null && sr.sprite.texture.name.StartsWith("jugador_")) partes.Add(sr);
            Bounds b = partes[0].bounds; foreach (var sr in partes) b.Encapsulate(sr.bounds);
            b.Expand(0.3f);

            var camGo = new GameObject("FotoCam"); var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = b.extents.y; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x3a, 0x22, 0x2a, 0xff); cam.enabled = false;
            camGo.transform.position = new Vector3(b.center.x, b.center.y, -10f);
            int ph = Mathf.CeilToInt(b.size.y * PixelArt.PPU), pw = Mathf.CeilToInt(b.size.x * PixelArt.PPU);
            cam.aspect = (float)pw / ph;
            var rt = new RenderTexture(pw, ph, 24); cam.targetTexture = rt;
            var hoja = new Texture2D(pw * ids.Length, ph * 2, TextureFormat.RGB24, false);
            var colores = new System.Collections.Generic.Dictionary<SpriteRenderer, Color>();
            foreach (var sr in partes) { colores[sr] = sr.color; sr.color = Color.white; sr.enabled = true; }
            for (int i = 0; i < ids.Length; i++)
            for (int r = 0; r < 2; r++)
            {
                RunState.EquipArmor(ids[i], 20);
                if (r == 1) while (RunState.ArmorHits > 0) RunState.UseArmorHit();
                efectos.SendMessage("LateUpdate");
                cam.Render();
                RenderTexture.active = rt;
                hoja.ReadPixels(new Rect(0, 0, pw, ph), i * pw, (1 - r) * ph);
                RenderTexture.active = null;
            }
            hoja.Apply();
            System.IO.File.WriteAllBytes("Logs/armaduras.png", hoja.EncodeToPNG());
            foreach (var kv in colores) kv.Key.color = kv.Value;
            RunState.EquipArmor(antes, 20); while (RunState.ArmorHits > hits) RunState.UseArmorHit();
            Object.DestroyImmediate(camGo); rt.Release();
            Debug.Log("[Equipo] foto en Logs/armaduras.png (arriba sanas, abajo rotas)");
        }

        [MenuItem(Menu + "Reparar la armadura (en Play)")]
        public static void Reparar() { if (!EditorApplication.isPlaying) return; RunState.RepairArmor(); }
    }
}
