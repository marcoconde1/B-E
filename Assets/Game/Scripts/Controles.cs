using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>
/// Controles del juego: cada acción tiene una tecla y un botón de mando (Xbox, PlayStation, Switch Pro...).
/// Se cambian en Opciones → Controles y se guardan para todas las partidas (PlayerPrefs "Control_...").
/// Los scripts preguntan aquí (Pulsado / Mantenido / Soltado / Horizontal) en vez de leer la tecla directamente.
///
/// Por defecto:            teclado      mando
///   Izquierda / derecha   A / D        stick izq. o cruceta (también las flechas)
///   Saltar                Espacio      A (✕)
///   Atacar                X            X (□)   mantener = ataque cargado
///   Dash                  C            B (○)
///   Sigilo                Shift        LT      mantener
///   Interactuar           E            Y (△)
///   Cambiar de arma       F            cruceta ↑
///   Habilidad 1 / 2       Z / V        LB / RB
///   Usar poción           R            RT
///   Elegir poción         Q            cruceta ↓
///   Pausa                 Esc          Start
/// Los menús usan botones fijos: A aceptar, B volver, Y equipar, LB / RB pestañas, stick / cruceta para moverse.
/// </summary>
public static class Controles
{
    public enum Accion
    {
        Izquierda, Derecha, Saltar, Atacar, Dash, Sigilo, Interactuar, CambiarArma,
        Habilidad1, Habilidad2, UsarPocion, ElegirPocion, Pausa,
    }

    public enum BotonMando
    {
        Ninguno, A, B, X, Y, LB, RB, LT, RT, CrucetaArriba, CrucetaAbajo, CrucetaIzquierda, CrucetaDerecha,
        Start, Select, L3, R3,
    }

    public static readonly Accion[] Todas = (Accion[])Enum.GetValues(typeof(Accion));

    private static readonly KeyCode[] TeclaPorDefecto =
    {
        KeyCode.A, KeyCode.D, KeyCode.Space, KeyCode.X, KeyCode.C, KeyCode.LeftShift, KeyCode.E, KeyCode.F,
        KeyCode.Z, KeyCode.V, KeyCode.R, KeyCode.Q, KeyCode.Escape,
    };

    private static readonly BotonMando[] MandoPorDefecto =
    {
        BotonMando.CrucetaIzquierda, BotonMando.CrucetaDerecha, BotonMando.A, BotonMando.X, BotonMando.B,
        BotonMando.LT, BotonMando.Y, BotonMando.CrucetaArriba, BotonMando.LB, BotonMando.RB, BotonMando.RT,
        BotonMando.CrucetaAbajo, BotonMando.Start,
    };

    private static readonly string[] Nombres =
    {
        "IZQUIERDA", "DERECHA", "SALTAR", "ATACAR", "DASH", "SIGILO", "INTERACTUAR", "CAMBIAR DE ARMA",
        "HABILIDAD 1", "HABILIDAD 2", "USAR POCIÓN", "ELEGIR POCIÓN", "PAUSA",
    };

    private static KeyCode[] _teclas;
    private static BotonMando[] _mando;

    /// <summary>Al cambiar un control (para refrescar las teclas que se ven en el HUD).</summary>
    public static event Action Cambiado;

    private static void Cargar()
    {
        if (_teclas != null) return;
        _teclas = new KeyCode[Todas.Length];
        _mando = new BotonMando[Todas.Length];
        for (int i = 0; i < Todas.Length; i++)
        {
            _teclas[i] = (KeyCode)PlayerPrefs.GetInt("Control_Tecla_" + Todas[i], (int)TeclaPorDefecto[i]);
            _mando[i] = (BotonMando)PlayerPrefs.GetInt("Control_Mando_" + Todas[i], (int)MandoPorDefecto[i]);
        }
    }

    public static string Nombre(Accion a) => Nombres[(int)a];
    public static KeyCode Tecla(Accion a) { Cargar(); return _teclas[(int)a]; }
    public static BotonMando Boton(Accion a) { Cargar(); return _mando[(int)a]; }

    /// <summary>Pone la tecla; si otra acción la tenía, esa se queda con la tecla vieja (se intercambian).</summary>
    public static void CambiarTecla(Accion a, KeyCode tecla)
    {
        Cargar();
        int i = (int)a;
        int otra = Array.IndexOf(_teclas, tecla);
        if (otra >= 0 && otra != i) _teclas[otra] = _teclas[i];
        _teclas[i] = tecla;
        Guardar();
    }

    /// <summary>Pone el botón; si otra acción lo tenía, se intercambian.</summary>
    public static void CambiarBoton(Accion a, BotonMando boton)
    {
        Cargar();
        int i = (int)a;
        int otra = Array.IndexOf(_mando, boton);
        if (otra >= 0 && otra != i) _mando[otra] = _mando[i];
        _mando[i] = boton;
        Guardar();
    }

    public static void Restaurar()
    {
        Cargar();
        Array.Copy(TeclaPorDefecto, _teclas, _teclas.Length);
        Array.Copy(MandoPorDefecto, _mando, _mando.Length);
        Guardar();
    }

    private static void Guardar()
    {
        for (int i = 0; i < Todas.Length; i++)
        {
            PlayerPrefs.SetInt("Control_Tecla_" + Todas[i], (int)_teclas[i]);
            PlayerPrefs.SetInt("Control_Mando_" + Todas[i], (int)_mando[i]);
        }
        PlayerPrefs.Save();
        Cambiado?.Invoke();
    }

    // ------------------------------------------------------------------ lectura

    /// <summary>Se pulsó la tecla o el botón de la acción en este frame.</summary>
    public static bool Pulsado(Accion a) => Input.GetKeyDown(Tecla(a)) || PulsadoMando(a);

    /// <summary>Está pulsada la tecla o el botón de la acción.</summary>
    public static bool Mantenido(Accion a) => Input.GetKey(Tecla(a)) || MantenidoMando(a);

    /// <summary>Se soltó en este frame (y no sigue pulsada por la otra vía).</summary>
    public static bool Soltado(Accion a) =>
        (Input.GetKeyUp(Tecla(a)) || SoltadoMando(a)) && !Mantenido(a);

    /// <summary>Solo el teclado (p. ej. los números de pociones o atajos que no deben saltar con el mando).</summary>
    public static bool PulsadoTecla(Accion a) => Input.GetKeyDown(Tecla(a));

    /// <summary>-1, 0 o 1: teclas izquierda / derecha, flechas, stick izquierdo y sus botones del mando.</summary>
    public static float Horizontal
    {
        get
        {
            float x = 0f;
            if (Input.GetKey(Tecla(Accion.Izquierda)) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(Tecla(Accion.Derecha)) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (x != 0f) return x;
            if (MantenidoMando(Accion.Izquierda)) x -= 1f;
            if (MantenidoMando(Accion.Derecha)) x += 1f;
            if (x != 0f) return x;
            return StickX;
        }
    }

#if ENABLE_INPUT_SYSTEM
    private const float ZonaMuerta = 0.4f;

    public static bool HayMando => Gamepad.current != null;

    private static ButtonControl Control(BotonMando b)
    {
        Gamepad g = Gamepad.current;
        if (g == null) return null;
        switch (b)
        {
            case BotonMando.A: return g.buttonSouth;
            case BotonMando.B: return g.buttonEast;
            case BotonMando.X: return g.buttonWest;
            case BotonMando.Y: return g.buttonNorth;
            case BotonMando.LB: return g.leftShoulder;
            case BotonMando.RB: return g.rightShoulder;
            case BotonMando.LT: return g.leftTrigger;
            case BotonMando.RT: return g.rightTrigger;
            case BotonMando.CrucetaArriba: return g.dpad.up;
            case BotonMando.CrucetaAbajo: return g.dpad.down;
            case BotonMando.CrucetaIzquierda: return g.dpad.left;
            case BotonMando.CrucetaDerecha: return g.dpad.right;
            case BotonMando.Start: return g.startButton;
            case BotonMando.Select: return g.selectButton;
            case BotonMando.L3: return g.leftStickButton;
            case BotonMando.R3: return g.rightStickButton;
        }
        return null;
    }

    public static bool PulsadoMando(Accion a) { ButtonControl c = Control(Boton(a)); return c != null && c.wasPressedThisFrame; }
    public static bool MantenidoMando(Accion a) { ButtonControl c = Control(Boton(a)); return c != null && c.isPressed; }
    private static bool SoltadoMando(Accion a) { ButtonControl c = Control(Boton(a)); return c != null && c.wasReleasedThisFrame; }

    private static float StickX
    {
        get
        {
            Gamepad g = Gamepad.current;
            if (g == null) return 0f;
            float x = g.leftStick.x.ReadValue();
            return Mathf.Abs(x) < ZonaMuerta ? 0f : Mathf.Sign(x);
        }
    }

    private static bool Fijo(Func<Gamepad, ButtonControl> boton) => Gamepad.current != null && boton(Gamepad.current).wasPressedThisFrame;

    // Botones fijos de los menús.
    public static bool MenuAceptar => Fijo(g => g.buttonSouth);
    public static bool MenuVolver => Fijo(g => g.buttonEast);
    public static bool MenuAlt => Fijo(g => g.buttonNorth);
    public static bool MenuBorrar => Fijo(g => g.buttonWest);
    public static bool MenuPestanaIzq => Fijo(g => g.leftShoulder);
    public static bool MenuPestanaDer => Fijo(g => g.rightShoulder);
    public static bool MenuArriba => Fijo(g => g.dpad.up) || Fijo(g => g.leftStick.up);
    public static bool MenuAbajo => Fijo(g => g.dpad.down) || Fijo(g => g.leftStick.down);
    public static bool MenuIzquierda => Fijo(g => g.dpad.left) || Fijo(g => g.leftStick.left);
    public static bool MenuDerecha => Fijo(g => g.dpad.right) || Fijo(g => g.leftStick.right);

    /// <summary>Para cambiar un control: el botón del mando que se acaba de pulsar.</summary>
    public static bool BotonPulsado(out BotonMando boton)
    {
        boton = BotonMando.Ninguno;
        if (Gamepad.current == null) return false;
        foreach (BotonMando b in Enum.GetValues(typeof(BotonMando)))
        {
            ButtonControl c = Control(b);
            if (c != null && c.wasPressedThisFrame) { boton = b; return true; }
        }
        return false;
    }
#else
    public static bool HayMando => false;
    public static bool PulsadoMando(Accion a) => false;
    public static bool MantenidoMando(Accion a) => false;
    private static bool SoltadoMando(Accion a) => false;
    private static float StickX => 0f;
    public static bool MenuAceptar => false;
    public static bool MenuVolver => false;
    public static bool MenuAlt => false;
    public static bool MenuBorrar => false;
    public static bool MenuPestanaIzq => false;
    public static bool MenuPestanaDer => false;
    public static bool MenuArriba => false;
    public static bool MenuAbajo => false;
    public static bool MenuIzquierda => false;
    public static bool MenuDerecha => false;
    public static bool BotonPulsado(out BotonMando boton) { boton = BotonMando.Ninguno; return false; }
#endif

    // ------------------------------------------------------------------ captura de teclas y nombres

    private static KeyCode[] _teclasValidas;

    /// <summary>Para cambiar un control: la tecla que se acaba de pulsar (sin ratón ni joystick antiguo).</summary>
    public static bool TeclaPulsada(out KeyCode tecla)
    {
        if (_teclasValidas == null)
        {
            var lista = new List<KeyCode>();
            foreach (KeyCode k in Enum.GetValues(typeof(KeyCode)))
                if (k != KeyCode.None && k < KeyCode.Mouse0) lista.Add(k);
            _teclasValidas = lista.ToArray();
        }
        tecla = KeyCode.None;
        if (!Input.anyKeyDown) return false;
        foreach (KeyCode k in _teclasValidas)
            if (Input.GetKeyDown(k)) { tecla = k; return true; }
        return false;
    }

    public static string TextoTecla(KeyCode k)
    {
        switch (k)
        {
            case KeyCode.Space: return "ESPACIO";
            case KeyCode.LeftShift: case KeyCode.RightShift: return "SHIFT";
            case KeyCode.LeftControl: case KeyCode.RightControl: return "CTRL";
            case KeyCode.LeftAlt: case KeyCode.RightAlt: return "ALT";
            case KeyCode.LeftCommand: case KeyCode.RightCommand: return "CMD";
            case KeyCode.Escape: return "ESC";
            case KeyCode.Return: case KeyCode.KeypadEnter: return "ENTER";
            case KeyCode.Backspace: return "BORRAR";
            case KeyCode.Tab: return "TAB";
            case KeyCode.UpArrow: return "ARRIBA";
            case KeyCode.DownArrow: return "ABAJO";
            case KeyCode.LeftArrow: return "IZQ.";
            case KeyCode.RightArrow: return "DER.";
        }
        if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)(k - KeyCode.Alpha0)).ToString();
        if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return "NUM " + (int)(k - KeyCode.Keypad0);
        return k.ToString().ToUpperInvariant();
    }

    public static string TextoBoton(BotonMando b)
    {
        switch (b)
        {
            case BotonMando.Ninguno: return "-";
            case BotonMando.CrucetaArriba: return "CRUZ ARRIBA";
            case BotonMando.CrucetaAbajo: return "CRUZ ABAJO";
            case BotonMando.CrucetaIzquierda: return "CRUZ IZQ.";
            case BotonMando.CrucetaDerecha: return "CRUZ DER.";
        }
        return b.ToString().ToUpperInvariant();
    }

    /// <summary>Lo que se enseña en guías y avisos: la tecla o el botón, según lo último que se usó.</summary>
    public static string Texto(Accion a) => UsandoMando ? TextoBoton(Boton(a)) : TextoTecla(Tecla(a));

    // ------------------------------------------------------------------ teclado o mando

    /// <summary>
    /// El último dispositivo que se tocó fue el mando (botón o stick). Al tocar el teclado o mover el ratón vuelve a
    /// false. La UI enseña las teclas o los botones según esto.
    /// </summary>
    public static bool UsandoMando { get; private set; }

    /// <summary>Al pasar del teclado al mando o al revés.</summary>
    public static event Action DispositivoCambiado;

    /// <summary>Para probar sin mando: hace como si se hubiera tocado el mando (true) o el teclado (false).</summary>
    public static void ForzarMando(bool mando) => PonerMando(mando);

    private static void PonerMando(bool mando)
    {
        if (UsandoMando == mando) return;
        UsandoMando = mando;
        DispositivoCambiado?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        UsandoMando = false;
        DispositivoCambiado = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CrearVigia()
    {
        var go = new GameObject("[Controles] Vigía del mando");
        go.hideFlags = HideFlags.HideInHierarchy;
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<VigiaDispositivo>();
    }

    /// <summary>Mira cada frame si se ha tocado el mando o el teclado / ratón.</summary>
    public static void VigilarDispositivo()
    {
#if ENABLE_INPUT_SYSTEM
        Gamepad g = Gamepad.current;
        if (g != null)
        {
            bool tocado = g.leftStick.ReadValue().sqrMagnitude > 0.25f || g.rightStick.ReadValue().sqrMagnitude > 0.25f;
            if (!tocado)
                foreach (BotonMando b in Enum.GetValues(typeof(BotonMando)))
                {
                    ButtonControl c = Control(b);
                    if (c != null && c.wasPressedThisFrame) { tocado = true; break; }
                }
            if (tocado) { PonerMando(true); return; }
        }
        if (!UsandoMando) return;
        Keyboard k = Keyboard.current;
        if (k != null && k.anyKey.wasPressedThisFrame) { PonerMando(false); return; }
        Mouse m = Mouse.current;
        if (m != null && (m.delta.ReadValue().sqrMagnitude > 9f || m.leftButton.wasPressedThisFrame ||
                          m.rightButton.wasPressedThisFrame))
            PonerMando(false);
#endif
    }

    /// <summary>Nombre corto del botón para las teclas pequeñas del HUD y del mundo (^ v &lt; &gt; = cruceta).</summary>
    public static string BotonCorto(BotonMando b)
    {
        switch (b)
        {
            case BotonMando.Ninguno: return "";
            case BotonMando.CrucetaArriba: return "^";
            case BotonMando.CrucetaAbajo: return "v";
            case BotonMando.CrucetaIzquierda: return "<";
            case BotonMando.CrucetaDerecha: return ">";
            case BotonMando.Start: return "ST";
            case BotonMando.Select: return "SE";
        }
        return b.ToString().ToUpperInvariant();
    }
}

