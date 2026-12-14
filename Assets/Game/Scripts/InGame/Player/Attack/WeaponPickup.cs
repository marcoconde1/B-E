using System.Collections.Generic;
using Game.Progress;
using Game.UI;
using UnityEngine;
using _Scripts.Player;
using _Scripts.Player.Attack;

/// <summary>
/// Arma en el suelo. Se llevan hasta dos armas (F cambia entre ellas).
/// - Con un hueco libre, la comprada se recoge sola al pasar por encima.
/// - Con los dos llenos sale la "E": al pulsarla se cambia por la de la mano, que se queda en el suelo.
/// - Arma de escenario (weaponToEquip): va a un hueco libre del inventario o cambia la activa (y deja la otra aquí).
/// - Arma comprada al Mercader (SoltarCompra): se recoge sola al pasar por encima y pasa a ser el arma de la run
///   (sus golpes y su desgaste).
/// Mientras el jugador está encima de un arma, la E es para ella y no abre la tienda.
/// </summary>
public class WeaponPickup : MonoBehaviour
{
    [SerializeField] private WeaponType weaponToEquip = WeaponType.TwinDaggers;
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [SerializeField] private SpriteRenderer pickupSpriteRenderer;

    private PlayerAttack playerInRange;

    // Arma comprada al Mercader (vacío = arma de escenario).
    private string idCompra;
    private int golpesCompra;      // golpes máximos del arma
    private int hitsCompra = -1;   // golpes que le quedan (-1 = nueva); las que suelta el jugador guardan su desgaste
    private GameObject indicador;  // "E" para cambiarla
    private Vector3 sueloPos;      // donde se queda (el suelo)
    private float caida = -1f;     // segundos de la caída al soltarla (-1 = ya en el suelo)
    private const float DuracionCaida = 0.3f, AlturaCaida = 1.2f;

    // Armas con el jugador encima: tienen prioridad con la E (la tienda no se abre).
    private static readonly HashSet<WeaponPickup> Cercanas = new HashSet<WeaponPickup>();
    private static readonly List<WeaponPickup> Compradas = new List<WeaponPickup>();

    /// <summary>El jugador está encima de un arma del suelo (la E es para recogerla).</summary>
    public static bool JugadorEncima
    {
        get { Cercanas.RemoveWhere(p => p == null); return Cercanas.Count > 0; }
    }

    /// <summary>Ya hay en el suelo un arma comprada con este id, sin recoger.</summary>
    public static bool CompraEnSuelo(string id)
    {
        Compradas.RemoveAll(p => p == null);
        return Compradas.Exists(p => p.idCompra == id);
    }

    /// <summary>
    /// El Mercader suelta el arma comprada delante del jugador: cae y se queda de pie en el suelo, igual que la
    /// espada que hay en las zonas para recoger (mismo arte, orden de dibujo y zona de recogida).
    /// </summary>
    public static WeaponPickup SoltarCompra(string id, int golpes, Sprite sprite, int hitsRestantes = -1)
    {
        // Solo en juego: fuera de Play crearía el arma dentro de la escena abierta en el editor.
        if (!Application.isPlaying) return null;
        PlayerAttack jugador = FindAnyObjectByType<PlayerAttack>();
        Vector2 desde = jugador != null ? (Vector2)jugador.transform.position : Vector2.zero;
        float frente = jugador != null && jugador.transform.lossyScale.x < 0f ? -1f : 1f;
        desde += new Vector2(frente * PixelArt.Px(48f), PixelArt.Px(16f)); // un paso por delante: hay que ir a por ella

        Vector2 suelo = desde;
        RaycastHit2D hit = Physics2D.Raycast(desde, Vector2.down, 6f, LayerMask.GetMask("Ground"));
        if (hit.collider != null) suelo = hit.point;

        // Como la espada de las zonas: un objeto con su sprite de pie, apoyado en el suelo, y un trigger a su medida.
        var go = new GameObject("Arma_" + id);
        float base_ = sprite != null ? -sprite.bounds.min.y : 0f;  // la base del sprite toca el suelo
        Vector3 destino = new Vector3(suelo.x, suelo.y + base_, 0f);
        go.transform.position = destino + Vector3.up * AlturaCaida;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 3;

        var zona = go.AddComponent<CapsuleCollider2D>();
        zona.isTrigger = true;
        if (sprite != null)
        {
            zona.size = new Vector2(Mathf.Max(sprite.bounds.size.x, PixelArt.Px(12f)), sprite.bounds.size.y);
            zona.offset = sprite.bounds.center;
        }

        var p = go.AddComponent<WeaponPickup>();
        p.pickupSpriteRenderer = sr;
        p.idCompra = id;
        p.golpesCompra = golpes;
        p.hitsCompra = hitsRestantes;
        p.sueloPos = destino;
        p.caida = 0f;
        Compradas.Add(p);
        return p;
    }

    private void Awake()
    {
        if (pickupSpriteRenderer == null)
        {
            pickupSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
    }

    private void OnDisable() => Cercanas.Remove(this);

    private void Update()
    {
        // Caída al soltarla el Mercader (tiempo real: la tienda puede tener el juego en pausa).
        if (caida >= 0f)
        {
            caida += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(caida / DuracionCaida);
            Vector3 pos = sueloPos + Vector3.up * (AlturaCaida * (1f - t * t));
            pos.y = Mathf.Round(pos.y * PixelArt.PPU) / PixelArt.PPU; // a la rejilla de píxeles
            transform.position = t >= 1f ? sueloPos : pos;
            if (t >= 1f) caida = -1f;
        }

        if (playerInRange == null) return;
        if (PauseMenu.IsPaused || UiModal.BlocksInput) return; // con un menú abierto no se recoge

        // El arma comprada (cuando ya ha caído al suelo): sola si cabe; si lleva dos, con E (la cambia).
        if (idCompra != null)
        {
            if (caida >= 0f) return;
            bool cabe = RunState.HasFreeWeaponSlot || RunState.HasWeapon(idCompra) || !playerInRange.HasWeapon;
            if (cabe || Input.GetKeyDown(pickupKey)) RecogerCompra();
            return;
        }

        if (Input.GetKeyDown(pickupKey))
        {
            if (playerInRange.TryPickupWeapon(weaponToEquip, out WeaponConfig droppedWeapon))
            {
                if (droppedWeapon != null)
                {
                    weaponToEquip = droppedWeapon.weaponType;
                    Sprite suelo = droppedWeapon.weaponSprite != null ? droppedWeapon.weaponSprite : droppedWeapon.weaponIcon;
                    if (pickupSpriteRenderer != null && suelo != null)
                    {
                        pickupSpriteRenderer.sprite = suelo;
                    }
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }
    }

    // El arma comprada pasa a ser la de la run: PlayerAttack la pone en la mano en su hueco.
    private void RecogerCompra()
    {
        PlayerAttack jugador = playerInRange;
        var suelta = RunState.EquipWeapon(idCompra, golpesCompra, hitsCompra);
        if (!jugador.HasWeapon) jugador.EquipSword();
        Compradas.Remove(this);
        Cercanas.Remove(this);
        Destroy(gameObject);
        // La que llevaba en la mano se queda en el suelo, con su desgaste.
        if (suelta.id != null) SoltarCompra(suelta.id, suelta.maxHits, jugador.SpriteDeArma(suelta.id), suelta.hits);
    }

    // "E" encima del arma cuando hay que pulsarla: arma de escenario, o comprada con los dos huecos llenos.
    private void LateUpdate()
    {
        bool hayQuePulsar = playerInRange != null && caida < 0f && !(PauseMenu.IsPaused || UiModal.BlocksInput) &&
                            (idCompra == null ||
                             !(RunState.HasFreeWeaponSlot || RunState.HasWeapon(idCompra) || !playerInRange.HasWeapon));
        if (hayQuePulsar && indicador == null) indicador = CrearIndicador();
        if (indicador != null && indicador.activeSelf != hayQuePulsar) indicador.SetActive(hayQuePulsar);
    }

    private static Sprite _spriteE;

    private GameObject CrearIndicador()
    {
        // El mismo "E" que las tiendas y los cofres (indicador_interactuar).
        if (_spriteE == null)
            foreach (Sprite sp in Resources.FindObjectsOfTypeAll<Sprite>())
                if (sp.name.StartsWith("indicador_interactuar")) { _spriteE = sp; break; }
        if (_spriteE == null) return null;

        var go = new GameObject("Indicador_E");
        go.transform.SetParent(transform, false);
        float arriba = pickupSpriteRenderer != null && pickupSpriteRenderer.sprite != null
            ? pickupSpriteRenderer.sprite.bounds.max.y : PixelArt.Px(16f);
        go.transform.localPosition = new Vector3(0f, arriba + PixelArt.Px(4f) + _spriteE.bounds.extents.y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _spriteE;
        sr.sortingOrder = 30;
        go.AddComponent<IndicadorE>();
        return go;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerAttack playerAttack = other.GetComponentInParent<PlayerAttack>();
        if (playerAttack != null && playerInRange == null)
        {
            playerInRange = playerAttack;
            Cercanas.Add(this);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerAttack playerAttack = other.GetComponentInParent<PlayerAttack>();
        if (playerAttack != null && playerAttack == playerInRange)
        {
            playerInRange = null;
            Cercanas.Remove(this);
        }
    }
}
