using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Pantallas completas del juego, montadas como sus maquetas (UI/Referencia/Pantallas, 480 × 270):
    ///   Pantallas.CargarEscena("Hub");                  // fundido tramado + pantalla de carga + fundido
    ///   Pantallas.Muerte(cristales, esencias, alPulsarE);
    ///   Pantallas.Victoria(retraso);                    // al vencer al Rey Maldito → créditos → menú
    ///   Pantallas.Creditos(alCerrar);
    ///   Pantallas.Confirmar(titulo, texto, siAction, noAction);
    ///   Pantallas.Partidas(alJugar(ranura, nueva), alVolver);   // las tres partidas: jugar, nueva, borrar
    /// Se crea sola la primera vez (no hay que ponerla en ninguna escena) y sobrevive a los cambios de escena.
    /// Mientras hay una pantalla abierta, UiModal bloquea la pausa y los controles del jugador.
    /// </summary>
    public partial class Pantallas : MonoBehaviour
    {
        private const float W = 480f, H = 270f;
        private const float PasoTramado = 0.02f;   // LEEME: unos 0,02 s por paso
        private const float PasoCristal = 0.12f;   // LEEME: el cristal de carga alterna cada 0,12 s
        private const float CargaMinima = 0.8f;    // para que se lea el consejo y la escena termine de colocarse

        private static readonly Color Negro = new Color32(0x04, 0x02, 0x03, 0xff);
        private static readonly Color Hueso1 = new Color32(0xec, 0xe0, 0xcc, 0xff);
        private static readonly Color Hueso2 = new Color32(0xc8, 0xb8, 0xa6, 0xff);
        private static readonly Color Sangre3 = new Color32(0xc3, 0x24, 0x3a, 0xff);
        private static readonly Color Sangre4 = new Color32(0xe2, 0x41, 0x4f, 0xff);
        private static readonly Color LineaOscura = new Color32(0x57, 0x21, 0x2f, 0xff);

        private static Pantallas _instancia;

        private ArtePantallas _arte;
        private RectTransform _raiz;
        private RectTransform _pantalla;     // la que se ve ahora (null = ninguna)
        private Image _tramado;
        private Image _cristalCarga;
        private bool _modal;
        private int _abiertaEnFrame;
        private Action _alPulsar;            // E / Enter en muerte, victoria y créditos
        private bool _aceptaVolver;          // Esc / Q también cierra (créditos)

        // Diálogo de confirmación
        private Image _si, _no;
        private int _eleccion;               // 0 = Sí, 1 = No
        private Action _alSi, _alNo;

        /// <summary>Hay una pantalla completa abierta o cargando una escena.</summary>
        public static bool Abierta => _instancia != null && (_instancia._pantalla != null || _instancia.Cargando);

        public bool Cargando { get; private set; }

        private static Pantallas I
        {
            get
            {
                if (_instancia == null)
                {
                    var go = new GameObject("Pantallas");
                    DontDestroyOnLoad(go);
                    _instancia = go.AddComponent<Pantallas>();
                    _instancia.Montar();
                }
                return _instancia;
            }
        }

        // ------------------------------------------------------------------ API

        /// <summary>Cambia de escena con el fundido tramado y la pantalla de carga (con un consejo).</summary>
        public static void CargarEscena(string escena)
        {
            if (I.Cargando) return;
            I.StartCoroutine(I.CargarRutina(escena));
        }

        /// <summary>"HAS MUERTO" con los Cristales perdidos y las Esencias que se conservan. E llama a alPulsar.</summary>
        public static void Muerte(int cristalesPerdidos, int esencias, Action alPulsar) =>
            I.StartCoroutine(I.MuerteRutina(cristalesPerdidos, esencias, alPulsar));

        /// <summary>"La maldición se rompe" tras "retraso" segundos; con E, los créditos y luego el menú principal.</summary>
        public static void Victoria(float retraso = 0f, string menuPrincipal = "MainMenu") =>
            I.StartCoroutine(I.VictoriaRutina(retraso, menuPrincipal));

        /// <summary>Créditos como la maqueta. E, Esc o clic los cierran.</summary>
        public static void Creditos(Action alCerrar) => I.StartCoroutine(I.CreditosRutina(alCerrar));

        public enum TipoAviso { Normal, Peligro, Esencia }

        /// <summary>
        /// Aviso arriba a la derecha (maqueta_avisos): marco según el tipo, icono y texto. Se apilan hacia abajo,
        /// duran unos segundos y se van con un fundido. Si el mismo texto ya está en pantalla, solo se alarga.
        /// </summary>
        public static void Aviso(string texto, Sprite icono = null, TipoAviso tipo = TipoAviso.Normal) =>
            I.MostrarAviso(texto, icono, tipo);

        public enum TipoNumero { Dano, Cristales, Esencias }

        /// <summary>
        /// Número flotante sobre el mundo (maqueta_avisos): "-12" en hueso al golpear, "+15" en rojo con el cristal y
        /// "+1" en morado con la esencia al recoger. Sube un poco y se desvanece. Las monedas seguidas se suman.
        /// </summary>
        public static void Numero(Vector3 mundo, int cantidad, TipoNumero tipo)
        {
            if (cantidad <= 0 || !Application.isPlaying) return;
            I.MostrarNumero(mundo, cantidad, tipo);
        }

        /// <summary>
        /// Cuadro de guía: título y unas líneas de texto, con el juego en pausa. Se cierra con E (o Esc / clic).
        /// </summary>
        public static void Guia(string titulo, string[] lineas, Action alCerrar = null) =>
            I.MontarGuia(titulo, lineas, null, alCerrar);

        /// <summary>Guía con las líneas del teclado y las del mando (cambian solas al pasar de uno a otro).</summary>
        public static void Guia(string titulo, string[] lineas, string[] lineasMando, Action alCerrar) =>
            I.MontarGuia(titulo, lineas, lineasMando, alCerrar);

        /// <summary>Diálogo Sí / No (empieza marcado el No). Esc o Q = No.</summary>
        public static void Confirmar(string titulo, string texto, Action alSi, Action alNo) =>
            I.MontarConfirmacion(titulo, texto, alSi, alNo);

        /// <summary>
        /// Pantalla de partidas (tres ranuras). alJugar(ranura, nueva): nueva = true si hay que empezarla de cero
        /// (ranura vacía o "Nueva" confirmada). alVolver: Esc.
        /// </summary>
        public static void Partidas(Action<int, bool> alJugar, Action alVolver, int seleccion = -1) =>
            I.MontarPartidas(alJugar, alVolver, seleccion);

        // ------------------------------------------------------------------ montaje

        private void Montar()
        {
            _arte = Resources.Load<ArtePantallas>("ArtePantallas");
            if (_arte == null)
            {
                Debug.LogWarning("Pantallas: falta Resources/ArtePantallas.asset (menú Blood and Essence/Pantallas/Crear o actualizar el arte).");
                _arte = ScriptableObject.CreateInstance<ArtePantallas>();
            }

            gameObject.layer = LayerMask.NameToLayer("UI");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // encima de todo el HUD y los menús
            canvas.pixelPerfect = true;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(W, H);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 16;
            gameObject.AddComponent<GraphicRaycaster>();

            // Lienzo de 480 × 270 centrado (como "Pantalla" en los prefabs de UI).
            _raiz = NuevoRect("Pantalla", transform);
            _raiz.anchorMin = _raiz.anchorMax = new Vector2(0.5f, 0.5f);
            _raiz.pivot = new Vector2(0.5f, 0.5f);
            _raiz.sizeDelta = new Vector2(W, H);

            // Números flotantes: debajo de los avisos y de las pantallas.
            _numeros = NuevoRect("Numeros", _raiz);
            _numeros.anchorMin = _numeros.anchorMax = new Vector2(0.5f, 0.5f);
            _numeros.sizeDelta = new Vector2(W, H);

            // Avisos: debajo de cualquier pantalla (las pantallas se añaden después).
            _avisos = NuevoRect("Avisos", _raiz);
            _avisos.anchorMin = _avisos.anchorMax = new Vector2(0.5f, 0.5f);
            _avisos.sizeDelta = new Vector2(W, H);

            // Tramado de la transición: siempre el último hijo, encima de la pantalla que haya.
            RectTransform t = Caja(_raiz, "Tramado", 0, 0, W, H);
            Estirar(t, 4f); // cubre también el borde si la ventana no es 16:9
            _tramado = t.gameObject.AddComponent<Image>();
            _tramado.type = Image.Type.Tiled;
            _tramado.raycastTarget = false;
            PonerTramado(0);
        }

        private int _pasoTramado;

        private void PonerTramado(int paso)
        {
            _pasoTramado = paso;
            Sprite s = _arte.tramado != null && paso < _arte.tramado.Length ? _arte.tramado[paso] : null;
            _tramado.sprite = s;
            // Sin el sprite: un fundido normal a negro.
            _tramado.color = s != null ? Color.white : new Color(Negro.r, Negro.g, Negro.b, paso / 16f);
            _tramado.enabled = paso > 0;
            _tramado.transform.SetAsLastSibling();
        }

        /// <summary>Solo para las pruebas del editor: sin fundidos ni carga mínima (Unity en segundo plano va a saltos).</summary>
        public static bool SinFundido;

        private IEnumerator Fundir(bool aNegro)
        {
            if (SinFundido) { PonerTramado(aNegro ? 16 : 0); yield break; }
            // Desde donde esté (si ya está en negro, no vuelve a empezar).
            int desde = aNegro ? _pasoTramado : 16 - _pasoTramado;
            for (int i = desde; i <= 16; i++)
            {
                PonerTramado(aNegro ? i : 16 - i);
                yield return new WaitForSecondsRealtime(PasoTramado);
            }
        }

        private RectTransform NuevaPantalla(string nombre)
        {
            CerrarPantalla();
            _pantalla = NuevoRect(nombre, _raiz);
            _pantalla.anchorMin = Vector2.zero;
            _pantalla.anchorMax = Vector2.one;
            _pantalla.offsetMin = _pantalla.offsetMax = Vector2.zero;
            _abiertaEnFrame = Time.frameCount;
            if (!_modal) { UiModal.Push(); _modal = true; }
            _tramado.transform.SetAsLastSibling();
            return _pantalla;
        }

        private void CerrarPantalla()
        {
            if (_pantalla != null) Destroy(_pantalla.gameObject);
            _pantalla = null;
            _cristalCarga = null;
            _si = _no = null;
            _alPulsar = null;
            _alSi = _alNo = null;
            _aceptaVolver = false;
            _marcos = null;
            _filasControles = null;
            if (_modal) { UiModal.Pop(); _modal = false; }
            CerradaEnFrame = Time.frameCount;
        }

        // ------------------------------------------------------------------ carga

        private IEnumerator CargarRutina(string escena)
        {
            Cargando = true;
            yield return Fundir(true);

            RectTransform p = NuevaPantalla("Carga");
            Fondo(p, Negro);
            string[] consejos = _arte.consejos;
            if (consejos != null && consejos.Length > 0)
                Texto(p, "Consejo", consejos[UnityEngine.Random.Range(0, consejos.Length)], 0, 130, W,
                      TextAlignmentOptions.Top, UiColors.Metal);
            Texto(p, "Cargando", "CARGANDO...", 393, 248, 60, TextAlignmentOptions.TopLeft, Hueso2);
            if (_arte.cristalCarga != null && _arte.cristalCarga.Length > 0)
                _cristalCarga = Imagen(p, "Cristal", _arte.cristalCarga[0], 445, 244);
            PonerTramado(0);

            Time.timeScale = 1f;
            float inicio = Time.unscaledTime;
            AsyncOperation op = null;
            if (Application.CanStreamedLevelBeLoaded(escena))
            {
                op = SceneManager.LoadSceneAsync(escena);
                op.allowSceneActivation = false;
                while (op.progress < 0.9f) yield return null;
            }
            else Debug.LogError($"Pantallas: la escena '{escena}' no está en Build Settings.");

            while (Time.unscaledTime - inicio < (SinFundido ? 3f : CargaMinima)) yield return null;
            if (op != null)
            {
                op.allowSceneActivation = true;
                while (!op.isDone) yield return null;
            }
            // Dos fotogramas para que la escena nueva haga sus Awake/Start y coloque cámara, jugador y sala.
            yield return null;
            yield return null;

            PonerTramado(16);
            CerrarPantalla();
            Cargando = false;
            yield return Fundir(false);
        }

        // ------------------------------------------------------------------ muerte

        private IEnumerator MuerteRutina(int cristales, int esencias, Action alPulsar)
        {
            yield return Fundir(true);
            RectTransform p = NuevaPantalla("Muerte");
            Fondo(p, Negro);
            Imagen(p, "Titulo", _arte.muerteTitulo, 181, 88);
            // Separador: punto, línea y punto.
            Bloque(p, "PuntoI", Sangre3, 171, 119, 1, 1);
            Bloque(p, "Linea", LineaOscura, 173, 119, 134, 1);
            Bloque(p, "PuntoD", Sangre3, 308, 119, 1, 1);

            Texto(p, "Cristales", "CRISTALES PERDIDOS", 180, 130, 100, TextAlignmentOptions.TopLeft, Sangre4);
            Imagen(p, "IconoCristal", _arte.iconoCristal, 281, 128);
            Texto(p, "NumCristales", cristales.ToString(), 291, 130, 40, TextAlignmentOptions.TopLeft, UiColors.Bone);
            Texto(p, "Esencias", "ESENCIAS CONSERVADAS", 180, 142, 100, TextAlignmentOptions.TopLeft, UiColors.Essence);
            Imagen(p, "IconoEsencia", _arte.iconoEsencia, 281, 140);
            Texto(p, "NumEsencias", esencias.ToString(), 291, 142, 40, TextAlignmentOptions.TopLeft, UiColors.Bone);

            TextoDoble(p, "Pulsa", "PULSA E PARA VOLVER AL SANTUARIO", "PULSA A PARA VOLVER AL SANTUARIO", 176, Hueso2);
            _alPulsar = alPulsar;
            PonerTramado(0);
        }

        // ------------------------------------------------------------------ victoria y créditos

        private IEnumerator VictoriaRutina(float retraso, string menu)
        {
            if (retraso > 0f) yield return new WaitForSecondsRealtime(retraso);
            yield return Fundir(true);
            RectTransform p = NuevaPantalla("Victoria");
            Fondo(p, Negro);
            Imagen(p, "Fondo", _arte.victoriaFondo, 0, 0);
            Imagen(p, "Titulo1", _arte.victoriaTitulo1, 173, 66);
            Imagen(p, "Titulo2", _arte.victoriaTitulo2, 193, 88);
            // La tilde de "MALDICIÓN" (el sprite no la trae; la maqueta sí): dos bloques de 2 × 2.
            if (_arte.victoriaTitulo1 != null)
            {
                var tilde = new Color32(0xf3, 0xe3, 0xd3, 0xff);
                Bloque(p, "Tilde1", tilde, 289, 68, 2, 2);
                Bloque(p, "Tilde2", tilde, 287, 70, 2, 2);
            }
            Texto(p, "Subtitulo", "EL CICLO HA TERMINADO", 0, 122, W, TextAlignmentOptions.Top, Hueso2);
            TextoDoble(p, "Pulsa", "PULSA E PARA CONTINUAR", "PULSA A PARA CONTINUAR", 240, UiColors.Metal);
            _alPulsar = () => StartCoroutine(CreditosRutina(() =>
            {
                Game.Progress.RunState.ResetRun();
                CargarEscena(menu);
            }));
            yield return Fundir(false);
        }

        private IEnumerator CreditosRutina(Action alCerrar)
        {
            yield return Fundir(true);
            RectTransform p = NuevaPantalla("Creditos");
            Fondo(p, Negro);
            if (_arte.victoriaFondo != null)
            {
                Imagen(p, "Fondo", _arte.victoriaFondo, 0, 0);
                // Más oscuro que en la victoria: la luna y la ciudad apenas se ven.
                Bloque(p, "Oscurecer", new Color(Negro.r, Negro.g, Negro.b, 0.7f), 0, 0, W, H);
            }
            Imagen(p, "Titulo", _arte.creditosTitulo, 193, 18);

            float y = 52f;
            if (_arte.creditos != null)
                foreach (ArtePantallas.SeccionCreditos s in _arte.creditos)
                {
                    Texto(p, "Seccion", s.titulo, 0, y, W, TextAlignmentOptions.Top, Sangre3, titulo: true);
                    y += 13f;
                    if (s.nombres != null)
                        foreach (string n in s.nombres)
                        {
                            Texto(p, "Nombre", n, 0, y, W, TextAlignmentOptions.Top, UiColors.Bone);
                            y += 9f;
                        }
                    y += 10f;
                }
            Imagen(p, "Gracias", _arte.creditosGracias, 143, 222);

            _aceptaVolver = true;
            _alPulsar = () => StartCoroutine(CerrarConFundido(alCerrar));
            yield return Fundir(false);
        }

        private IEnumerator CerrarConFundido(Action despues)
        {
            yield return Fundir(true);
            CerrarPantalla();
            despues?.Invoke();
            if (!Cargando) yield return Fundir(false);
        }

        // ------------------------------------------------------------------ confirmación

        private void MontarGuia(string titulo, string[] lineas, string[] lineasMando, Action alCerrar)
        {
            RectTransform p = NuevaPantalla("Guia");
            if (_arte.oscurecer != null)
            {
                Image o = Imagen(p, "Oscurecer", _arte.oscurecer, 0, 0);
                o.type = Image.Type.Simple;
                o.color = new Color(1f, 1f, 1f, 0.7f);
                Estirar(o.rectTransform, 4f);
            }
            else Bloque(p, "Oscurecer", new Color(0f, 0f, 0f, 0.7f), 0, 0, W, H);

            int n = lineas != null ? lineas.Length : 0;
            float alto = 44 + 10 * n;
            float y0 = (H - alto) / 2f;
            RectTransform marco = Caja(p, "Marco", 40, y0, W - 80, alto);
            Image m = marco.gameObject.AddComponent<Image>();
            m.sprite = _arte.marcoSangre;
            m.type = Image.Type.Sliced;
            m.raycastTarget = false;

            Texto(p, "Titulo", titulo, 0, y0 + 9, W, TextAlignmentOptions.Top, UiColors.Bone, titulo: true);
            for (int i = 0; i < n; i++)
            {
                if (lineasMando != null && i < lineasMando.Length)
                    TextoDoble(p, "Linea" + i, lineas[i], lineasMando[i], y0 + 26 + 10 * i, UiColors.Metal);
                else
                    Texto(p, "Linea" + i, lineas[i], 0, y0 + 26 + 10 * i, W, TextAlignmentOptions.Top, UiColors.Metal);
            }
            TextoDoble(p, "Continuar", "E  CONTINUAR", "A  CONTINUAR", y0 + alto - 13, Hueso2);

            float escala = Time.timeScale;
            Time.timeScale = 0f; // el juego espera mientras lees
            _aceptaVolver = true;
            _alPulsar = () =>
            {
                Game.Audio.Sonido.MenuAceptar();
                CerrarPantalla();
                Time.timeScale = escala > 0f ? escala : 1f;
                alCerrar?.Invoke();
            };
        }

        private void MontarConfirmacion(string titulo, string texto, Action alSi, Action alNo)
        {
            RectTransform p = NuevaPantalla("Confirmacion");
            if (_arte.oscurecer != null)
            {
                Image o = Imagen(p, "Oscurecer", _arte.oscurecer, 0, 0);
                o.type = Image.Type.Simple; // color liso: estirado, no en mosaico
                o.color = new Color(1f, 1f, 1f, 0.6f); // el sprite es un color sólido: el juego se ve detrás, oscurecido
                Estirar(o.rectTransform, 4f);
            }
            else Bloque(p, "Oscurecer", new Color(0f, 0f, 0f, 0.6f), 0, 0, W, H);

            RectTransform marco = Caja(p, "Marco", 130, 89, 220, 92);
            Image m = marco.gameObject.AddComponent<Image>();
            m.sprite = _arte.marcoSangre;
            m.type = Image.Type.Sliced;
            m.raycastTarget = false;

            Texto(p, "Titulo", titulo, 0, 99, W, TextAlignmentOptions.Top, UiColors.Bone, titulo: true);
            string[] lineas = (texto ?? "").Split('\n');
            for (int i = 0; i < lineas.Length; i++)
                Texto(p, "Texto" + i, lineas[i], 0, 115 + 8 * i, W, TextAlignmentOptions.Top, UiColors.Metal);

            _si = Imagen(p, "Si", _arte.siNormal, 179, 151);
            _no = Imagen(p, "No", _arte.noNormal, 268, 151);
            Clicable(_si, 0);
            Clicable(_no, 1);

            _alSi = alSi;
            _alNo = alNo;
            _eleccion = -1;
            Elegir(1, false); // empieza en "No", como la maqueta
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void Clicable(Image img, int opcion)
        {
            if (img == null) return;
            img.raycastTarget = true;
            var trigger = img.gameObject.AddComponent<EventTrigger>();
            var entra = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entra.callback.AddListener(_ => Elegir(opcion));
            trigger.triggers.Add(entra);
            var clic = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            clic.callback.AddListener(_ => { Elegir(opcion); StartCoroutine(Aceptar()); });
            trigger.triggers.Add(clic);
        }

        private void Elegir(int opcion, bool sonar = true)
        {
            if (sonar && opcion != _eleccion) Game.Audio.Sonido.MenuMover();
            _eleccion = opcion;
            if (_si != null) Poner(_si, opcion == 0 ? _arte.siHover : _arte.siNormal);
            if (_no != null) Poner(_no, opcion == 1 ? _arte.noHover : _arte.noNormal);
        }

        private IEnumerator Aceptar()
        {
            Image boton = _eleccion == 0 ? _si : _no;
            if (boton == null) yield break;
            Poner(boton, _eleccion == 0 ? _arte.siPulsado : _arte.noPulsado);
            Action accion = _eleccion == 0 ? _alSi : _alNo;
            if (_eleccion == 0) Game.Audio.Sonido.MenuAceptar(); else Game.Audio.Sonido.MenuVolver();
            _si = _no = null; // no se puede pulsar dos veces
            yield return new WaitForSecondsRealtime(0.08f);
            CerrarPantalla();
            accion?.Invoke();
        }

        // ------------------------------------------------------------------ partidas

        private static readonly string[] Romanos = { "I", "II", "III" };
        private Image[] _marcos;
        private int _ranura;
        private Action<int, bool> _alJugar;
        private Action _alVolverPartidas;

        private void MontarPartidas(Action<int, bool> alJugar, Action alVolver, int seleccion)
        {
            RectTransform p = NuevaPantalla("Partidas");
            if (_arte.oscurecer != null)
            {
                Image o = Imagen(p, "Oscurecer", _arte.oscurecer, 0, 0);
                o.type = Image.Type.Simple; // color liso: estirado (en mosaico sobre tanta superficie salen demasiadas teselas)
                o.color = new Color(1f, 1f, 1f, 0.85f);
                o.raycastTarget = true; // tapa los botones del menú de detrás
                Estirar(o.rectTransform, 400f);
            }
            else
            {
                Fondo(p, new Color(0f, 0f, 0f, 0.85f));
                p.GetChild(p.childCount - 1).GetComponent<Image>().raycastTarget = true;
            }

            Texto(p, "Titulo", "PARTIDAS", 0, 34, W, TextAlignmentOptions.Top, UiColors.Bone, titulo: true);

            _marcos = new Image[Game.Progress.PlayerProgress.Ranuras];
            for (int i = 0; i < _marcos.Length; i++)
            {
                const float x = 110f, w = 260f, h = 46f;
                float y = 56f + i * 54f;
                RectTransform caja = Caja(p, "Partida" + (i + 1), x, y, w, h);
                Image m = caja.gameObject.AddComponent<Image>();
                m.sprite = _arte.marcoSangre;
                m.type = Image.Type.Sliced;
                if (m.sprite == null) m.color = LineaOscura;
                _marcos[i] = m;
                ClicablePartida(m, i);

                var r = Game.Progress.PlayerProgress.Resumen(i);
                Texto(p, "Nombre" + i, "PARTIDA " + Romanos[i], x + 12, y + 10, 120, TextAlignmentOptions.TopLeft,
                      r.existe ? UiColors.Bone : UiColors.Metal, titulo: true);
                if (!r.existe)
                {
                    Texto(p, "Vacia" + i, "VACÍA - EMPIEZA UNA PARTIDA NUEVA", x + 12, y + 28, w - 24,
                          TextAlignmentOptions.TopLeft, UiColors.Metal);
                    continue;
                }
                Texto(p, "Fecha" + i, r.fecha, x + 12, y + 11, w - 24, TextAlignmentOptions.TopRight, UiColors.Metal);
                string zonas = r.zonas == 0 ? "ZONA I" : r.zonas == 1 ? "ZONA II" : "MALDICIÓN ROTA";
                Texto(p, "Datos" + i,
                      $"<color={UiColors.Hex(UiColors.Essence)}>{r.esencias} ESENCIAS</color>   {r.mejoras} MEJORAS   {zonas}",
                      x + 12, y + 28, w - 24, TextAlignmentOptions.TopLeft, UiColors.Metal);
            }

            TextoDoble(p, "Ayuda", "E JUGAR     N NUEVA     X BORRAR     ESC VOLVER",
                       "A JUGAR     Y NUEVA     X BORRAR     B VOLVER", 226, UiColors.Metal);

            _alJugar = alJugar;
            _alVolverPartidas = alVolver;
            if (seleccion < 0)
            {
                // Empieza en la partida activa si existe; si no, en la primera vacía.
                seleccion = Game.Progress.PlayerProgress.RanuraActiva;
                if (!Game.Progress.PlayerProgress.Existe(seleccion))
                    for (int i = 0; i < _marcos.Length; i++)
                        if (Game.Progress.PlayerProgress.Existe(i)) { seleccion = i; break; }
            }
            _ranura = -1;
            ElegirPartida(seleccion, false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void ClicablePartida(Image img, int ranura)
        {
            img.raycastTarget = true;
            var trigger = img.gameObject.AddComponent<EventTrigger>();
            var entra = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entra.callback.AddListener(_ => ElegirPartida(ranura));
            trigger.triggers.Add(entra);
            var clic = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            clic.callback.AddListener(_ => { ElegirPartida(ranura); JugarPartida(); });
            trigger.triggers.Add(clic);
        }

        private void ElegirPartida(int ranura, bool sonar = true)
        {
            if (_marcos == null) return;
            int nueva = Mathf.Clamp(ranura, 0, _marcos.Length - 1);
            if (sonar && nueva != _ranura) Game.Audio.Sonido.MenuMover();
            _ranura = nueva;
            for (int i = 0; i < _marcos.Length; i++)
                if (_marcos[i] != null)
                    _marcos[i].color = i == _ranura ? Color.white : new Color(0.45f, 0.4f, 0.42f, 1f);
        }

        private void EntradaPartidas(bool aceptar, bool volver)
        {
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Controles.MenuArriba) ElegirPartida(_ranura - 1);
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) || Controles.MenuAbajo) ElegirPartida(_ranura + 1);

            int ranura = _ranura;
            Action<int, bool> alJugar = _alJugar;
            Action alVolver = _alVolverPartidas;
            bool existe = Game.Progress.PlayerProgress.Existe(ranura);
            string nombre = "PARTIDA " + Romanos[ranura];

            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Delete) || Controles.MenuBorrar)
            {
                if (!existe) return;
                Confirmar($"¿BORRAR LA {nombre}?", "SE PERDERÁN SUS ESENCIAS\nY TODO LO COMPRADO.",
                    () => { Game.Progress.PlayerProgress.Borrar(ranura); Partidas(alJugar, alVolver, ranura); },
                    () => Partidas(alJugar, alVolver, ranura));
            }
            else if (Input.GetKeyDown(KeyCode.N) || Controles.MenuAlt)
            {
                if (!existe) { JugarPartida(); return; }
                Confirmar("¿EMPEZAR DE NUEVO?", $"SE BORRARÁ LA {nombre}\nY EMPEZARÁS DESDE CERO.",
                    () => { CerrarPantalla(); alJugar?.Invoke(ranura, true); },
                    () => Partidas(alJugar, alVolver, ranura));
            }
            else if (aceptar) JugarPartida();
            else if (volver)
            {
                Game.Audio.Sonido.MenuVolver();
                CerrarPantalla();
                alVolver?.Invoke();
            }
        }

        private void JugarPartida()
        {
            if (_marcos == null) return;
            Game.Audio.Sonido.MenuAceptar();
            int ranura = _ranura;
            bool nueva = !Game.Progress.PlayerProgress.Existe(ranura);
            Action<int, bool> alJugar = _alJugar;
            CerrarPantalla();
            alJugar?.Invoke(ranura, nueva);
        }

        // ------------------------------------------------------------------ entrada

        private void Update()
        {
            ActualizarAvisos();
            ActualizarNumeros();

            if (_cristalCarga != null && _arte.cristalCarga.Length > 0)
            {
                int f = (int)(Time.unscaledTime / PasoCristal) % _arte.cristalCarga.Length;
                if (_arte.cristalCarga[f] != null) _cristalCarga.sprite = _arte.cristalCarga[f];
            }

            if (_pantalla == null || Time.frameCount == _abiertaEnFrame) return;

            bool aceptar = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) ||
                           Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) ||
                           Controles.MenuAceptar;
            bool volver = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Q) ||
                          Input.GetKeyDown(KeyCode.Backspace) || Controles.MenuVolver;

            if (_marcos != null) { EntradaPartidas(aceptar, volver); return; }
            if (_filasControles != null) { EntradaControles(aceptar, volver); return; }

            if (_si != null || _no != null)
            {
                float h = Input.GetAxisRaw("Horizontal");
                if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) || Controles.MenuIzquierda) Elegir(0);
                else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || Controles.MenuDerecha) Elegir(1);
                else if (Mathf.Abs(h) > 0.5f) Elegir(h < 0f ? 0 : 1);

                if (volver) { Elegir(1); StartCoroutine(Aceptar()); }
                else if (aceptar) StartCoroutine(Aceptar());
                return;
            }

            if (_alPulsar != null && (aceptar || (_aceptaVolver && (volver || Input.GetMouseButtonDown(0)))))
            {
                Action a = _alPulsar;
                _alPulsar = null; // una sola vez
                a();
            }
        }

        private void OnDestroy()
        {
            if (_modal) UiModal.Pop();
            if (_instancia == this) _instancia = null;
        }

        // ------------------------------------------------------------------ avisos (maqueta_avisos, px)

        private const float AvisoDerecha = 474f;   // borde derecho de los marcos
        private const float AvisoY = 42f;          // el primero
        private const float AvisoPaso = 25f;       // 22 de alto + 3 de aire
        private const float AvisoAlto = 22f;
        private const float AvisoDura = 3f;        // LEEME: segundos en pantalla
        private const float AvisoEntra = 0.15f, AvisoSale = 0.3f;
        private const int AvisosMax = 4;

        private class AvisoVivo
        {
            public string texto;
            public RectTransform r;
            public CanvasGroup grupo;
            public float t;
            public float y;
        }

        private RectTransform _avisos;
        private readonly List<AvisoVivo> _vivos = new List<AvisoVivo>();

        private void MostrarAviso(string texto, Sprite icono, TipoAviso tipo)
        {
            if (string.IsNullOrEmpty(texto) || _avisos == null) return;
            foreach (AvisoVivo v in _vivos)
                if (v.texto == texto) { v.t = Mathf.Min(v.t, AvisoEntra); return; }
            while (_vivos.Count >= AvisosMax) { Destroy(_vivos[0].r.gameObject); _vivos.RemoveAt(0); }

            RectTransform r = Caja(_avisos, "Aviso", 0, 0, 10, AvisoAlto);
            var grupo = r.gameObject.AddComponent<CanvasGroup>();
            grupo.blocksRaycasts = grupo.interactable = false;

            Sprite marco = tipo == TipoAviso.Peligro ? _arte.avisoPeligro
                         : tipo == TipoAviso.Esencia ? _arte.avisoEsencia : _arte.avisoNormal;
            Image fondo = Caja(r, "Marco", 0, 0, 10, AvisoAlto).gameObject.AddComponent<Image>();
            fondo.raycastTarget = false;
            if (marco != null) { fondo.sprite = marco; fondo.type = Image.Type.Sliced; }
            else fondo.color = new Color32(0x1d, 0x0d, 0x13, 0xff);

            // Icono centrado en un hueco de 16 × 16 a 6 px del borde (los de 8 × 8 también caben).
            if (icono == null && tipo == TipoAviso.Esencia) icono = _arte.iconoEsencia;
            if (icono != null)
            {
                Vector2 tam = icono.rect.size;
                Imagen(r, "Icono", icono, 6f + Mathf.Floor((16f - tam.x) * 0.5f), 3f + Mathf.Floor((16f - tam.y) * 0.5f));
            }

            TMP_Text txt = Texto(r, "Texto", texto, 25f, 8f, 300f, TextAlignmentOptions.TopLeft, Hueso1);
            float ancho = Mathf.Ceil(txt.GetPreferredValues(texto).x);
            txt.rectTransform.sizeDelta = new Vector2(ancho + 2f, txt.rectTransform.sizeDelta.y);
            float w = 25f + ancho + 5f;
            r.sizeDelta = new Vector2(w, AvisoAlto);
            fondo.rectTransform.sizeDelta = new Vector2(w, AvisoAlto);

            var vivo = new AvisoVivo { texto = texto, r = r, grupo = grupo, y = AvisoY + AvisoPaso * _vivos.Count };
            _vivos.Add(vivo);
            ColocarAviso(vivo);
        }

        private void ActualizarAvisos()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _vivos.Count - 1; i >= 0; i--)
            {
                AvisoVivo v = _vivos[i];
                v.t += dt;
                if (v.t < AvisoDura && v.r != null) continue;
                if (v.r != null) Destroy(v.r.gameObject);
                _vivos.RemoveAt(i);
            }
            for (int i = 0; i < _vivos.Count; i++)
            {
                AvisoVivo v = _vivos[i];
                v.y = Mathf.MoveTowards(v.y, AvisoY + AvisoPaso * i, 120f * dt); // los de abajo suben al irse uno
                ColocarAviso(v);
            }
        }

        // Entra deslizándose desde la derecha y se va con un fundido; siempre en píxeles enteros.
        private static void ColocarAviso(AvisoVivo v)
        {
            float entra = Mathf.Clamp01(v.t / AvisoEntra);
            float sale = Mathf.Clamp01((AvisoDura - v.t) / AvisoSale);
            float x = AvisoDerecha - v.r.sizeDelta.x + Mathf.Round((1f - entra) * (1f - entra) * 16f);
            v.r.anchoredPosition = new Vector2(x, -Mathf.Round(v.y));
            v.grupo.alpha = Mathf.Min(entra, sale);
        }

        // ------------------------------------------------------------------ números flotantes (px)

        private const float NumeroDura = 0.8f;     // LEEME: segundos en pantalla
        private const float NumeroSube = 12f;      // px que sube
        private const float NumeroSale = 0.25f;    // fundido final
        private const float NumeroSuma = 0.45f;    // monedas recogidas en este tiempo se suman al mismo número
        private static readonly Color Esencia = new Color32(0xe0, 0xb0, 0xf0, 0xff);

        private class NumeroVivo
        {
            public TipoNumero tipo;
            public int cantidad;
            public Vector3 mundo;
            public float t, desvio;
            public RectTransform r;
            public CanvasGroup grupo;
            public TMP_Text[] textos;
            public Image icono;
        }

        private RectTransform _numeros;
        private readonly List<NumeroVivo> _vivosNumeros = new List<NumeroVivo>();

        private void MostrarNumero(Vector3 mundo, int cantidad, TipoNumero tipo)
        {
            if (_numeros == null) return;
            // Las monedas que se recogen seguidas van al mismo número (se ve "+15" en vez de tres "+5").
            if (tipo != TipoNumero.Dano)
                foreach (NumeroVivo v in _vivosNumeros)
                    if (v.tipo == tipo && v.t < NumeroSuma)
                    {
                        v.cantidad += cantidad;
                        v.t = 0f;
                        PonerTextoNumero(v);
                        return;
                    }

            var n = new NumeroVivo { tipo = tipo, cantidad = cantidad, mundo = mundo };
            n.desvio = tipo == TipoNumero.Dano ? UnityEngine.Random.Range(-4, 5) : 0f;
            n.r = Caja(_numeros, "Numero", 0, 0, 10, 9);
            n.grupo = n.r.gameObject.AddComponent<CanvasGroup>();
            n.grupo.blocksRaycasts = n.grupo.interactable = false;

            // Contorno negro de 1 px: ocho copias desplazadas y el número de color encima.
            n.textos = new TMP_Text[9];
            int k = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    n.textos[k++] = Texto(n.r, "Contorno", "", 1 + dx, 1 + dy, 40f, TextAlignmentOptions.TopLeft, Negro);
                }
            Color color = tipo == TipoNumero.Dano ? Hueso1 : tipo == TipoNumero.Cristales ? Sangre4 : Esencia;
            n.textos[8] = Texto(n.r, "Numero", "", 1, 1, 40f, TextAlignmentOptions.TopLeft, color);

            Sprite icono = tipo == TipoNumero.Cristales ? _arte.iconoCristal : tipo == TipoNumero.Esencias ? _arte.iconoEsencia : null;
            if (icono != null) n.icono = Imagen(n.r, "Icono", icono, 0, -1);

            PonerTextoNumero(n);
            _vivosNumeros.Add(n);
            ColocarNumero(n);
        }

        private static void PonerTextoNumero(NumeroVivo n)
        {
            string texto = (n.tipo == TipoNumero.Dano ? "-" : "+") + n.cantidad;
            foreach (TMP_Text t in n.textos) t.text = texto;
            float ancho = Mathf.Ceil(n.textos[8].GetPreferredValues(texto).x);
            float w = ancho + 2f;
            if (n.icono != null)
            {
                n.icono.rectTransform.anchoredPosition = new Vector2(w + 3f, 1f);
                w += 3f + n.icono.rectTransform.sizeDelta.x;
            }
            n.r.sizeDelta = new Vector2(w, 9f);
        }

        private void ActualizarNumeros()
        {
            bool pausa = PauseMenu.IsPaused;
            if (_numeros.gameObject.activeSelf == pausa) _numeros.gameObject.SetActive(!pausa);
            float dt = Time.deltaTime;
            for (int i = _vivosNumeros.Count - 1; i >= 0; i--)
            {
                NumeroVivo n = _vivosNumeros[i];
                n.t += dt;
                if (n.t < NumeroDura && n.r != null) { ColocarNumero(n); continue; }
                if (n.r != null) Destroy(n.r.gameObject);
                _vivosNumeros.RemoveAt(i);
            }
        }

        // Sigue su punto del mundo, sube con frenado y se desvanece al final; siempre en píxeles enteros.
        private void ColocarNumero(NumeroVivo n)
        {
            Camera cam = Camera.main;
            if (cam == null) { n.grupo.alpha = 0f; return; }
            Vector3 pantalla = cam.WorldToScreenPoint(n.mundo);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_numeros, pantalla, null, out Vector2 local);
            float avance = Mathf.Clamp01(n.t / NumeroDura);
            float sube = Mathf.Round((1f - (1f - avance) * (1f - avance)) * NumeroSube);
            float x = Mathf.Round(local.x + W * 0.5f + n.desvio - n.r.sizeDelta.x * 0.5f);
            float y = Mathf.Round(H * 0.5f - local.y - 10f - sube);
            n.r.anchoredPosition = new Vector2(x, -y);
            n.grupo.alpha = Mathf.Clamp01((NumeroDura - n.t) / NumeroSale);
        }

        // ------------------------------------------------------------------ ayudantes (x, y desde arriba a la izquierda, en px)

        private static RectTransform NuevoRect(string nombre, Transform padre)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var r = (RectTransform)go.transform;
            r.SetParent(padre, false);
            return r;
        }

        private static RectTransform Caja(Transform padre, string nombre, float x, float y, float w, float h)
        {
            RectTransform r = NuevoRect(nombre, padre);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        private static void Estirar(RectTransform r, float margen)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(-margen, -margen);
            r.offsetMax = new Vector2(margen, margen);
        }

        // Fondo opaco que tapa también lo que sobre fuera de 480 × 270.
        private static void Fondo(RectTransform p, Color c)
        {
            Image img = Bloque(p, "Fondo", c, 0, 0, W, H);
            Estirar(img.rectTransform, 400f);
        }

        private static Image Bloque(RectTransform p, string nombre, Color c, float x, float y, float w, float h)
        {
            Image img = Caja(p, nombre, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        private static Image Imagen(RectTransform p, string nombre, Sprite s, float x, float y)
        {
            Vector2 tam = s != null ? s.rect.size : Vector2.one;
            Image img = Caja(p, nombre, x, y, tam.x, tam.y).gameObject.AddComponent<Image>();
            Poner(img, s);
            img.raycastTarget = false;
            if (s == null) img.enabled = false;
            return img;
        }

        private static void Poner(Image img, Sprite s)
        {
            if (img == null || s == null) return;
            img.sprite = s;
            img.rectTransform.sizeDelta = s.rect.size;
        }

        /// <summary>
        /// Texto con la fuente pixel. (x, y) es donde empieza la parte de arriba de las letras en la maqueta:
        /// las dos fuentes reservan 2 px encima para las tildes.
        /// </summary>
        private TMP_Text Texto(RectTransform p, string nombre, string texto, float x, float y, float w,
                               TextAlignmentOptions alineacion, Color color, bool titulo = false,
                               float alto = 0f, float paso = 0f)
        {
            float linea = titulo ? 11f : 9f; // lineHeight de fuente_titulo / fuente_peque
            RectTransform r = Caja(p, nombre, x, y - 2f, w, Mathf.Max(linea, alto));
            var tmp = r.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset fuente = titulo ? _arte.fuenteTitulo : _arte.fuentePeque;
            if (fuente != null) tmp.font = fuente;
            tmp.fontSize = linea;
            tmp.text = texto;
            tmp.fontStyle = FontStyles.UpperCase;
            tmp.color = color;
            tmp.alignment = alineacion;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            if (paso > 0f) tmp.lineSpacing = (paso - linea) * 100f / linea;
            tmp.extraPadding = false;
            tmp.raycastTarget = false;

            // Centrado en píxel entero: si el texto mide un número impar de píxeles, TMP lo deja a medio píxel
            // y la fuente coge píxeles de la letra de al lado. Cada línea se centra a mano y se redondea.
            if (alineacion == TextAlignmentOptions.Top && !texto.Contains("\n")) Centrar(tmp, texto, x, w);
            return tmp;
        }

        private static void Centrar(TMP_Text tmp, string texto, float x, float w)
        {
            RectTransform r = tmp.rectTransform;
            float ancho = Mathf.Ceil(tmp.GetPreferredValues(texto).x);
            float izq = Mathf.Round(x + (w - ancho) * 0.5f);
            tmp.alignment = TextAlignmentOptions.TopLeft;
            r.anchoredPosition = new Vector2(izq, r.anchoredPosition.y);
            r.sizeDelta = new Vector2(ancho + 2f, r.sizeDelta.y);
        }

        /// <summary>
        /// Texto centrado con una versión para el teclado y otra para el mando: cambia solo al pasar de uno a otro.
        /// </summary>
        private TMP_Text TextoDoble(RectTransform p, string nombre, string teclado, string mando, float y, Color color)
        {
            TMP_Text t = Texto(p, nombre, Controles.UsandoMando ? mando : teclado, 0, y, W, TextAlignmentOptions.Top, color);
            TextoSegunMando.Poner(t, teclado, mando, (tmp, txt) => Centrar(tmp, txt, 0, W));
            return t;
        }
    }
}
