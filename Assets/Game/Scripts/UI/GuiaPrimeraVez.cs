using System.Collections;
using System.Collections.Generic;
using Game.Progress;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI
{
    /// <summary>
    /// La primera vez (por partida) que entras al Hub o a una zona sale un cuadro que lo explica
    /// (Pantallas.Guia). Se crea solo al arrancar el juego; los textos están aquí abajo.
    /// </summary>
    public class GuiaPrimeraVez : MonoBehaviour
    {
        private const float Espera = 2.5f; // deja ver antes el cartel con el nombre de la zona

        private static readonly Dictionary<string, (string titulo, string[] lineas)> Textos =
            new Dictionary<string, (string, string[])>
        {
            ["Hub"] = ("EL SANTUARIO", new[]
            {
                "AQUÍ DESPIERTAS CADA VEZ QUE MUERES.",
                "EN LOS ALTARES GASTAS LAS ESENCIAS EN MEJORAS PARA SIEMPRE.",
                "LOS PORTALES TE LLEVAN A LAS ZONAS DE LA CIUDADELA.",
                "LO QUE CONSIGUES SE QUEDA CONTIGO MIENTRAS NO MUERAS.",
            }),
            ["Zona 1 controles"] = ("CONTROLES", null), // las líneas salen de Controles (LineasControles)
            ["Zona 1"] = ("ENEMIGOS DE LA ZONA", new[]
            {
                "MIRÓN: TE VE DE LEJOS, TE PERSIGUE Y ATACA CON ZARPAZOS.",
                "OYENTE: DUERME, PERO DESPIERTA SI TE OYE. AGACHADO NO HACES RUIDO.",
                "CENTINELA: SE CUBRE CON EL ESCUDO. GOLPÉALO POR LA ESPALDA.",
                "MAGO EXPLOSIVO: CORRE HACIA TI Y EXPLOTA. ALÉJATE SI PARPADEA.",
            }),
            ["Zona 2"] = ("ENEMIGOS DE LA ZONA", new[]
            {
                "LOS MISMOS QUE EN LA PRIMERA ZONA, PERO MÁS FUERTES:",
                "MIRÓN ÉLITE: TE VE DE LEJOS. NO DEJES QUE TE ALCANCE.",
                "GRAN OYENTE: DESPIERTA SI TE OYE. MUÉVETE AGACHADO.",
                "CENTINELA CORRUPTO: SE CUBRE CON EL ESCUDO. VE POR LA ESPALDA.",
                "MAGO DEL CAOS: CORRE HACIA TI Y EXPLOTA. MANTÉN LA DISTANCIA.",
            }),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Crear()
        {
            var go = new GameObject("GuiaPrimeraVez");
            DontDestroyOnLoad(go);
            go.AddComponent<GuiaPrimeraVez>();
        }

        private void OnEnable() => SceneManager.sceneLoaded += AlCargar;
        private void OnDisable() => SceneManager.sceneLoaded -= AlCargar;
        private void Start() => AlCargar(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        private void AlCargar(Scene escena, LoadSceneMode modo)
        {
            if (!Textos.ContainsKey(escena.name) || PlayerProgress.GuiaVista(escena.name)) return;
            StopAllCoroutines();
            StartCoroutine(Mostrar(escena.name));
        }

        private IEnumerator Mostrar(string id)
        {
            yield return new WaitForSecondsRealtime(Espera);
            while (Pantallas.Abierta || UiModal.IsOpen) yield return null; // carga, pausa u otro menú
            if (SceneManager.GetActiveScene().name != id || PlayerProgress.GuiaVista(id)) yield break;
            PlayerProgress.MarcarGuia(id);
            MostrarGuia(id);
        }

        /// <summary>La guía de la escena; en la Zona 1 van antes los controles (al cerrar uno sale el otro).</summary>
        private static void MostrarGuia(string id)
        {
            var t = Textos[id];
            if (Textos.TryGetValue(id + " controles", out var c))
                Pantallas.Guia(c.titulo, c.lineas ?? LineasControles(false), c.lineas != null ? null : LineasControles(true),
                               () => Pantallas.Guia(t.titulo, t.lineas));
            else
                Pantallas.Guia(t.titulo, t.lineas);
        }

        /// <summary>Los controles que tiene puestos el jugador: las teclas o, con <paramref name="mando"/>, los botones.</summary>
        public static string[] LineasControles(bool mando)
        {
            string T(Controles.Accion a) =>
                mando ? Controles.TextoBoton(Controles.Boton(a)) : Controles.TextoTecla(Controles.Tecla(a));
            return new[]
            {
                $"MOVERSE: {T(Controles.Accion.Izquierda)} Y {T(Controles.Accion.Derecha)}" +
                    (mando ? "   (O EL STICK)" : "   (O LAS FLECHAS)"),
                $"SALTAR: {T(Controles.Accion.Saltar)}        DASH: {T(Controles.Accion.Dash)}",
                $"ATACAR: {T(Controles.Accion.Atacar)}   (MANTÉN Y SUELTA PARA UN ATAQUE CARGADO)",
                $"CAMBIAR DE ARMA: {T(Controles.Accion.CambiarArma)}",
                $"HABILIDADES: {T(Controles.Accion.Habilidad1)} Y {T(Controles.Accion.Habilidad2)}",
                $"POCIONES: {T(Controles.Accion.ElegirPocion)} PARA ELEGIR Y {T(Controles.Accion.UsarPocion)} PARA USAR",
                $"AGACHARSE (SIN HACER RUIDO): {T(Controles.Accion.Sigilo)}",
                $"INTERACTUAR: {T(Controles.Accion.Interactuar)}        PAUSA: {T(Controles.Accion.Pausa)}",
                "PUEDES CAMBIARLOS EN OPCIONES > CONTROLES.",
            };
        }

        /// <summary>Para probar: vuelve a enseñar la guía de la escena actual.</summary>
        public static void MostrarOtraVez()
        {
            var g = FindAnyObjectByType<GuiaPrimeraVez>();
            string id = SceneManager.GetActiveScene().name;
            if (g == null || !Textos.ContainsKey(id)) { Debug.LogWarning($"[Guía] No hay guía para '{id}'."); return; }
            g.StopAllCoroutines();
            MostrarGuia(id);
        }
    }
}
