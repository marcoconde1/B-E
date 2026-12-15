using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Teclas de los menús, las mismas que muestran las maquetas:
    /// E = acción (comprar, mejorar, usar), Q = salir / volver, A / D = pestaña, R = equipar.
    /// En el mando: A (submit) = acción, B = salir, LB / RB = pestaña, Y = equipar.
    /// E (o la tecla de Interactuar de Opciones → Controles) también interactúa en el mundo; con el mando, el botón de
    /// Interactuar solo cuenta fuera de los menús (dentro, Y es "equipar").
    /// </summary>
    public static class UiInput
    {
        public static bool Action =>
            Input.GetKeyDown(KeyCode.E) || Controles.PulsadoTecla(Controles.Accion.Interactuar) ||
            (!UiModal.IsOpen && !Pantallas.Abierta && Controles.PulsadoMando(Controles.Accion.Interactuar));

        public static bool Back =>
            Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Escape) ||
            Input.GetKeyDown(KeyCode.Backspace) || Controles.MenuVolver;

        public static bool TabPrev => Input.GetKeyDown(KeyCode.A) || Controles.MenuPestanaIzq;

        public static bool TabNext => Input.GetKeyDown(KeyCode.D) || Controles.MenuPestanaDer;

        public static bool Alt => Input.GetKeyDown(KeyCode.R) || Controles.MenuAlt;
    }

    /// <summary>
    /// Cuenta los menús "modales" abiertos (tiendas y opciones) para que la pausa y el jugador
    /// no lean las mismas teclas mientras están abiertos.
    /// </summary>
    public static class UiModal
    {
        private static int _openCount;

        public static int LastClosedFrame { get; private set; } = -1;

        public static bool IsOpen => _openCount > 0;

        /// <summary>True si hay un menú abierto o se acaba de cerrar en este frame.</summary>
        public static bool BlocksInput => _openCount > 0 || LastClosedFrame == Time.frameCount;

        public static void Push() => _openCount++;

        public static void Pop()
        {
            _openCount = Mathf.Max(0, _openCount - 1);
            LastClosedFrame = Time.frameCount;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _openCount = 0;
            LastClosedFrame = -1;
        }
    }

    /// <summary>Colores de texto de la paleta (LEEME_UI).</summary>
    public static class UiColors
    {
        public static readonly Color Bone = new Color32(0xec, 0xe0, 0xcc, 0xff);       // hueso1: texto normal
        public static readonly Color Metal = new Color32(0x8a, 0x7f, 0x78, 0xff);      // metal2: secundario
        public static readonly Color Blood = new Color32(0xe2, 0x41, 0x4f, 0xff);      // valores destacados
        public static readonly Color NoMoney = new Color32(0xc3, 0x24, 0x3a, 0xff);    // sangre3: precio que no alcanza
        public static readonly Color Essence = new Color32(0xe0, 0xb0, 0xf0, 0xff);    // esencia4

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }
}
