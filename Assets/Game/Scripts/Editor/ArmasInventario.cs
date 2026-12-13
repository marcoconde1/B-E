using System.Collections.Generic;
using System.Linq;
using _Scripts.Player;
using _Scripts.Player.Attack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Inventario de armas del jugador (PlayerAttack + WeaponPickup + WeaponInventoryHUD):
    /// crea un AnimatorOverrideController por arma con sus animaciones de ataque (carpetas Axe, Scythe, Spear,
    /// Twin Daggers; la espada usa el Animator base) y rellena el catálogo de armas del PlayerAttack
    /// de la Zona 1 y la DemoScene (id, nombre, icono, sprite en la mano y animaciones).
    /// </summary>
    public static class ArmasInventario
    {
        private const string Anims = "Assets/Game/Animations/Player/";
        private const string Overrides = Anims + "Overrides/";
        private const string Controller = Anims + "Main_Character.controller";
        private static readonly string[] Escenas = { "Assets/Game/Scenes/Zona 1.unity", "Assets/Game/Scenes/DemoScene.unity" };

        // tipo, id (EquipmentStats), nombre, archivo de sprite, carpeta y sufijo de las animaciones
        private static readonly (WeaponType tipo, string id, string nombre, string sprite, string carpeta, string sufijo)[] Armas =
        {
            (WeaponType.Sword, "espada_sangre", "Espada de Sangre", "espada_de_sangre", "Sword", "R"),
            (WeaponType.TwinDaggers, "dagas_gemelas", "Dagas Gemelas", "dagas_gemelas", "Twin Daggers", "TD"),
            (WeaponType.Axe, "hacha_verdugo", "Hacha del Verdugo", "hacha_del_verdugo", "Axe", "A"),
            (WeaponType.Spear, "lanza_hueso", "Lanza de Hueso", "lanza_de_hueso", "Spear", "L"),
            (WeaponType.Scythe, "guadana_maldita", "Guadaña Maldita", "guadana_maldita", "Scythe", "G"),
        };

        // Clips de ataque del Animator base (espada) → nombre del clip de cada arma.
        private static readonly string[] ClipsAtaque = { "AttackLight", "AttackHeavy", "ChargeAttack" };

        /// <summary>Solo rehace los override controllers de cada arma (no toca escenas: se puede usar en Play).</summary>
        [MenuItem("Blood and Essence/Armas/Actualizar animaciones de las armas")]
        public static void ActualizarOverrides()
        {
            CrearCatalogo();
            AssetDatabase.SaveAssets();
            Debug.Log("[Armas] override controllers actualizados (incluye el tercer golpe del combo).");
        }

        [MenuItem("Blood and Essence/Armas/Configurar inventario de armas")]
        public static void Configurar()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Sal de Play Mode antes de configurar las armas."); return; }
            AsegurarCombo();
            WeaponConfig[] catalogo = CrearCatalogo();
            foreach (string path in Escenas) RellenarEscena(path, catalogo);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Armas] catálogo de {catalogo.Length} armas en la Zona 1 y la DemoScene. Cambiar de arma: F; recoger: E.");
        }

        /// <summary>
        /// Segundo golpe del combo ligero en el Animator: estado Main_Character_AttackLight2 (clip AttackLightR2),
        /// desde cualquier estado con el trigger attackLight2 y vuelta a Idle al terminar, igual que el primer golpe.
        /// </summary>
        public static void AsegurarCombo()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (ctrl == null) return;
            if (!ctrl.parameters.Any(p => p.name == "attackLight2"))
                ctrl.AddParameter("attackLight2", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState Estado(string nombre) => sm.states.Select(s => s.state).FirstOrDefault(s => s.name == nombre);
            AnimatorState light = Estado("Main_Character_AttackLight");
            AnimatorState idle = Estado("Idle");
            if (light == null || idle == null) { Debug.LogError("[Armas] el Animator no tiene AttackLight o Idle."); return; }
            if (Estado("Main_Character_AttackLight2") != null) return;

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Anims + "Sword/Main_Character_AttackLightR2.anim");
            Vector3 pos = sm.states.First(s => s.state == light).position + new Vector3(0f, 60f, 0f);
            AnimatorState light2 = sm.AddState("Main_Character_AttackLight2", pos);
            light2.motion = clip;
            light2.speed = light.speed;
            light2.writeDefaultValues = light.writeDefaultValues;

            AnimatorStateTransition modelo = sm.anyStateTransitions.FirstOrDefault(t => t.destinationState == light);
            AnimatorStateTransition entrar = sm.AddAnyStateTransition(light2);
            entrar.AddCondition(AnimatorConditionMode.If, 0f, "attackLight2");
            entrar.hasExitTime = false;
            entrar.duration = 0f;
            entrar.canTransitionToSelf = modelo == null || modelo.canTransitionToSelf;

            AnimatorStateTransition volver = light2.AddTransition(idle);
            volver.hasExitTime = true;
            volver.exitTime = 1f;
            volver.duration = 0f;
            EditorUtility.SetDirty(ctrl);
            Debug.Log("[Armas] combo: estado Main_Character_AttackLight2 añadido al Animator.");
        }

        /// <summary>Catálogo con overrides creados/actualizados. Lo usa también la DemoScene al rehacerse.</summary>
        public static WeaponConfig[] CrearCatalogo()
        {
            var baseCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
            if (baseCtrl == null) { Debug.LogError($"[Armas] no encuentro {Controller}"); return new WeaponConfig[0]; }
            if (!AssetDatabase.IsValidFolder(Overrides.TrimEnd('/'))) AssetDatabase.CreateFolder(Anims.TrimEnd('/'), "Overrides");

            var lista = new List<WeaponConfig>();
            foreach (var a in Armas)
            {
                var config = new WeaponConfig
                {
                    weaponType = a.tipo,
                    weaponId = a.id,
                    weaponName = a.nombre,
                    weaponIcon = Sprite($"Assets/Game/Sprites/UI/Iconos/icono_arma_{a.sprite}.png"),
                    weaponSprite = Sprite($"Assets/Game/Sprites/Player/Weapons/arma_{a.sprite}.png"),
                    animatorOverride = a.tipo == WeaponType.Sword ? null : Override(baseCtrl, a.carpeta, a.sufijo, a.tipo),
                };
                lista.Add(config);
            }
            return lista.ToArray();
        }

        private static AnimatorOverrideController Override(RuntimeAnimatorController baseCtrl, string carpeta, string sufijo, WeaponType tipo)
        {
            string path = $"{Overrides}Main_Character_{tipo}.overrideController";
            var ov = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (ov == null)
            {
                ov = new AnimatorOverrideController(baseCtrl) { name = $"Main_Character_{tipo}" };
                AssetDatabase.CreateAsset(ov, path);
            }
            ov.runtimeAnimatorController = baseCtrl;

            var pares = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            ov.GetOverrides(pares);
            for (int i = 0; i < pares.Count; i++)
            {
                AnimationClip original = pares[i].Key;
                // Main_Character_AttackLightR → AttackLight{sufijo}; Main_Character_AttackLightR2 → AttackLight{sufijo}2.
                string accion = ClipsAtaque.FirstOrDefault(c => original.name == $"Main_Character_{c}R");
                string extra = "";
                if (accion == null && original.name == "Main_Character_AttackLightR2") { accion = "AttackLight"; extra = "2"; }
                if (accion == null && original.name == "Main_Character_AttackLightR3") { accion = "AttackLight"; extra = "3"; }
                if (accion == null) continue;
                string clipPath = $"{Anims}{carpeta}/Main_Character_{accion}{sufijo}{extra}.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                // Tercer golpe: si el arma no tiene el suyo, remata con su golpe pesado.
                if (clip == null && extra == "3")
                    clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Anims}{carpeta}/Main_Character_AttackHeavy{sufijo}.anim");
                if (clip == null) { Debug.LogWarning($"[Armas] falta {clipPath}"); continue; }
                pares[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, clip);
            }
            ov.ApplyOverrides(pares);
            EditorUtility.SetDirty(ov);
            return ov;
        }

        private static Sprite Sprite(string path)
        {
            var s = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (s == null) Debug.LogWarning($"[Armas] falta el sprite {path}");
            return s;
        }

        private static void RellenarEscena(string path, WeaponConfig[] catalogo)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool estabaCerrada = !scene.isLoaded;
            if (estabaCerrada) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            int n = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var attack in root.GetComponentsInChildren<PlayerAttack>(true))
                {
                    AsignarCatalogo(attack, catalogo);
                    n++;
                }
            if (n == 0) Debug.LogWarning($"[Armas] {path}: no hay PlayerAttack.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (estabaCerrada) EditorSceneManager.CloseScene(scene, true);
        }

        public static void AsignarCatalogo(PlayerAttack attack, WeaponConfig[] catalogo)
        {
            var so = new SerializedObject(attack);
            SerializedProperty arr = so.FindProperty("weaponCatalog");
            arr.arraySize = catalogo.Length;
            for (int i = 0; i < catalogo.Length; i++)
            {
                SerializedProperty e = arr.GetArrayElementAtIndex(i);
                WeaponConfig c = catalogo[i];
                e.FindPropertyRelative("weaponType").enumValueIndex = (int)c.weaponType;
                e.FindPropertyRelative("weaponId").stringValue = c.weaponId;
                e.FindPropertyRelative("weaponName").stringValue = c.weaponName;
                e.FindPropertyRelative("weaponIcon").objectReferenceValue = c.weaponIcon;
                e.FindPropertyRelative("weaponSprite").objectReferenceValue = c.weaponSprite;
                e.FindPropertyRelative("animatorOverride").objectReferenceValue = c.animatorOverride;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
