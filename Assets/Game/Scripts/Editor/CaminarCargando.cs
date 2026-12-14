using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Caminar lento mientras se carga el arma.
    ///   - Main_Character_ChargeWalk: piernas, brazo izquierdo y cabeza de Walk; torso, brazo derecho y espada fijos en
    ///     la pose final de ChargeAttackR (la espada levantada).
    ///   - Main_Character_ChargeHold: la pose de carga quieto (para cuando dejas de andar sin soltar la carga).
    ///   - En el Animator: ChargeAttackR → ChargeWalk ⇄ ChargeHold según "walking", con las mismas salidas que la carga.
    ///   - Parámetro "walkSpeed" (velocidad de Walk y ChargeWalk): PlayerMovement lo baja mientras cargas.
    /// Se puede volver a ejecutar: rehace los clips y no duplica estados.
    /// </summary>
    public static class CaminarCargando
    {
        private const string Controlador = "Assets/Game/Animations/Player/Main_Character.controller";
        private const string ClipAndar = "Assets/Game/Animations/Player/Main_Character_Walk.anim";
        private const string ClipCarga = "Assets/Game/Animations/Player/Sword/Main_Character_ChargeAttackR.anim";
        private const string ClipAndarCargando = "Assets/Game/Animations/Player/Sword/Main_Character_ChargeWalk.anim";
        private const string ClipQuietoCargando = "Assets/Game/Animations/Player/Sword/Main_Character_ChargeHold.anim";
        public const string ParamVelocidad = "walkSpeed";
        /// <summary>Disparador para entrar en la carga (una vez). Con el bool isCharging en Any State se volvía a
        /// entrar desde ChargeWalk/ChargeHold cada fotograma y la animación parpadeaba.</summary>
        public const string ParamEmpezarCarga = "chargeStart";
        /// <summary>Ritmo de los pies al andar cargando, sobre el de andar (que ya va a walkSpeed).</summary>
        private const float ritmoPies = 1f;

        [MenuItem("Blood and Essence/Jugador/Crear caminar cargando")]
        public static void Crear()
        {
            var andar = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipAndar);
            var carga = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipCarga);
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controlador);
            if (andar == null || carga == null || ac == null) { Debug.LogError("[Caminar cargando] Falta el controlador o algún clip."); return; }

            // Huesos que pone la carga: esos van fijos en la pose de carga; el resto, de andar.
            var deCarga = AnimationUtility.GetCurveBindings(carga).Select(b => b.path)
                .Where(p => !p.Contains("Muslo") && !p.Contains("Pierna")).Distinct().ToList();
            bool EsDeCarga(string path) => deCarga.Contains(path); // solo esos huesos: el brazo izquierdo y la cabeza (hijos del torso) siguen andando

            AnimationClip andando = Rehacer(ClipAndarCargando, andar);
            var finalCarga = new Dictionary<string, float>();
            foreach (var b in AnimationUtility.GetCurveBindings(carga))
                finalCarga[Clave(b)] = AnimationUtility.GetEditorCurve(carga, b).Evaluate(carga.length);

            foreach (var b in AnimationUtility.GetCurveBindings(andar))
            {
                var curva = AnimationUtility.GetEditorCurve(andar, b);
                bool pierna = b.path.Contains("Muslo") || b.path.Contains("Pierna");
                bool torso = b.path == "body/torso";
                if (EsDeCarga(b.path) && !torso) continue; // brazo de la espada: fijo en la pose de carga (abajo)
                if (b.path.Contains("Arm_L"))
                {
                    // La otra mano también quieta (sin el balanceo de andar): su posición media.
                    AnimationUtility.SetEditorCurve(andando, b, Alrededor(curva, andar.length, Media(curva, andar.length), 0f));
                    continue;
                }
                // Piernas: la postura abierta de la carga + medio paso de andar (paso corto, con cuidado).
                // Torso: la pose de carga + un poco del balanceo de andar, para que no vaya rígido.
                if (pierna && piernasNormales) { AnimationUtility.SetEditorCurve(andando, b, curva); continue; }
                float escala = pierna ? amplitudPiernas : torso ? amplitudTorso : 1f;
                if ((pierna || torso) && finalCarga.TryGetValue(Clave(b), out float baseCarga))
                    curva = Alrededor(curva, andar.length, baseCarga, escala);
                else if (torso) continue;
                AnimationUtility.SetEditorCurve(andando, b, curva);
            }
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(andar))
                if (!EsDeCarga(b.path)) AnimationUtility.SetObjectReferenceCurve(andando, b, AnimationUtility.GetObjectReferenceCurve(andar, b));
            // Lo que la carga pone y andar no (brazo de la espada, la espada, ejes del torso que andar no mueve): fijo.
            var puestas = new HashSet<string>(AnimationUtility.GetCurveBindings(andando).Select(Clave));
            PoseFinal(carga, andando, andar.length, b => !puestas.Contains(Clave(b)) && (EsDeCarga(b.path) || b.path.Contains("Muslo") || b.path.Contains("Pierna")));

            AnimationClip quieto = Rehacer(ClipQuietoCargando, carga);
            PoseFinal(carga, quieto, 1f, _ => true);

            Conectar(ac, carga, andando, quieto);
            AssetDatabase.SaveAssets();
            Debug.Log("[Caminar cargando] Clips ChargeWalk / ChargeHold creados y conectados en el Animator.");
        }

        /// <summary>Cuánto de la zancada de andar se conserva al andar cargando (1 = zancada normal).</summary>
        private const float amplitudPiernas = 0.5f;
        /// <summary>true: las piernas andan igual que en Walk (paso normal); false: medio paso desde la postura de carga.</summary>
        private const bool piernasNormales = true;
        /// <summary>Cuánto del balanceo del torso de andar se suma a la pose de carga.</summary>
        private const float amplitudTorso = 0.4f;

        private static string Clave(EditorCurveBinding b) => b.path + "|" + b.propertyName;

        /// <summary>La curva de andar, centrada en "centro" y con su movimiento multiplicado por "escala".</summary>
        private static float Media(AnimationCurve curva, float duracion)
        {
            const int muestras = 60;
            float media = 0f;
            for (int i = 0; i < muestras; i++) media += curva.Evaluate(duracion * i / muestras);
            return media / muestras;
        }

        private static AnimationCurve Alrededor(AnimationCurve curva, float duracion, float centro, float escala)
        {
            const int muestras = 60;
            float media = 0f;
            for (int i = 0; i < muestras; i++) media += curva.Evaluate(duracion * i / muestras);
            media /= muestras;
            var claves = curva.keys;
            for (int i = 0; i < claves.Length; i++)
            {
                claves[i].value = centro + (claves[i].value - media) * escala;
                claves[i].inTangent *= escala;
                claves[i].outTangent *= escala;
            }
            return new AnimationCurve(claves) { preWrapMode = curva.preWrapMode, postWrapMode = curva.postWrapMode };
        }

        private static AnimationClip Rehacer(string ruta, AnimationClip modelo)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ruta);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ruta); }
            clip.ClearCurves();
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) AnimationUtility.SetObjectReferenceCurve(clip, b, null);
            clip.frameRate = modelo.frameRate;
            var ajustes = AnimationUtility.GetAnimationClipSettings(clip);
            ajustes.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, ajustes);
            return clip;
        }

        /// <summary>Copia el último fotograma de "origen" como valor fijo (de 0 a "duracion") en "destino".</summary>
        private static void PoseFinal(AnimationClip origen, AnimationClip destino, float duracion, System.Func<EditorCurveBinding, bool> filtro)
        {
            foreach (var b in AnimationUtility.GetCurveBindings(origen))
            {
                if (!filtro(b)) continue;
                float v = AnimationUtility.GetEditorCurve(origen, b).Evaluate(origen.length);
                AnimationUtility.SetEditorCurve(destino, b, AnimationCurve.Constant(0f, duracion, v));
            }
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(origen))
            {
                if (!filtro(b)) continue;
                var claves = AnimationUtility.GetObjectReferenceCurve(origen, b);
                if (claves == null || claves.Length == 0) continue;
                var ultima = claves[claves.Length - 1];
                AnimationUtility.SetObjectReferenceCurve(destino, b, new[]
                {
                    new ObjectReferenceKeyframe { time = 0f, value = ultima.value },
                    new ObjectReferenceKeyframe { time = duracion, value = ultima.value },
                });
            }
        }

        private static void Conectar(AnimatorController ac, AnimationClip carga, AnimationClip andando, AnimationClip quieto)
        {
            if (!ac.parameters.Any(p => p.name == ParamVelocidad))
                ac.AddParameter(new AnimatorControllerParameter { name = ParamVelocidad, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            var todos = new List<(AnimatorState estado, AnimatorStateMachine sm)>();
            Recoger(ac.layers[0].stateMachine, todos);
            var (estCarga, sm) = todos.FirstOrDefault(t => t.estado.motion == carga);
            var estAndar = todos.FirstOrDefault(t => t.estado.name == "Walk").estado;
            if (estCarga == null) { Debug.LogError("[Caminar cargando] No encuentro el estado de ChargeAttackR."); return; }

            if (estAndar != null) { estAndar.speedParameterActive = true; estAndar.speedParameter = ParamVelocidad; }

            AnimatorState Estado(string nombre, AnimationClip clip, Vector3 pos)
            {
                var e = todos.FirstOrDefault(t => t.estado.name == nombre).estado;
                if (e == null) { e = sm.AddState(nombre, pos); todos.Add((e, sm)); }
                e.motion = clip;
                foreach (var t in e.transitions.ToArray()) e.RemoveTransition(t);
                return e;
            }
            var pos0 = sm.states.First(s => s.state == estCarga).position;
            var estAndando = Estado("ChargeWalk", andando, pos0 + new Vector3(0f, 70f, 0f));
            var estQuieto = Estado("ChargeHold", quieto, pos0 + new Vector3(0f, 140f, 0f));
            estAndando.speedParameterActive = true;
            estAndando.speedParameter = ParamVelocidad;
            estAndando.speed = ritmoPies;

            // Any State → carga: con el disparador, no con el bool (si no, parpadea al andar cargando).
            if (!ac.parameters.Any(p => p.name == ParamEmpezarCarga))
                ac.AddParameter(ParamEmpezarCarga, AnimatorControllerParameterType.Trigger);
            foreach (var t in ac.layers[0].stateMachine.anyStateTransitions.Where(t => t.destinationState == estCarga))
            {
                foreach (var c in t.conditions.ToArray())
                    if (c.parameter == "isCharging") t.RemoveCondition(c);
                if (!t.conditions.Any(c => c.parameter == ParamEmpezarCarga)) t.AddCondition(AnimatorConditionMode.If, 0f, ParamEmpezarCarga);
            }

            // Quitar transiciones antiguas de la carga hacia estos estados, para no duplicarlas.
            foreach (var t in estCarga.transitions.Where(t => t.destinationState == estAndando || t.destinationState == estQuieto).ToArray())
                estCarga.RemoveTransition(t);

            // Las salidas de la carga (soltar → ataque fuerte, daño, muerte...) valen también para andar y quieto cargando.
            foreach (var original in estCarga.transitions)
            {
                if (original.conditions.Length == 0) continue; // las de "al acabar la animación" no valen en un bucle
                foreach (var e in new[] { estAndando, estQuieto })
                {
                    var t = original.destinationStateMachine != null ? e.AddTransition(original.destinationStateMachine)
                        : original.isExit ? e.AddExitTransition() : e.AddTransition(original.destinationState);
                    t.hasExitTime = false;
                    t.duration = original.duration;
                    t.offset = original.offset;
                    t.interruptionSource = original.interruptionSource;
                    t.canTransitionToSelf = original.canTransitionToSelf;
                    foreach (var c in original.conditions) t.AddCondition(c.mode, c.threshold, c.parameter);
                }
            }

            AnimatorStateTransition Paso(AnimatorState de, AnimatorState a, bool andandoCond)
            {
                var t = de.AddTransition(a);
                t.hasExitTime = false;
                t.duration = 0.1f;
                t.AddCondition(andandoCond ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "walking");
                return t;
            }
            Paso(estCarga, estAndando, true);
            Paso(estQuieto, estAndando, true);
            Paso(estAndando, estQuieto, false);
            EditorUtility.SetDirty(ac);
        }

        private static void Recoger(AnimatorStateMachine sm, List<(AnimatorState, AnimatorStateMachine)> lista)
        {
            foreach (var s in sm.states) lista.Add((s.state, sm));
            foreach (var hijo in sm.stateMachines) Recoger(hijo.stateMachine, lista);
        }
    }
}
