using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Accion = Controles.Accion;

namespace Game.UI
{
    /// <summary>
    /// Opciones → Controles: cambiar la tecla y el botón del mando de cada acción.
    ///   W / S (o stick / cruceta): fila · A / D: columna teclado o mando · E / A: cambiar · Q / B: volver.
    /// Al cambiar, se espera a la siguiente tecla (o botón); si ya la usaba otra acción, se intercambian.
    /// La última fila restaura los controles por defecto.
    /// </summary>
    public partial class Pantallas
    {
        /// <summary>Frame en el que se cerró la última pantalla (para que el menú de debajo no lea la misma tecla).</summary>
        public static int CerradaEnFrame { get; private set; } = -1;

        private const float FilaY0 = 58f, FilaPaso = 12f;
        private const float ColAccion = 78f, ColTecla = 236f, ColMando = 330f, AnchoCol = 90f;

        private TMP_Text[,] _filasControles;  // [fila, 0 nombre / 1 tecla / 2 mando]
        private TMP_Text _restaurar;
        private int _filaControl, _columnaControl = 1;
        private bool _esperandoControl;
        private int _esperaDesdeFrame;
        private Action _alCerrarControles;

        private static int FilasControles => Controles.Todas.Length + 1; // + "restaurar"

        public static void PantallaControles(Action alCerrar = null) => I.MontarControles(alCerrar);

        private void MontarControles(Action alCerrar)
        {
            RectTransform p = NuevaPantalla("Controles");
            if (_arte.oscurecer != null)
            {
                Image o = Imagen(p, "Oscurecer", _arte.oscurecer, 0, 0);
                o.type = Image.Type.Simple;
                o.color = new Color(1f, 1f, 1f, 0.85f);
                Estirar(o.rectTransform, 4f);
            }
            else Bloque(p, "Oscurecer", new Color(0f, 0f, 0f, 0.85f), 0, 0, W, H);

            RectTransform marco = Caja(p, "Marco", 60, 14, W - 120, H - 28);
            Image m = marco.gameObject.AddComponent<Image>();
            m.sprite = _arte.marcoSangre;
            m.type = Image.Type.Sliced;
            m.raycastTarget = false;

            Texto(p, "Titulo", "CONTROLES", 0, 23, W, TextAlignmentOptions.Top, UiColors.Bone, titulo: true);
            Texto(p, "CabAccion", "ACCIÓN", ColAccion, 44, AnchoCol, TextAlignmentOptions.TopLeft, Hueso2);
            Texto(p, "CabTecla", "TECLADO", ColTecla, 44, AnchoCol, TextAlignmentOptions.TopLeft, Hueso2);
            Texto(p, "CabMando", "MANDO", ColMando, 44, AnchoCol, TextAlignmentOptions.TopLeft, Hueso2);

            _filasControles = new TMP_Text[Controles.Todas.Length, 3];
            for (int i = 0; i < Controles.Todas.Length; i++)
            {
                float y = FilaY0 + FilaPaso * i;
                _filasControles[i, 0] = Texto(p, "Accion" + i, "", ColAccion, y, 150, TextAlignmentOptions.TopLeft, UiColors.Metal);
                _filasControles[i, 1] = Texto(p, "Tecla" + i, "", ColTecla, y, AnchoCol, TextAlignmentOptions.TopLeft, UiColors.Metal);
                _filasControles[i, 2] = Texto(p, "Mando" + i, "", ColMando, y, AnchoCol, TextAlignmentOptions.TopLeft, UiColors.Metal);
            }
            _restaurar = Texto(p, "Restaurar", "RESTAURAR LOS CONTROLES POR DEFECTO", ColAccion,
                               FilaY0 + FilaPaso * Controles.Todas.Length + 4, 300, TextAlignmentOptions.TopLeft, UiColors.Metal);

            TextoDoble(p, "Ayuda", "W / S  ELEGIR    A / D  TECLADO O MANDO    E  CAMBIAR    Q  VOLVER",
                       "CRUZ  ELEGIR    IZQ. / DER.  TECLADO O MANDO    A  CAMBIAR    B  VOLVER", H - 30, Hueso2);

            _filaControl = 0;
            _columnaControl = 1;
            _esperandoControl = false;
            _alCerrarControles = alCerrar;
            PintarControles();
        }

        private void PintarControles()
        {
            if (_filasControles == null) return;
            for (int i = 0; i < Controles.Todas.Length; i++)
            {
                Accion a = Controles.Todas[i];
                bool fila = i == _filaControl;
                _filasControles[i, 0].text = Controles.Nombre(a);
                _filasControles[i, 0].color = fila ? UiColors.Bone : UiColors.Metal;
                for (int c = 1; c <= 2; c++)
                {
                    bool celda = fila && c == _columnaControl;
                    string txt = c == 1 ? Controles.TextoTecla(Controles.Tecla(a)) : Controles.TextoBoton(Controles.Boton(a));
                    if (celda && _esperandoControl) txt = c == 1 ? "PULSA UNA TECLA..." : "PULSA UN BOTÓN...";
                    else if (celda) txt = "> " + txt;
                    _filasControles[i, c].text = txt;
                    _filasControles[i, c].color = celda ? (_esperandoControl ? Sangre4 : UiColors.Bone) : UiColors.Metal;
                }
            }
            bool enRestaurar = _filaControl == Controles.Todas.Length;
            _restaurar.text = (enRestaurar ? "> " : "") + "RESTAURAR LOS CONTROLES POR DEFECTO";
            _restaurar.color = enRestaurar ? UiColors.Bone : UiColors.Metal;
        }

        private void EntradaControles(bool aceptar, bool volver)
        {
            if (_esperandoControl)
            {
                if (Time.frameCount <= _esperaDesdeFrame) return; // no coger la misma tecla que lo abrió
                Accion a = Controles.Todas[_filaControl];
                if (_columnaControl == 1)
                {
                    if (!Controles.TeclaPulsada(out KeyCode k)) return;
                    if (k != KeyCode.Backspace) Controles.CambiarTecla(a, k); // Borrar = cancelar
                }
                else
                {
                    if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)) { }
                    else if (!Controles.BotonPulsado(out Controles.BotonMando b)) return;
                    else Controles.CambiarBoton(a, b);
                }
                _esperandoControl = false;
                Game.Audio.Sonido.MenuAceptar();
                PintarControles();
                return;
            }

            int filas = FilasControles;
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Controles.MenuArriba)
                MoverControl((_filaControl + filas - 1) % filas, _columnaControl);
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) || Controles.MenuAbajo)
                MoverControl((_filaControl + 1) % filas, _columnaControl);
            else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) || Controles.MenuIzquierda)
                MoverControl(_filaControl, 1);
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || Controles.MenuDerecha)
                MoverControl(_filaControl, 2);
            else if (aceptar)
            {
                Game.Audio.Sonido.MenuAceptar();
                if (_filaControl == Controles.Todas.Length) Controles.Restaurar();
                else
                {
                    _esperandoControl = true;
                    _esperaDesdeFrame = Time.frameCount;
                }
                PintarControles();
            }
            else if (volver)
            {
                Game.Audio.Sonido.MenuVolver();
                Action alCerrar = _alCerrarControles;
                _alCerrarControles = null;
                CerrarPantalla();
                alCerrar?.Invoke();
            }
        }

        private void MoverControl(int fila, int columna)
        {
            if (fila == _filaControl && columna == _columnaControl) return;
            Game.Audio.Sonido.MenuMover();
            _filaControl = fila;
            _columnaControl = columna;
            PintarControles();
        }
    }
}
