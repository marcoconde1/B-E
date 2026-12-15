using System;
using System.Collections.Generic;
using _Scripts.Player;
using Game.Combat;
using Game.Progress;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// HUD del jugador (guía de UI, lienzo de 480 × 270):
    ///   - Barras de Vida y Corrupción: 1 px por punto, así crecen al comprar Vitalidad o Corrupción.
    ///     Marco = máximo + 4. La estela de daño va detrás y baja con 0,4 s de retraso.
    ///   - 3 huecos de pociones (el elegido con hud_hueco_activo). Q cambia, R toma.
    ///   - 2 huecos de habilidades (Z y V) con la recarga encima (alfa 0,65, de arriba abajo).
    ///   - Arma y armadura con su durabilidad debajo (roja con un 30 % de hits o menos).
    /// Lo construye el menú Blood and Essence > Combate (prefab HudJugador).
    /// </summary>
    public class PlayerHud : MonoBehaviour
    {
        [Serializable]
        public class Bar
        {
            public RectTransform frame;
            public RectTransform fill;
            public RectTransform trail;
        }

        [Serializable]
        public class Slot
        {
            public Image frame;
            public Image icon;
            [Tooltip("Solo habilidades: sombra de recarga (Filled Vertical).")]
            public Image cooldown;
            [Tooltip("Solo arma y armadura: barra de durabilidad.")]
            public RectTransform durabilityFill;
            public float durabilityWidth = 16f;
        }

        [Header("Barras")]
        [SerializeField] private Bar _health;
        [SerializeField] private Bar _corruption;
        [SerializeField] private float _trailDelay = 0.4f;
        [SerializeField] private float _trailSpeed = 90f;

        [Header("Estados")]
        [SerializeField] private GameObject _shieldIcon;
        [SerializeField] private GameObject _fireOilIcon;
        [SerializeField] private GameObject _drainIcon;

        [Header("Huecos")]
        [SerializeField] private Slot[] _potions = new Slot[3];
        [SerializeField] private Slot[] _abilities = new Slot[2];
        [SerializeField] private Slot _weapon;
        [SerializeField] private Slot _armor;

        [Header("Sprites de los huecos")]
        [SerializeField] private Sprite _slotNormal;
        [SerializeField] private Sprite _slotActive;
        [SerializeField] private Sprite _slotEmpty;

        [Header("Hub")]
        [Tooltip("Solo el inventario (pociones, habilidades, arma y armadura): sin vida, corrupción ni efectos.")]
        [SerializeField] private bool _soloInventario;
        private static readonly string[] NoInventario =
        {
            "MarcoVida", "RellenoVida", "EstelaVida", "IconoVida", "VidaNumero",
            "MarcoCorrupcion", "RellenoCorrupcion", "EstelaCorrupcion", "IconoCorrupcion", "EsenciaNumero",
            "Escudo", "AceiteFuego", "Drenar",
        };
        private bool _ocultado;

        [Header("Iconos (catálogos)")]
        [SerializeField] private MerchantCatalog _merchantCatalog;
        [SerializeField] private ShopCatalog _shopCatalog;

        private static readonly Color Broken = new Color32(0xe2, 0x41, 0x4f, 0xff); // guía de UI: #e2414f
        private static readonly Color Dimmed = new Color(1f, 1f, 1f, 0.35f);

        private PlayerHealth _player;
        private float _trailValue = -1f;
        private float _trailTimer;
        private int _lastHealth = -1;
        private readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>();

        private static PlayerHud _activo;

        /// <summary>Icono de un objeto (arma, armadura, poción, habilidad) según los catálogos del HUD.</summary>
        public static Sprite Icono(string id) =>
            _activo != null ? _activo.MerchantIcon(id) ?? _activo.ShopIcon(id) : null;

        private void OnEnable()
        {
            _activo = this;
            if (_soloInventario) OcultarNoInventario();
            Controles.Cambiado += ActualizarTeclas;
            Controles.DispositivoCambiado += ActualizarTeclas;
            ActualizarTeclas();
        }

        private void OnDisable()
        {
            if (_activo == this) _activo = null;
            Controles.Cambiado -= ActualizarTeclas;
            Controles.DispositivoCambiado -= ActualizarTeclas;
        }

        /// <summary>Las teclas que se ven en el HUD siguen a Opciones → Controles (y al mando si se juega con él).</summary>
        private void ActualizarTeclas()
        {
            LetraDe("Tecla_Habilidad1", Controles.Accion.Habilidad1);
            LetraDe("Tecla_Habilidad2", Controles.Accion.Habilidad2);
            LetraDe("Tecla_CambiarArma", Controles.Accion.CambiarArma);
            TMP_Text pociones = Find<TMP_Text>(transform, "Teclas_Pociones");
            if (pociones != null)
            {
                string txt = $"{Controles.Texto(Controles.Accion.ElegirPocion)} CAMBIA  " +
                             $"{Controles.Texto(Controles.Accion.UsarPocion)} USA";
                pociones.text = txt;
                pociones.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(pociones.GetPreferredValues(txt).x) + 2,
                                                               pociones.rectTransform.sizeDelta.y);
            }
        }

        private void LetraDe(string tecla, Controles.Accion accion)
        {
            Transform t = transform.Find(tecla) ?? Find<RectTransform>(transform, tecla);
            if (t == null) return;
            TMP_Text letra = Find<TMP_Text>(t, "Letra");
            Image cara = t.GetComponent<Image>();
            if (letra == null || cara == null || cara.sprite == null) return;

            // Con el mando: la tecla dibujada del botón (LB, RB, flecha...), que crece hacia la izquierda.
            ArtePantallas arte = Resources.Load<ArtePantallas>("ArtePantallas");
            var r = (RectTransform)t;
            float derecha = r.anchoredPosition.x + r.sizeDelta.x;
            Sprite sprite = Controles.UsandoMando ? TeclasMando.Sprite(Controles.BotonCorto(Controles.Boton(accion)))
                                                  : arte != null && arte.tecla != null ? arte.tecla : cara.sprite;
            cara.sprite = sprite;
            r.sizeDelta = new Vector2(sprite.rect.width, r.sizeDelta.y);
            r.anchoredPosition = new Vector2(derecha - sprite.rect.width, r.anchoredPosition.y);
            letra.enabled = !Controles.UsandoMando;
            if (Controles.UsandoMando) return;

            string txt = LetraCorta(Controles.Tecla(accion));
            letra.text = txt;
            float ancho = Mathf.Ceil(letra.GetPreferredValues(txt).x);
            letra.rectTransform.sizeDelta = new Vector2(ancho + 2, letra.rectTransform.sizeDelta.y);
            letra.rectTransform.anchoredPosition = new Vector2(Mathf.Round((cara.sprite.rect.width - ancho) * 0.5f),
                                                               letra.rectTransform.anchoredPosition.y);
        }

        // Una letra cabe en la tecla del HUD: la de la tecla, o la inicial de su nombre (ESPACIO → E).
        private static string LetraCorta(KeyCode k)
        {
            string txt = Controles.TextoTecla(k);
            return txt.Length > 1 ? txt.Substring(0, 1) : txt;
        }

        private void Update()
        {
            if (!_colocado) ColocarComoMaqueta();
            // En el Hub el jugador no lleva PlayerHealth (va en las escenas de las zonas): el inventario no lo necesita.
            if (_soloInventario)
            {
                if (!_ocultado) OcultarNoInventario();
                UpdatePotions();
                UpdateAbilities();
                UpdateEquipment();
                return;
            }
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerHealth>();
                if (_player == null) return;
            }

            UpdateHealth();
            UpdateVineta();
            UpdateBossBar();
            UpdateCorruption();
            UpdateStates();
            UpdatePotions();
            UpdateAbilities();
            UpdateEquipment();
        }

        private void OcultarNoInventario()
        {
            _ocultado = true;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(NoInventario, t.name) >= 0) t.gameObject.SetActive(false);
            if (_vineta != null) _vineta.gameObject.SetActive(false);
            // En el Hub tampoco se enseñan las Esencias (contador de HudMonedas).
            foreach (CurrencyHud c in FindObjectsByType<CurrencyHud>(FindObjectsInactive.Exclude))
                c.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ barras

        private void UpdateHealth()
        {
            int current = _player.CurrentHealth;
            int max = _player.MaxHealth;
            SetBar(_health, current, max);
            NumeroJunto(_vidaTexto, _health, current, max);

            if (_trailValue < 0f || current > _trailValue) _trailValue = current;
            if (_lastHealth >= 0 && current < _lastHealth) _trailTimer = _trailDelay;
            _lastHealth = current;

            float dt = Time.unscaledDeltaTime;
            if (_trailTimer > 0f) _trailTimer -= dt;
            else _trailValue = Mathf.MoveTowards(_trailValue, current, _trailSpeed * dt);

            if (_health.trail != null)
                _health.trail.sizeDelta = new Vector2(Mathf.Round(_trailValue), _health.trail.sizeDelta.y);
        }

        private void UpdateCorruption()
        {
            PlayerCorruption corruption = PlayerCorruption.Instance;
            int current = corruption != null ? corruption.Current : 0;
            int max = corruption != null ? corruption.Max : PlayerProgress.MaxCorruption;
            SetBar(_corruption, current, max);
            NumeroJunto(_esenciaTexto, _corruption, current, max);
        }

        /// <summary>"actual/máximo" a la derecha de la barra (se mueve con ella cuando crece el máximo).</summary>
        private static void NumeroJunto(TMP_Text texto, Bar barra, int current, int max)
        {
            if (texto == null || barra.frame == null) return;
            string txt = $"{Mathf.Max(0, current)}/{max}";
            if (texto.text != txt)
            {
                texto.text = txt;
                texto.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(texto.GetPreferredValues(txt).x) + 2, 9);
            }
            texto.rectTransform.anchoredPosition = new Vector2(
                barra.frame.anchoredPosition.x + barra.frame.sizeDelta.x + 3, texto.rectTransform.anchoredPosition.y);
        }

        private static void SetBar(Bar bar, int current, int max)
        {
            if (bar == null) return;
            if (bar.frame != null) bar.frame.sizeDelta = new Vector2(max + 4, bar.frame.sizeDelta.y);
            if (bar.fill != null) bar.fill.sizeDelta = new Vector2(Mathf.Clamp(current, 0, max), bar.fill.sizeDelta.y);
        }

        private void UpdateStates()
        {
            SetActive(_shieldIcon, _player.HasShield);
            SetActive(_fireOilIcon, PlayerPotions.FireOilActive);
            SetActive(_drainIcon, PlayerAbilities.Instance != null && PlayerAbilities.Instance.DrainReady);
        }

        // ------------------------------------------------------------------ huecos

        private void UpdatePotions()
        {
            List<string> slots = RunState.PotionSlots();
            int selected = PlayerPotions.Instance != null ? PlayerPotions.Instance.Selected : 0;

            for (int i = 0; i < _potions.Length; i++)
            {
                Slot slot = _potions[i];
                if (slot == null) continue;
                bool has = i < slots.Count;
                if (slot.frame != null)
                    slot.frame.sprite = !has ? (_slotEmpty != null ? _slotEmpty : _slotNormal)
                        : i == selected ? (_slotActive != null ? _slotActive : _slotNormal) : _slotNormal;
                SetIcon(slot.icon, has ? MerchantIcon(slots[i]) : null);
            }
        }

        private void UpdateAbilities()
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            for (int i = 0; i < _abilities.Length; i++)
            {
                Slot slot = _abilities[i];
                if (slot == null) continue;

                string id = PlayerAbilities.Equipped(i);
                Sprite icon = string.IsNullOrEmpty(id) ? null : ShopIcon(id);
                SetIcon(slot.icon, icon);
                if (slot.icon != null && icon != null)
                    slot.icon.color = abilities != null && abilities.CanAfford(id) ? Color.white : Dimmed;

                if (slot.cooldown != null)
                {
                    float fraction = abilities != null ? abilities.CooldownFraction(id) : 0f;
                    slot.cooldown.enabled = fraction > 0f;
                    slot.cooldown.fillAmount = fraction;
                }
            }
        }

        private Slot _weapon2;
        private TMP_Text _vidaTexto;
        private TMP_Text _esenciaTexto;

        private void UpdateEquipment()
        {
            if (_weapon2 == null) CreateSecondWeaponSlot();

            // Hueco 1 y 2 de armas: el de la mano con el marco activo; el otro, atenuado.
            Slot[] weapons = { _weapon, _weapon2 };
            for (int i = 0; i < weapons.Length; i++)
            {
                Slot slot = weapons[i];
                if (slot == null) continue;
                string id = RunState.WeaponIdAt(i);
                bool active = i == RunState.ActiveWeaponSlot;
                UpdateEquipmentSlot(slot, id, RunState.WeaponHitsAt(i), RunState.WeaponMaxHitsAt(i));
                if (slot.frame != null)
                {
                    Sprite frame = id == null ? _slotEmpty : active ? _slotActive : _slotNormal;
                    if (frame != null) slot.frame.sprite = frame;
                }
                if (slot.icon != null) slot.icon.color = active ? Color.white : Dimmed;
                // Hueco vacío: sin barra de durabilidad.
                if (slot.durabilityFill != null)
                {
                    SetActive(slot.durabilityFill.gameObject, id != null);
                    Transform marco = slot.durabilityFill.parent != null ? slot.durabilityFill.parent.Find("DurabilidadMarco") : null;
                    if (marco != null) SetActive(marco.gameObject, id != null);
                }
            }
            UpdateEquipmentSlot(_armor, RunState.ArmorId, RunState.ArmorHits, RunState.ArmorMaxHits);
        }

        /// <summary>Segundo hueco de arma (se llevan dos, F cambia): copia del hueco "Arma" justo a su derecha.</summary>
        private void CreateSecondWeaponSlot()
        {
            if (_weapon == null || _weapon.frame == null) return;
            RectTransform root = _weapon.frame.rectTransform.parent as RectTransform;
            if (root == null || root.parent == null) return;
            const float step = 22f; // lo mismo que de un hueco al siguiente

            RectTransform copy = Instantiate(root, root.parent);
            copy.name = "Arma2";
            copy.anchoredPosition = root.anchoredPosition + new Vector2(step, 0f);
            _weapon2 = new Slot
            {
                frame = Find<Image>(copy, _weapon.frame.name),
                icon = _weapon.icon != null ? Find<Image>(copy, _weapon.icon.name) : null,
                durabilityFill = _weapon.durabilityFill != null ? Find<RectTransform>(copy, _weapon.durabilityFill.name) : null,
                durabilityWidth = _weapon.durabilityWidth,
            };

        }

        // ------------------------------------------------------------------ colocación (hud_maqueta_480x270)

        private bool _colocado;

        /// <summary>
        /// Coloca el HUD como la maqueta (px desde arriba a la izquierda del lienzo de 480 × 270):
        /// barras arriba a la izquierda; pociones 1, 2, 3 abajo a la izquierda; abajo a la derecha las dos armas y la
        /// armadura (durabilidad de 20 px debajo) y las habilidades con su tecla en la esquina.
        /// </summary>
        private void ColocarComoMaqueta()
        {
            _colocado = true;
            RectTransform pantalla = _health != null && _health.frame != null ? _health.frame.parent as RectTransform : null;
            if (pantalla == null) return;
            if (_weapon2 == null) CreateSecondWeaponSlot();

            Poner(pantalla, "IconoVida", 5, 5);
            Poner(pantalla, "MarcoVida", 15, 5);
            Poner(pantalla, "RellenoVida", 17, 7);
            Poner(pantalla, "EstelaVida", 17, 7);
            Poner(pantalla, "IconoCorrupcion", 5, 15);
            Poner(pantalla, "MarcoCorrupcion", 15, 15);
            Poner(pantalla, "RellenoCorrupcion", 17, 17);
            // Estados (escudo, aceite, drenar) debajo de las monedas.
            Poner(pantalla, "Escudo", 6, 37);
            Poner(pantalla, "AceiteFuego", 24, 37);
            Poner(pantalla, "Drenar", 42, 37);

            // Los textos de teclas antiguos se quitan: ahora van los números y las teclas sobre los huecos.
            TMP_Text modelo = null;
            foreach (string viejo in new[] { "Teclas_Pociones", "Tecla_Z", "Tecla_V", "Teclas_Armas" })
            {
                Transform t = pantalla.Find(viejo);
                if (t == null) continue;
                if (modelo == null) modelo = t.GetComponent<TMP_Text>();
                t.gameObject.SetActive(false);
            }

            // Vida en número, a la derecha de la barra (se mueve con ella al subir la vida máxima).
            _vidaTexto = Texto(pantalla, modelo, "VidaNumero", "", 15, 6, UiColors.Bone);
            // Esencia (barra de corrupción) igual, a la derecha de su barra.
            _esenciaTexto = Texto(pantalla, modelo, "EsenciaNumero", "", 15, 16, UiColors.Bone);

            for (int i = 0; i < 3; i++)
            {
                float x = 6 + i * 22;
                Poner(pantalla, $"Pocion{i + 1}", x, 244);
                Texto(pantalla, modelo, $"Numero{i + 1}", (i + 1).ToString(), x + 2, 238, UiColors.Bone);
            }

            float[] armas = { 364, 386 };
            Slot[] huecos = { _weapon, _weapon2 };
            for (int i = 0; i < 2; i++)
            {
                if (huecos[i] == null || huecos[i].frame == null) continue;
                RectTransform raiz = huecos[i].frame.rectTransform.parent as RectTransform;
                raiz.anchoredPosition = new Vector2(armas[i], -240);
                Durabilidad(huecos[i]);
            }
            if (_armor != null && _armor.frame != null)
            {
                ((RectTransform)_armor.frame.rectTransform.parent).anchoredPosition = new Vector2(408, -240);
                Durabilidad(_armor);
            }

            Poner(pantalla, "Habilidad1", 432, 244);
            Poner(pantalla, "Habilidad2", 454, 244);

            // Teclas: en la esquina de arriba a la derecha de cada hueco, encima de todo.
            PlayerAbilities habilidades = PlayerAbilities.Instance != null ? PlayerAbilities.Instance : FindAnyObjectByType<PlayerAbilities>();
            _Scripts.Player.PlayerAttack ataque = FindAnyObjectByType<_Scripts.Player.PlayerAttack>();
            Tecla(pantalla, modelo, "Tecla_Habilidad1", habilidades != null ? habilidades.SlotOneKey : KeyCode.Z, 443, 237);
            Tecla(pantalla, modelo, "Tecla_Habilidad2", habilidades != null ? habilidades.SlotTwoKey : KeyCode.V, 465, 237);
            Tecla(pantalla, modelo, "Tecla_CambiarArma", ataque != null ? ataque.SwapKey : KeyCode.F, 397, 233);
            ActualizarTeclas();

            CrearVineta(pantalla);
            CrearBarraJefe(pantalla);
        }

        // ------------------------------------------------------------------ viñeta de vida baja (maqueta_vineta_vida)

        [Header("Viñeta de vida baja")]
        [Tooltip("Sale con la vida en este porcentaje o menos.")]
        [SerializeField, Range(0f, 1f)] private float _vinetaUmbral = 0.3f;
        [Tooltip("Latidos por segundo de la viñeta.")]
        [SerializeField] private float _vinetaLatido = 1.6f;

        private Image _vineta;
        private float _vinetaAlfa;

        // Detrás de todo el HUD, a pantalla completa (y un poco más si la ventana no es 16:9).
        private void CrearVineta(RectTransform pantalla)
        {
            ArtePantallas arte = Resources.Load<ArtePantallas>("ArtePantallas");
            if (arte == null || arte.vineta == null) return;
            var go = new GameObject("VinetaVida", typeof(RectTransform));
            go.layer = pantalla.gameObject.layer;
            var r = (RectTransform)go.transform;
            r.SetParent(pantalla, false);
            r.SetAsFirstSibling();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            _vineta = go.AddComponent<Image>();
            _vineta.sprite = arte.vineta;
            _vineta.raycastTarget = false;
            _vineta.color = new Color(1f, 1f, 1f, 0f);
        }

        // Con poca vida late (más fuerte cuanto menos vida queda); entra y sale con suavidad.
        private void UpdateVineta()
        {
            if (_vineta == null) return;
            float fraccion = _player.MaxHealth > 0 ? _player.CurrentHealth / (float)_player.MaxHealth : 1f;
            float objetivo = 0f;
            if (_player.CurrentHealth > 0 && fraccion <= _vinetaUmbral)
            {
                float peligro = 1f - fraccion / Mathf.Max(0.01f, _vinetaUmbral);          // 0 en el umbral, 1 casi muerto
                float latido = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * _vinetaLatido * Mathf.PI * 2f);
                objetivo = Mathf.Lerp(0.55f, 0.9f, peligro) + 0.15f * latido;
            }
            _vinetaAlfa = Mathf.MoveTowards(_vinetaAlfa, Mathf.Clamp01(objetivo), Time.unscaledDeltaTime * 3f);
            _vineta.color = new Color(1f, 1f, 1f, _vinetaAlfa);
            _vineta.enabled = _vinetaAlfa > 0.001f;
        }

        // ------------------------------------------------------------------ barra del jefe (hud_maqueta_jefe)

        // Marco de 218 × 13 en (130, 252) con el relleno de 200 × 5 en (+9, +4); el nombre encima, centrado (y = 243).
        private const float JefeX = 130f, JefeY = 252f, JefeAncho = 218f, JefeRellenoMax = 200f;

        private RectTransform _jefeRaiz, _jefeRelleno, _jefeEstela;
        private TMP_Text _jefeNombre;
        private BossBase _jefe;
        private float _jefeEstelaValor = -1f, _jefeEstelaEspera, _jefeVidaAntes = -1f, _jefeAlfa;
        private CanvasGroup _jefeGrupo;

        private void CrearBarraJefe(RectTransform pantalla)
        {
            ArtePantallas arte = Resources.Load<ArtePantallas>("ArtePantallas");
            if (arte == null || arte.jefeMarco == null) return;

            _jefeRaiz = Rect(pantalla, "BarraJefe", 0, 0, 480, 270);
            _jefeGrupo = _jefeRaiz.gameObject.AddComponent<CanvasGroup>();
            _jefeGrupo.alpha = 0f;
            _jefeGrupo.blocksRaycasts = _jefeGrupo.interactable = false;

            Image marco = Rect(_jefeRaiz, "Marco", JefeX, JefeY, JefeAncho, 13).gameObject.AddComponent<Image>();
            marco.sprite = arte.jefeMarco;
            marco.type = Image.Type.Sliced;
            marco.raycastTarget = false;

            _jefeEstela = Rect(_jefeRaiz, "Estela", JefeX + 9, JefeY + 4, JefeRellenoMax, 5);
            Image estela = _jefeEstela.gameObject.AddComponent<Image>();
            estela.sprite = arte.estela;
            estela.raycastTarget = false;
            if (arte.estela == null) estela.color = UiColors.Bone;

            _jefeRelleno = Rect(_jefeRaiz, "Relleno", JefeX + 9, JefeY + 4, JefeRellenoMax, 5);
            Image relleno = _jefeRelleno.gameObject.AddComponent<Image>();
            relleno.sprite = arte.jefeRelleno;
            relleno.raycastTarget = false;

            RectTransform nombre = Rect(_jefeRaiz, "Nombre", JefeX, 243 - 2, JefeAncho, 11);
            var tmp = nombre.gameObject.AddComponent<TextMeshProUGUI>();
            if (arte.fuenteTitulo != null) tmp.font = arte.fuenteTitulo;
            tmp.fontSize = 11;
            tmp.fontStyle = FontStyles.UpperCase;
            tmp.color = UiColors.Bone;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.extraPadding = false;
            tmp.raycastTarget = false;
            _jefeNombre = tmp;
        }

        private void UpdateBossBar()
        {
            if (_jefeRaiz == null) return;
            BossBase jefe = BossBase.Actual;
            bool visible = jefe != null && jefe.Activo && !jefe.Muerto && jefe.isActiveAndEnabled;

            if (jefe != null && jefe != _jefe)
            {
                _jefe = jefe;
                _jefeEstelaValor = _jefeVidaAntes = -1f;
                // Nombre centrado en píxel entero (como los textos de Pantallas).
                string texto = jefe.Nombre;
                _jefeNombre.text = texto;
                float ancho = Mathf.Ceil(_jefeNombre.GetPreferredValues(texto.ToUpperInvariant()).x);
                RectTransform r = _jefeNombre.rectTransform;
                r.anchoredPosition = new Vector2(Mathf.Round(JefeX + (JefeAncho - ancho) * 0.5f), r.anchoredPosition.y);
                r.sizeDelta = new Vector2(ancho + 2f, r.sizeDelta.y);
            }

            if (_jefe != null)
            {
                float fraccion = _jefe.VidaMaxima > 0f ? Mathf.Clamp01(_jefe.Vida / _jefe.VidaMaxima) : 0f;
                float ancho = Mathf.Round(JefeRellenoMax * fraccion);
                _jefeRelleno.sizeDelta = new Vector2(ancho, 5f);

                // Estela de daño en hueso: espera 0,4 s y baja hasta la vida actual (como la de Vida).
                float dt = Time.unscaledDeltaTime;
                if (_jefeEstelaValor < 0f || ancho > _jefeEstelaValor) _jefeEstelaValor = ancho;
                if (_jefeVidaAntes >= 0f && ancho < _jefeVidaAntes) _jefeEstelaEspera = _trailDelay;
                _jefeVidaAntes = ancho;
                if (_jefeEstelaEspera > 0f) _jefeEstelaEspera -= dt;
                else _jefeEstelaValor = Mathf.MoveTowards(_jefeEstelaValor, ancho, _trailSpeed * dt);
                _jefeEstela.sizeDelta = new Vector2(Mathf.Round(_jefeEstelaValor), 5f);
            }

            _jefeAlfa = Mathf.MoveTowards(_jefeAlfa, visible ? 1f : 0f, Time.unscaledDeltaTime * (visible ? 4f : 1.5f));
            _jefeGrupo.alpha = _jefeAlfa;
        }

        private static RectTransform Rect(RectTransform padre, string nombre, float x, float y, float w, float h)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.layer = padre.gameObject.layer;
            var r = (RectTransform)go.transform;
            r.SetParent(padre, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        private static void Poner(RectTransform pantalla, string nombre, float x, float y)
        {
            if (pantalla.Find(nombre) is RectTransform r) r.anchoredPosition = new Vector2(x, -y);
        }

        // Durabilidad de 20 × 4 justo debajo del hueco, relleno de 18 × 2 dentro.
        private static void Durabilidad(Slot slot)
        {
            if (slot.durabilityFill == null) return;
            Transform raiz = slot.durabilityFill.parent;
            if (raiz.Find("DurabilidadMarco") is RectTransform marco)
            {
                marco.anchoredPosition = new Vector2(0, -21);
                marco.sizeDelta = new Vector2(20, 4);
                Image img = marco.GetComponent<Image>();
                if (img != null && img.sprite != null && img.sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            }
            slot.durabilityFill.anchoredPosition = new Vector2(1, -22);
            slot.durabilityFill.sizeDelta = new Vector2(18, 2);
            slot.durabilityWidth = 18f;
        }

        // Texto con la fuente pequeña: (x, y) es donde empiezan las mayúsculas (la fuente deja 2 px encima).
        private static TMP_Text Texto(RectTransform pantalla, TMP_Text modelo, string nombre, string texto,
            float x, float y, Color color)
        {
            if (modelo == null) return null;
            TMP_Text t = Instantiate(modelo, pantalla);
            t.name = nombre;
            t.gameObject.SetActive(true);
            t.text = texto;
            t.color = color;
            t.alignment = TextAlignmentOptions.TopLeft;
            RectTransform r = t.rectTransform;
            r.anchoredPosition = new Vector2(x, -(y - 2));
            r.sizeDelta = new Vector2(Mathf.Ceil(t.GetPreferredValues(texto).x) + 2, 9);
            return t;
        }

        // Tecla de la maqueta (hud_tecla, 9 × 10) con la letra en negro centrada en la cara.
        private static void Tecla(RectTransform pantalla, TMP_Text modelo, string nombre, KeyCode tecla, float x, float y)
        {
            ArtePantallas arte = Resources.Load<ArtePantallas>("ArtePantallas");
            Sprite sprite = arte != null ? arte.tecla : null;
            if (sprite == null || pantalla.Find(nombre) != null) return;

            var go = new GameObject(nombre, typeof(RectTransform));
            go.layer = pantalla.gameObject.layer;
            var r = (RectTransform)go.transform;
            r.SetParent(pantalla, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = sprite.rect.size;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;

            string letra = LetraCorta(tecla);
            TMP_Text t = Texto(r, modelo, "Letra", letra, 0, 1, new Color32(0x04, 0x02, 0x03, 0xff));
            if (t != null)
            {
                float ancho = Mathf.Ceil(t.GetPreferredValues(letra).x);
                t.rectTransform.anchoredPosition = new Vector2(Mathf.Round((sprite.rect.width - ancho) * 0.5f), t.rectTransform.anchoredPosition.y);
            }
        }

        private static T Find<T>(Transform root, string name) where T : Component
        {
            foreach (T c in root.GetComponentsInChildren<T>(true))
                if (c.name == name) return c;
            return null;
        }

        private void UpdateEquipmentSlot(Slot slot, string id, int hits, int maxHits)
        {
            if (slot == null) return;
            SetIcon(slot.icon, MerchantIcon(id) ?? ShopIcon(id));

            if (slot.durabilityFill == null) return;
            float fraction = maxHits > 0 ? Mathf.Clamp01(hits / (float)maxHits) : 0f;
            slot.durabilityFill.sizeDelta = new Vector2(Mathf.Round(slot.durabilityWidth * fraction), slot.durabilityFill.sizeDelta.y);
            Image image = slot.durabilityFill.GetComponent<Image>();
            if (image != null) image.color = fraction <= 0.3f ? Broken : Color.white;
        }

        // ------------------------------------------------------------------ utilidades

        private static void SetIcon(Image image, Sprite sprite)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        private Sprite MerchantIcon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_iconCache.TryGetValue("m_" + id, out Sprite cached)) return cached;
            MerchantItem item = _merchantCatalog != null ? _merchantCatalog.Find(id) : null;
            return _iconCache["m_" + id] = item != null ? item.icon : null;
        }

        private Sprite ShopIcon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_iconCache.TryGetValue("s_" + id, out Sprite cached)) return cached;
            ShopItem item = _shopCatalog != null ? _shopCatalog.Find(id) : null;
            return _iconCache["s_" + id] = item != null ? item.icon : null;
        }
    }
}
