using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Crea las animaciones que le faltan al jugador (Main_Character) y las conecta al Animator:
    ///   - Salto (en el aire): Idle/Walk → Salto cuando isGrounded = false; vuelve a Idle al tocar suelo.
    ///   - Daño: trigger "hurt" desde cualquier estado (PlayerHealth al recibir un golpe).
    ///   - Muerte: bool "dead" desde cualquier estado (PlayerHealth al morir, antes de volver al Hub).
    /// Las poses se construyen sobre la pose de reposo del prefab (mismos huesos que Idle y Walk):
    /// cada clave es un giro en grados respecto al reposo. Volver a ejecutarlo rehace los clips.
    /// </summary>
    public static class AnimacionesJugador
    {
        private const string Prefab = "Assets/Game/Prefabs/Player/Main_Character.prefab";
        private const string Carpeta = "Assets/Game/Animations/Player";
        private const string Controller = Carpeta + "/Main_Character.controller";

        private static readonly string[] Huesos =
        {
            "body", "body/torso", "body/torso/head",
            "body/torso/Arm_L", "body/torso/Arm_L/anteArm_L", "body/torso/Arm_R", "body/torso/Arm_R/anteArm_R",
            "body/Muslo_L", "body/Muslo_L/Pierna_L", "body/Muslo_R", "body/Muslo_R/Pierna_R",
        };

        // Giros (grados, respecto al reposo) por clave. Personaje mirando a la derecha: + = antihorario.
        private static Dictionary<string, float> Salto => new Dictionary<string, float>
        {
            { "body/Muslo_R", 35f }, { "body/Muslo_R/Pierna_R", -55f },   // rodilla delantera recogida
            { "body/Muslo_L", -20f }, { "body/Muslo_L/Pierna_L", -25f },  // pierna trasera estirada atrás
            { "body/torso/Arm_L", 55f }, { "body/torso/Arm_L/anteArm_L", 20f },
            { "body/torso/Arm_R", -35f }, { "body/torso/Arm_R/anteArm_R", 25f },
            { "body/torso", -4f }, { "body/torso/head", 4f },
        };

        private static Dictionary<string, float> Dano => new Dictionary<string, float>
        {
            { "body/torso", 14f }, { "body/torso/head", 12f },
            { "body/torso/Arm_L", -35f }, { "body/torso/Arm_R", 40f },
            { "body/torso/Arm_R/anteArm_R", 30f }, { "body/torso/Arm_L/anteArm_L", 20f },
            { "body/Muslo_R", 15f }, { "body/Muslo_R/Pierna_R", -20f },
        };

        private static Dictionary<string, float> MuerteRodillas => new Dictionary<string, float>
        {
            { "body/Muslo_R", 70f }, { "body/Muslo_R/Pierna_R", -95f },
            { "body/Muslo_L", 60f }, { "body/Muslo_L/Pierna_L", -100f },
            { "body/torso", -18f }, { "body/torso/head", -20f },
            { "body/torso/Arm_L", -10f }, { "body/torso/Arm_R", -15f },
        };

        private static Dictionary<string, float> MuerteSuelo => new Dictionary<string, float>
        {
            { "body", 85f },
            { "body/Muslo_R", 40f }, { "body/Muslo_R/Pierna_R", -30f },
            { "body/Muslo_L", 25f }, { "body/Muslo_L/Pierna_L", -20f },
            { "body/torso", 0f }, { "body/torso/head", -10f },
            { "body/torso/Arm_L", 60f }, { "body/torso/Arm_R", 30f },
        };

        // Agachado (modo silencioso): rodillas dobladas, torso adelantado y la espada baja.
        private static Dictionary<string, float> Agachado => new Dictionary<string, float>
        {
            { "body/Muslo_R", 60f }, { "body/Muslo_R/Pierna_R", -100f },
            { "body/Muslo_L", 50f }, { "body/Muslo_L/Pierna_L", -95f },
            { "body/torso", -12f }, { "body/torso/head", 10f },
            { "body/torso/Arm_R", -15f }, { "body/torso/Arm_R/anteArm_R", 25f },
            { "body/torso/Arm_L", 10f },
        };

        // Pasos agachado: las piernas se alternan un poco.
        private static Dictionary<string, float> AgachadoPasoA => Con(Agachado,
            ("body/Muslo_R", 70f), ("body/Muslo_R/Pierna_R", -105f), ("body/Muslo_L", 40f), ("body/Muslo_L/Pierna_L", -85f));
        private static Dictionary<string, float> AgachadoPasoB => Con(Agachado,
            ("body/Muslo_R", 48f), ("body/Muslo_R/Pierna_R", -88f), ("body/Muslo_L", 62f), ("body/Muslo_L/Pierna_L", -105f));

        // Lanzar habilidad: se inclina hacia delante y extiende la mano libre (Arm_L) con la espada atrás.
        private static Dictionary<string, float> Lanzar => new Dictionary<string, float>
        {
            { "body/torso", -8f }, { "body/torso/head", 6f },
            { "body/torso/Arm_L", 80f }, { "body/torso/Arm_L/anteArm_L", 15f },
            { "body/torso/Arm_R", -30f }, { "body/torso/Arm_R/anteArm_R", 20f },
            { "body/Muslo_R", 20f }, { "body/Muslo_R/Pierna_R", -20f },
            { "body/Muslo_L", -15f }, { "body/Muslo_L/Pierna_L", -5f },
        };

        // Antes de lanzar: recoge la mano hacia el pecho.
        private static Dictionary<string, float> Cargar => new Dictionary<string, float>
        {
            { "body/torso", 6f }, { "body/torso/head", -2f },
            { "body/torso/Arm_L", 20f }, { "body/torso/Arm_L/anteArm_L", 70f },
            { "body/torso/Arm_R", -15f },
            { "body/Muslo_R", 8f }, { "body/Muslo_L", -6f },
        };

        // Embestida: cuerpo bajo y lanzado hacia delante, espada por delante.
        private static Dictionary<string, float> Embestir => new Dictionary<string, float>
        {
            { "body/torso", -22f }, { "body/torso/head", 14f },
            { "body/torso/Arm_R", 55f }, { "body/torso/Arm_R/anteArm_R", -35f },
            { "body/torso/Arm_L", -45f }, { "body/torso/Arm_L/anteArm_L", 25f },
            { "body/Muslo_R", 40f }, { "body/Muslo_R/Pierna_R", -35f },
            { "body/Muslo_L", -35f }, { "body/Muslo_L/Pierna_L", -10f },
        };

        // Tercer golpe del combo (remate): alza la espada por encima de la cabeza y la baja de un tajo con paso al frente.
        private static Dictionary<string, float> Alzar => new Dictionary<string, float>
        {
            { "body/torso", 10f }, { "body/torso/head", -4f },
            { "body/torso/Arm_R", 150f }, { "body/torso/Arm_R/anteArm_R", -45f },
            { "body/torso/Arm_L", -30f }, { "body/torso/Arm_L/anteArm_L", 20f },
            { "body/Muslo_R", 15f }, { "body/Muslo_R/Pierna_R", -10f },
            { "body/Muslo_L", -10f },
        };

        private static Dictionary<string, float> Tajo => new Dictionary<string, float>
        {
            { "body/torso", -15f }, { "body/torso/head", 8f },
            { "body/torso/Arm_R", 35f }, { "body/torso/Arm_R/anteArm_R", -70f },
            { "body/torso/Arm_L", -40f }, { "body/torso/Arm_L/anteArm_L", 30f },
            { "body/Muslo_R", 45f }, { "body/Muslo_R/Pierna_R", -40f },
            { "body/Muslo_L", -35f }, { "body/Muslo_L/Pierna_L", -5f },
        };

        private static Dictionary<string, float> TajoFin => Con(Tajo,
            ("body/torso", -20f), ("body/torso/Arm_R", 10f), ("body/torso/Arm_R/anteArm_R", -65f));

        // A mitad del tajo: el brazo baja por delante con la espada aún hacia arriba (se lee el arco).
        private static Dictionary<string, float> TajoMitad => Con(Tajo,
            ("body/torso", -5f), ("body/torso/Arm_R", 95f), ("body/torso/Arm_R/anteArm_R", -35f));

        public const string ClipTercerGolpe = "Sword/Main_Character_AttackLightR3";
        public const float DuracionTercerGolpe = 0.4f;

        /// <summary>
        /// Tercer golpe del combo ligero de la espada: clip Sword/Main_Character_AttackLightR3, estado
        /// Main_Character_AttackLight3 con el trigger attackLight3 (desde cualquier estado) y vuelta a Idle.
        /// Las demás armas lo cambian en su override (ArmasInventario).
        /// </summary>
        [MenuItem("Blood and Essence/Jugador/Crear tercer golpe del combo de espada")]
        public static void CrearTercerGolpe()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            var reposo = new Dictionary<string, (Vector3 pos, Vector3 rot)>();
            try
            {
                foreach (string h in Huesos)
                {
                    Transform t = root.transform.Find(h);
                    if (t == null) { Debug.LogError($"Main_Character: falta el hueso {h}."); return; }
                    reposo[h] = (t.localPosition, t.localEulerAngles);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            float bajo = -PixelArt.Px(3f);
            var clip = Clip(ClipTercerGolpe, false, reposo, (0f, null, 0f), (0.07f, Alzar, 0f), (0.14f, Alzar, 0f),
                (0.17f, TajoMitad, bajo * 0.5f), (0.2f, Tajo, bajo), (0.3f, TajoFin, bajo), (DuracionTercerGolpe, null, 0f));

            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (ac.parameters.All(p => p.name != "attackLight3")) ac.AddParameter("attackLight3", AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState idle = sm.states.First(x => x.state.name == "Idle").state;
            AnimatorState light = sm.states.First(x => x.state.name == "Main_Character_AttackLight").state;
            var child = sm.states.FirstOrDefault(x => x.state.name == "Main_Character_AttackLight3");
            AnimatorState st = child.state ?? sm.AddState("Main_Character_AttackLight3",
                sm.states.First(x => x.state == light).position + new Vector3(0f, 120f, 0f));
            st.motion = clip;
            st.writeDefaultValues = light.writeDefaultValues;
            st.speedParameterActive = true;
            st.speedParameter = "attackSpeed";
            foreach (var tr in st.transitions.ToArray()) st.RemoveTransition(tr);
            foreach (var tr in sm.anyStateTransitions.Where(t => t.destinationState == st).ToArray()) sm.RemoveAnyStateTransition(tr);
            var entrar = sm.AddAnyStateTransition(st);
            entrar.hasExitTime = false; entrar.duration = 0f; entrar.canTransitionToSelf = false;
            entrar.AddCondition(AnimatorConditionMode.If, 0f, "attackLight3");
            entrar.AddCondition(AnimatorConditionMode.IfNot, 0f, "dead");
            var salir = st.AddTransition(idle);
            salir.hasExitTime = true; salir.exitTime = 1f; salir.duration = 0f;
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            Debug.Log("[Jugador] tercer golpe del combo creado (AttackLightR3, trigger attackLight3).");
        }

        private static Dictionary<string, float> Con(Dictionary<string, float> d, params (string h, float g)[] cambios)
        {
            foreach (var (h, g) in cambios) d[h] = g;
            return d;
        }

        [MenuItem("Blood and Essence/Jugador/Crear animaciones de salto, daño y muerte")]
        public static void Crear()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            var reposo = new Dictionary<string, (Vector3 pos, Vector3 rot)>();
            try
            {
                foreach (string h in Huesos)
                {
                    Transform t = root.transform.Find(h);
                    if (t == null) { Debug.LogError($"Main_Character: falta el hueso {h}."); return; }
                    reposo[h] = (t.localPosition, t.localEulerAngles);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            // Altura del cuerpo de rodillas / tumbado (el giro es sobre la cadera: tumbado hay que subirlo para no hundirse).
            float rodillas = -PixelArt.Px(6f);
            float suelo = PixelArt.Px(2f);

            var salto = Clip("Main_Character_Jump", true, reposo, (0f, Salto, 0f), (0.5f, Salto, 0f));
            var dano = Clip("Main_Character_Hurt", false, reposo, (0f, null, 0f), (0.08f, Dano, 0f), (0.3f, null, 0f));
            var muerte = Clip("Main_Character_Death", false, reposo, (0f, null, 0f), (0.18f, Dano, 0f),
                (0.45f, MuerteRodillas, rodillas), (0.8f, MuerteSuelo, suelo), (1.2f, MuerteSuelo, suelo));

            float agachar = -PixelArt.Px(5.5f);
            var agachado = Clip("Main_Character_Crouch", true, reposo, (0f, Agachado, agachar), (0.5f, Agachado, agachar));
            var agachadoAndar = Clip("Main_Character_CrouchWalk", true, reposo, (0f, AgachadoPasoA, agachar),
                (0.3f, AgachadoPasoB, agachar), (0.6f, AgachadoPasoA, agachar));

            Conectar(salto, dano, muerte);
            ConectarAgachado(agachado, agachadoAndar);
            AssetDatabase.SaveAssets();
            Debug.Log("[Jugador] animaciones de salto, daño, muerte y agachado creadas y conectadas al Animator.");
        }

        /// <summary>
        /// Habilidades y armas:
        ///   - Cast (trigger "cast"): pose de lanzar (Disparo, Estallido, Drenar, Lluvia).
        ///   - Lunge (trigger "lunge"): pose de la Embestida sangrienta.
        ///   - attackSpeed (float): velocidad de los ataques; la pone PlayerAttack según el arma.
        /// </summary>
        [MenuItem("Blood and Essence/Jugador/Crear animaciones de habilidades y ritmo de armas")]
        public static void CrearHabilidades()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            var reposo = new Dictionary<string, (Vector3 pos, Vector3 rot)>();
            try
            {
                foreach (string h in Huesos)
                {
                    Transform t = root.transform.Find(h);
                    if (t == null) { Debug.LogError($"Main_Character: falta el hueso {h}."); return; }
                    reposo[h] = (t.localPosition, t.localEulerAngles);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            float bajo = -PixelArt.Px(2f);
            var lanzar = Clip("Main_Character_Cast", false, reposo, (0f, null, 0f), (0.07f, Cargar, 0f),
                (0.14f, Lanzar, bajo), (0.32f, Lanzar, bajo), (0.42f, null, 0f));
            var embestir = Clip("Main_Character_Lunge", false, reposo, (0f, null, 0f), (0.04f, Embestir, bajo * 2f),
                (0.22f, Embestir, bajo * 2f), (0.3f, null, 0f));

            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            foreach (string trig in new[] { "cast", "lunge" })
                if (ac.parameters.All(p => p.name != trig)) ac.AddParameter(trig, AnimatorControllerParameterType.Trigger);
            if (ac.parameters.All(p => p.name != "attackSpeed"))
                ac.AddParameter(new AnimatorControllerParameter { name = "attackSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState idle = sm.states.First(s => s.state.name == "Idle").state;
            AnimatorState Estado(string n, AnimationClip c, Vector3 pos, string trigger)
            {
                var child = sm.states.FirstOrDefault(s => s.state.name == n);
                AnimatorState st = child.state ?? sm.AddState(n, pos);
                st.motion = c;
                foreach (var tr in st.transitions.ToArray()) st.RemoveTransition(tr);
                foreach (var tr in sm.anyStateTransitions.Where(t => t.destinationState == st).ToArray()) sm.RemoveAnyStateTransition(tr);
                var entrar = sm.AddAnyStateTransition(st);
                entrar.hasExitTime = false; entrar.duration = 0.03f; entrar.canTransitionToSelf = false;
                entrar.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                entrar.AddCondition(AnimatorConditionMode.IfNot, 0f, "dead");
                var salir = st.AddTransition(idle);
                salir.hasExitTime = true; salir.exitTime = 1f; salir.duration = 0.06f;
                return st;
            }
            Estado("Cast", lanzar, new Vector3(250, 540), "cast");
            Estado("Lunge", embestir, new Vector3(500, 540), "lunge");

            // Velocidad de los ataques según el arma (dagas rápidas, hacha lenta).
            foreach (var child in sm.states)
            {
                string n = child.state.name;
                if (n == "Main_Character_AttackLight" || n == "Main_Character_AttackLight2" || n == "Main_Character_AttackHeavyR")
                {
                    child.state.speedParameterActive = true;
                    child.state.speedParameter = "attackSpeed";
                }
            }
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            Debug.Log("[Jugador] animaciones Cast y Lunge creadas; ataques con velocidad attackSpeed.");
        }

        private static AnimationClip Clip(string nombre, bool loop, Dictionary<string, (Vector3 pos, Vector3 rot)> reposo,
            params (float t, Dictionary<string, float> giros, float bajarCuerpo)[] claves)
        {
            string path = $"{Carpeta}/{nombre}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { frameRate = 60f };
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();

            foreach (string h in Huesos)
            {
                var (pos, rot) = reposo[h];
                var rz = new AnimationCurve();
                var py = new AnimationCurve();
                foreach (var (t, giros, bajar) in claves)
                {
                    float giro = giros != null && giros.TryGetValue(h, out float g) ? g : 0f;
                    rz.AddKey(new Keyframe(t, Normalizar(rot.z) + giro));
                    py.AddKey(new Keyframe(t, pos.y + (h == "body" ? bajar : 0f)));
                }
                for (int i = 0; i < rz.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(rz, i, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(rz, i, AnimationUtility.TangentMode.ClampedAuto);
                }
                Set(clip, h, "localEulerAnglesRaw.x", Constante(claves, rot.x));
                Set(clip, h, "localEulerAnglesRaw.y", Constante(claves, rot.y));
                Set(clip, h, "localEulerAnglesRaw.z", rz);
                Set(clip, h, "m_LocalPosition.x", Constante(claves, pos.x));
                Set(clip, h, "m_LocalPosition.y", py);
                Set(clip, h, "m_LocalPosition.z", Constante(claves, pos.z));
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static float Normalizar(float a) => a > 180f ? a - 360f : a;

        private static AnimationCurve Constante((float t, Dictionary<string, float>, float)[] claves, float v) =>
            AnimationCurve.Constant(0f, claves[claves.Length - 1].t, v);

        private static void Set(AnimationClip clip, string path, string prop, AnimationCurve curve) =>
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop), curve);

        private static void Conectar(AnimationClip salto, AnimationClip dano, AnimationClip muerte)
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (ac.parameters.All(p => p.name != "hurt")) ac.AddParameter("hurt", AnimatorControllerParameterType.Trigger);
            if (ac.parameters.All(p => p.name != "dead")) ac.AddParameter("dead", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState Estado(string n, AnimationClip c, Vector3 pos)
            {
                var child = sm.states.FirstOrDefault(s => s.state.name == n);
                AnimatorState st = child.state ?? sm.AddState(n, pos);
                st.motion = c;
                foreach (var tr in st.transitions.ToArray()) st.RemoveTransition(tr);
                return st;
            }

            AnimatorState idle = sm.states.First(s => s.state.name == "Idle").state;
            AnimatorState walk = sm.states.First(s => s.state.name == "Walk").state;
            AnimatorState sJump = Estado("Jump", salto, new Vector3(250, 300));
            AnimatorState sHurt = Estado("Hurt", dano, new Vector3(500, 300));
            AnimatorState sDead = Estado("Death", muerte, new Vector3(750, 300));

            foreach (var tr in sm.anyStateTransitions.Where(t => t.destinationState == sHurt || t.destinationState == sDead).ToArray())
                sm.RemoveAnyStateTransition(tr);
            foreach (var st in new[] { idle, walk })
                foreach (var tr in st.transitions.Where(t => t.destinationState == sJump).ToArray())
                    st.RemoveTransition(tr);

            // Idle / Walk → Salto en el aire.
            foreach (var st in new[] { idle, walk })
            {
                var t = st.AddTransition(sJump);
                t.hasExitTime = false; t.duration = 0.05f;
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, "isGrounded");
            }
            var aterrizar = sJump.AddTransition(idle);
            aterrizar.hasExitTime = false; aterrizar.duration = 0.05f;
            aterrizar.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

            // Cualquier estado → Daño (trigger) → Idle al terminar.
            var aDano = sm.AddAnyStateTransition(sHurt);
            aDano.hasExitTime = false; aDano.duration = 0.02f; aDano.canTransitionToSelf = false;
            aDano.AddCondition(AnimatorConditionMode.If, 0f, "hurt");
            aDano.AddCondition(AnimatorConditionMode.IfNot, 0f, "dead");
            var finDano = sHurt.AddTransition(idle);
            finDano.hasExitTime = true; finDano.exitTime = 1f; finDano.duration = 0.05f;

            // Cualquier estado → Muerte (se queda ahí).
            var aMuerte = sm.AddAnyStateTransition(sDead);
            aMuerte.hasExitTime = false; aMuerte.duration = 0.02f; aMuerte.canTransitionToSelf = false;
            aMuerte.AddCondition(AnimatorConditionMode.If, 0f, "dead");

            EditorUtility.SetDirty(ac);
        }

        /// <summary>
        /// Agachado (isCrouching, lo pone PlayerMovement en modo silencioso):
        /// Idle ↔ Crouch y Walk ↔ CrouchWalk; Crouch ↔ CrouchWalk según "walking".
        /// </summary>
        private static void ConectarAgachado(AnimationClip agachado, AnimationClip agachadoAndar)
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (ac.parameters.All(p => p.name != "isCrouching")) ac.AddParameter("isCrouching", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = ac.layers[0].stateMachine;

            AnimatorState Estado(string n, AnimationClip c, Vector3 pos)
            {
                var child = sm.states.FirstOrDefault(s => s.state.name == n);
                AnimatorState st = child.state ?? sm.AddState(n, pos);
                st.motion = c;
                foreach (var tr in st.transitions.ToArray()) st.RemoveTransition(tr);
                return st;
            }

            AnimatorState idle = sm.states.First(s => s.state.name == "Idle").state;
            AnimatorState walk = sm.states.First(s => s.state.name == "Walk").state;
            AnimatorState crouch = Estado("Crouch", agachado, new Vector3(250, 420));
            AnimatorState crouchWalk = Estado("CrouchWalk", agachadoAndar, new Vector3(500, 420));
            foreach (var st in new[] { idle, walk })
                foreach (var tr in st.transitions.Where(t => t.destinationState == crouch || t.destinationState == crouchWalk).ToArray())
                    st.RemoveTransition(tr);

            void T(AnimatorState de, AnimatorState a, params (AnimatorConditionMode m, string p)[] cond)
            {
                var t = de.AddTransition(a);
                t.hasExitTime = false;
                t.duration = 0.06f;
                foreach (var (m, p) in cond) t.AddCondition(m, 0f, p);
            }

            var si = AnimatorConditionMode.If;
            var no = AnimatorConditionMode.IfNot;
            T(idle, crouch, (si, "isCrouching"));
            T(walk, crouchWalk, (si, "isCrouching"));
            T(crouch, crouchWalk, (si, "walking"));
            T(crouchWalk, crouch, (no, "walking"));
            T(crouch, idle, (no, "isCrouching"));
            T(crouchWalk, walk, (no, "isCrouching"));
            EditorUtility.SetDirty(ac);
        }

        /// <summary>Vista previa: dibuja cada clip en varias fases sobre el prefab (para revisar las poses).</summary>
        [MenuItem("Blood and Essence/Jugador/Vista previa de animaciones (Logs)")]
        public static void VistaPrevia() => VistaPrevia(null, "jugador_animaciones.png");

        [MenuItem("Blood and Essence/Jugador/Vista previa del combo de espada (Logs)")]
        public static void VistaPreviaCombo() => VistaPrevia(new[]
        {
            "Sword/Main_Character_AttackLightR", "Sword/Main_Character_AttackLightR2", "Sword/Main_Character_AttackLightR3",
        }, "jugador_combo.png");

        private static void VistaPrevia(string[] clipsFijos, string archivo)
        {
            string dir = System.Environment.GetEnvironmentVariable("CAPTURA_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Logs";
            Directory.CreateDirectory(dir);
            // Escena de vista previa: no toca la escena abierta.
            var escena = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), escena);
            var sword = go.transform.Find("body/torso/Arm_R/anteArm_R/Sword");
            if (sword != null) sword.gameObject.SetActive(true);
            go.transform.position = Vector3.zero;
            var camGo = new GameObject("Cam");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, escena);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = escena;
            cam.orthographic = true; cam.orthographicSize = 1.3f; cam.transform.position = new Vector3(0, 0.9f, -10);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.19f, 0.07f, 0.1f);
            var rt = new RenderTexture(160, 160, 24); cam.targetTexture = rt;
            string lista = System.Environment.GetEnvironmentVariable("CAPTURA_CLIPS");
            string[] clips = clipsFijos != null ? clipsFijos : string.IsNullOrEmpty(lista)
                ? new[] { "Idle", "Walk", "Jump", "Hurt", "Death", "Crouch", "CrouchWalk", "Cast", "Lunge" }
                : lista.Split(',');
            float[] fases = { 0f, 0.2f, 0.35f, 0.5f, 0.75f, 1f };
            var hoja = new Texture2D(160 * fases.Length, 160 * clips.Length, TextureFormat.RGB24, false);
            for (int pasada = 0; pasada < 2; pasada++)
                for (int c = 0; c < clips.Length; c++)
                {
                    // "Cast" → Main_Character_Cast.anim; "Axe/Main_Character_AttackLightA" → esa ruta.
                    string ruta = clips[c].Contains("/") ? $"{Carpeta}/{clips[c]}.anim" : $"{Carpeta}/Main_Character_{clips[c]}.anim";
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ruta);
                    if (clip == null) { Debug.LogWarning($"[Jugador] vista previa: falta {ruta}"); continue; }
                    var reposo = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Carpeta}/Main_Character_Death.anim");
                    for (int f = 0; f < fases.Length; f++)
                    {
                        reposo.SampleAnimation(go, 0f); // vuelve a la pose de reposo
                        clip.SampleAnimation(go, clip.length * fases[f]);
                        cam.Render();
                        RenderTexture.active = rt;
                        hoja.ReadPixels(new Rect(0, 0, 160, 160), 160 * f, 160 * (clips.Length - 1 - c));
                    }
                }
            hoja.Apply();
            File.WriteAllBytes(Path.Combine(dir, archivo), hoja.EncodeToPNG());
            RenderTexture.active = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(cam.gameObject);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(escena);
            Debug.Log($"[Jugador] vista previa en {dir}/{archivo}");
        }
    }
}
