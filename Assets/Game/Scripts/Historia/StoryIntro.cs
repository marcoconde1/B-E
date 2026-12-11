using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Story
{
    /// <summary>
    /// Introducción de la historia al estilo Undertale: páginas con una ilustración opcional y texto que se escribe
    /// letra a letra. Entre páginas se funde con la transición tramada de la guía de UI (transicion_tramado_00..16).
    ///
    /// Controles: E, Enter, Espacio o clic = terminar de escribir / pasar de página. Esc = saltar la historia.
    /// Al terminar carga "Escena siguiente" (el Hub).
    ///
    /// Es independiente del resto del juego: vive en su propia escena (Historia) y no usa scripts de otras carpetas.
    /// Para que salga al pulsar Jugar, en la escena MainMenu cambia "Game Scene Name" de MainMenuController a "Historia".
    /// </summary>
    public class StoryIntro : MonoBehaviour
    {
        [Serializable]
        public class Page
        {
            [Tooltip("Ilustración opcional (pixel art de unos 200 × 110 px). Vacío = solo texto, centrado.")]
            public Sprite image;
            [TextArea(3, 8)] public string text;
            [Tooltip("Si está marcado, el texto se escribe con la fuente de títulos y centrado (pantalla de título).")]
            public bool isTitle;
        }

        [Header("Páginas")]
        [SerializeField] private Page[] _pages = DefaultPages();

        [Header("Referencias (las pone el menú Blood and Essence > Historia)")]
        [SerializeField] private Image _picture;
        [SerializeField] private TMP_Text _body;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private GameObject _continueHint;
        [Tooltip("Imagen a pantalla completa para la transición (en mosaico).")]
        [SerializeField] private Image _transition;
        [Tooltip("transicion_tramado_00..16 en orden. Vacío = fundido normal a negro.")]
        [SerializeField] private Sprite[] _ditherFrames;

        [Header("Ritmo")]
        [SerializeField] private float _charactersPerSecond = 28f;
        [Tooltip("Pausa extra tras . ! ? (segundos).")]
        [SerializeField] private float _sentencePause = 0.35f;
        [Tooltip("Pausa extra tras , ; : (segundos).")]
        [SerializeField] private float _commaPause = 0.12f;
        [Tooltip("Segundos por paso de la transición (guía de UI: unos 0,02).")]
        [SerializeField] private float _ditherStep = 0.02f;

        [Header("Sonido (opcional)")]
        [SerializeField] private AudioSource _typeSound;
        [Tooltip("Suena cada este número de letras.")]
        [SerializeField] private int _soundEvery = 2;

        [Header("Al terminar")]
        [SerializeField] private string _nextScene = "Hub";

        private bool _skipping;

        private void Start()
        {
            if (_continueHint != null) _continueHint.SetActive(false);
            StartCoroutine(Play());
        }

        private void Update()
        {
            if (!_skipping && (Input.GetKeyDown(KeyCode.Escape) || SafeButton("Cancel")))
            {
                _skipping = true;
                StopAllCoroutines();
                StartCoroutine(Finish());
            }
        }

        // ------------------------------------------------------------------ secuencia

        private IEnumerator Play()
        {
            SetCover(1f);
            for (int i = 0; i < _pages.Length; i++)
            {
                ShowPage(_pages[i]);
                yield return Transition(false);
                yield return TypeText(_pages[i].isTitle ? _title : _body);
                yield return WaitForAdvance();
                yield return Transition(true);
            }
            yield return LoadNext();
        }

        private IEnumerator Finish()
        {
            yield return Transition(true);
            yield return LoadNext();
        }

        private IEnumerator LoadNext()
        {
            if (Application.CanStreamedLevelBeLoaded(_nextScene)) SceneManager.LoadScene(_nextScene);
            else Debug.LogError($"StoryIntro: la escena '{_nextScene}' no está en Build Settings (Build Profiles > Scene List).");
            yield break;
        }

        private void ShowPage(Page page)
        {
            bool hasImage = page.image != null && !page.isTitle;
            if (_picture != null)
            {
                _picture.sprite = page.image;
                _picture.enabled = hasImage;
                // 1 píxel del dibujo = 1 píxel de la pantalla de 480 × 270, importe como se importe.
                if (hasImage) _picture.rectTransform.sizeDelta = page.image.rect.size;
            }

            if (_title != null)
            {
                _title.gameObject.SetActive(page.isTitle);
                if (page.isTitle) _title.text = page.text;
            }

            if (_body != null)
            {
                _body.gameObject.SetActive(!page.isTitle);
                if (!page.isTitle)
                {
                    _body.text = page.text;
                    // Sin ilustración el texto baja al centro de la pantalla.
                    RectTransform rect = _body.rectTransform;
                    rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, hasImage ? -150f : -95f);
                }
            }

            if (_continueHint != null) _continueHint.SetActive(false);
        }

        private IEnumerator TypeText(TMP_Text text)
        {
            if (text == null) yield break;
            text.ForceMeshUpdate();
            int total = text.textInfo.characterCount;
            text.maxVisibleCharacters = 0;

            float delay = 1f / Mathf.Max(1f, _charactersPerSecond);
            for (int shown = 0; shown < total; shown++)
            {
                text.maxVisibleCharacters = shown + 1;

                char c = text.textInfo.characterInfo[shown].character;
                if (_typeSound != null && !char.IsWhiteSpace(c) && _soundEvery > 0 && shown % _soundEvery == 0)
                    _typeSound.Play();

                float wait = delay;
                if (c == '.' || c == '!' || c == '?') wait += _sentencePause;
                else if (c == ',' || c == ';' || c == ':') wait += _commaPause;

                // Pulsar durante la escritura la completa de golpe.
                float t = 0f;
                while (t < wait)
                {
                    if (AdvancePressed())
                    {
                        text.maxVisibleCharacters = total;
                        yield return null; // que la misma pulsación no pase también de página
                        yield break;
                    }
                    t += Time.deltaTime;
                    yield return null;
                }
            }
        }

        private IEnumerator WaitForAdvance()
        {
            if (_continueHint != null) _continueHint.SetActive(true);
            float blink = 0f;
            while (!AdvancePressed())
            {
                // El indicador parpadea cada 0,5 s.
                blink += Time.deltaTime;
                if (_continueHint != null) _continueHint.SetActive(blink % 1f < 0.5f);
                yield return null;
            }
            if (_continueHint != null) _continueHint.SetActive(false);
        }

        /// <summary>Tramado de 00 a 16 para fundir a negro (toBlack) y de 16 a 00 para volver.</summary>
        private IEnumerator Transition(bool toBlack)
        {
            int steps = _ditherFrames != null && _ditherFrames.Length > 1 ? _ditherFrames.Length - 1 : 16;
            for (int i = 0; i <= steps; i++)
            {
                SetCover(toBlack ? i / (float)steps : 1f - i / (float)steps);
                yield return new WaitForSeconds(_ditherStep);
            }
        }

        /// <summary>0 = pantalla visible, 1 = negro del todo.</summary>
        private void SetCover(float amount)
        {
            if (_transition == null) return;

            if (_ditherFrames != null && _ditherFrames.Length > 1)
            {
                int frame = Mathf.Clamp(Mathf.RoundToInt(amount * (_ditherFrames.Length - 1)), 0, _ditherFrames.Length - 1);
                _transition.sprite = _ditherFrames[frame];
                _transition.color = Color.white;
                _transition.enabled = amount > 0f;
            }
            else
            {
                Color c = _transition.color;
                c.a = amount;
                _transition.color = c;
                _transition.enabled = amount > 0f;
            }
        }

        private static bool AdvancePressed() =>
            Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0) || SafeButton("Submit");

        /// <summary>Botón del Input Manager sin error si no existe.</summary>
        private static bool SafeButton(string name)
        {
            try { return Input.GetButtonDown(name); }
            catch (ArgumentException) { return false; }
        }

        // ------------------------------------------------------------------ texto por defecto

        // Colores de la paleta (guía de UI): sangre3 para lo de sangre, esencia4 para las Esencias.
        private const string Blood = "<color=#c3243a>";
        private const string Essence = "<color=#e0b0f0>";
        private const string End = "</color>";

        /// <summary>La historia (coherente con el High Concept). Se puede cambiar en el Inspector.</summary>
        public static Page[] DefaultPages() => new[]
        {
            new Page
            {
                text = "Hace siglos, el reino de Velmora vivía bajo la luz de la " + Blood + "Sangre" + End + ":\n" +
                       "un cristal vivo que brotaba en lo más hondo de su Ciudadela.\n" +
                       "Curaba a los enfermos. Daba fuerza a los soldados.\nY el reino prosperó.",
            },
            new Page
            {
                text = "Pero el Rey temía a la muerte.\n" +
                       "Una noche bajó a las raíces de la Ciudadela y bebió de la Sangre\nhasta saciarse.\n" +
                       "Ganó la vida eterna... y perdió el alma.",
            },
            new Page
            {
                text = "Su maldición se extendió por cada piedra del reino.\n" +
                       "Los guardias se volvieron Mirones que nunca duermen.\n" +
                       "Los sabios, magos que arden por dentro.\n" +
                       "Los caballeros, Centinelas sin voluntad.",
            },
            new Page
            {
                text = "Tú eras el último caballero de la guardia real.\n" +
                       "Fuiste el único que se atrevió a alzar la espada contra él.\n" +
                       "Y caíste.",
            },
            new Page
            {
                text = "Pero el " + Blood + "Rey Maldito" + End + " no te dejó morir.\n" +
                       "Te condenó a su misma maldición: despertar una y otra vez\n" +
                       "en el Santuario de Resurrección, para siempre a su servicio.",
            },
            new Page
            {
                text = "Él no sabía que la maldición también sería tu arma.\n" +
                       "La corrupción que te ata se alimenta de cada golpe que das.\n" +
                       "Los " + Blood + "Cristales de Sangre" + End + " de los corrompidos te sostienen en la Ciudadela.\n" +
                       "Las " + Essence + "Esencias de los Caídos" + End + " te hacen más fuerte tras cada muerte.",
            },
            new Page
            {
                text = "Cruza la Ciudadela. Derrota a sus guardianes.\n" +
                       "Llega al trono del Rey Maldito.\n" +
                       "Mientras él viva, el ciclo no terminará.\n\nRompe la maldición.",
            },
            new Page { text = "BLOOD AND ESSENCE", isTitle = true },
        };
    }
}
