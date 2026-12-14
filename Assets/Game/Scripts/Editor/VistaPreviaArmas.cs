using System.IO;
using _Scripts.Player;
using _Scripts.Player.Attack;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Hoja PNG en Logs/armas_jugador.png: una fila por arma (espada, hacha, lanza, guadaña, dagas) con fases de
    /// su ataque ligero 1, 2, 3 y pesado, con el arma que toca encendida en la mano (como hace PlayerAttack).
    /// </summary>
    public static class VistaPreviaArmas
    {
        private const string Jugador = "Assets/Game/Prefabs/Player/Main_Character.prefab";
        private const string Overrides = "Assets/Game/Animations/Player/Overrides/Main_Character_";

        [MenuItem("Blood and Essence/Jugador/Vista previa de las armas (Logs)")]
        public static void Generar()
        {
            var armas = new (WeaponType tipo, string over)[]
            {
                (WeaponType.Sword, null), (WeaponType.Axe, "Axe"), (WeaponType.Spear, "Spear"),
                (WeaponType.Scythe, "Scythe"), (WeaponType.TwinDaggers, "TwinDaggers"),
            };
            string[] estados = { "AttackLight", "AttackLight2", "AttackLight3", "AttackHeavy" };
            const int T = 160, F = 3;
            var hoja = new Texture2D(T * estados.Length * F, T * armas.Length, TextureFormat.RGB24, false);

            var escena = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Jugador), escena);
            go.transform.position = Vector3.zero;
            var anim = go.GetComponentInChildren<Animator>(true);
            var camGo = new GameObject("Cam");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, escena);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = escena;
            cam.orthographic = true; cam.orthographicSize = 1.6f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.19f, 0.07f, 0.1f);
            var rt = new RenderTexture(T, T, 24); cam.targetTexture = rt;
            Bounds caja = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<SpriteRenderer>()) caja.Encapsulate(r.bounds);
            cam.transform.position = new Vector3(caja.center.x + 0.4f, caja.center.y, -10f);

            var hits = go.GetComponentsInChildren<SwordHitbox>(true);
            for (int a = 0; a < armas.Length; a++)
            {
                string[] mano = PlayerAttack.ObjetosEnMano(armas[a].tipo);
                foreach (var h in hits) h.gameObject.SetActive(System.Array.IndexOf(mano, h.gameObject.name) >= 0);
                RuntimeAnimatorController ctrl = armas[a].over == null ? anim.runtimeAnimatorController
                    : AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(Overrides + armas[a].over + ".overrideController");
                for (int e = 0; e < estados.Length; e++)
                {
                    AnimationClip clip = Clip(ctrl, estados[e]);
                    for (int f = 0; f < F; f++)
                    {
                        if (clip != null) clip.SampleAnimation(anim.gameObject, clip.length * (f + 1) / (F + 1f));
                        cam.Render();
                        RenderTexture.active = rt;
                        hoja.ReadPixels(new Rect(0, 0, T, T), T * (e * F + f), T * (armas.Length - 1 - a));
                    }
                }
            }
            hoja.Apply();
            File.WriteAllBytes("Logs/armas_jugador.png", hoja.EncodeToPNG());
            RenderTexture.active = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(camGo);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(escena);
            Debug.Log("[Armas] vista previa en Logs/armas_jugador.png (filas: espada, hacha, lanza, guadaña, dagas)");
        }

        // Clip del estado (por nombre de estado del controlador base) con el override aplicado.
        private static AnimationClip Clip(RuntimeAnimatorController ctrl, string estado)
        {
            var baseCtrl = ctrl is AnimatorOverrideController o ? (UnityEditor.Animations.AnimatorController)o.runtimeAnimatorController
                : (UnityEditor.Animations.AnimatorController)ctrl;
            foreach (var capa in baseCtrl.layers)
            foreach (var s in capa.stateMachine.states)
                if ((s.state.name.EndsWith(estado) || s.state.name.EndsWith(estado + "R")) && s.state.motion is AnimationClip c)
                    return ctrl is AnimatorOverrideController ov ? (ov[c] ?? c) : c;
            return null;
        }
    }
}
