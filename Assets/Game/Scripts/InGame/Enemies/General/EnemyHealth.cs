using Game.Audio;
using UnityEngine;

/// <summary>Un enemigo que puede cubrirse (el Centinela con su escudo): si devuelve true, el golpe no hace daño.</summary>
public interface IBloqueaGolpes
{
    /// <param name="direccionGolpe">Hacia dónde empuja el golpe (del atacante hacia el enemigo).</param>
    bool BloqueaGolpe(Vector2 direccionGolpe);
}

/// <summary>
/// Vida de un enemigo (la espada del jugador llama TakeDamage).
/// Al recibir daño: animación "dano", empuje y la IA queda en pausa durante hurtStunTime para que el empuje se note.
/// Al morir: se para la IA y el daño por contacto, se reproduce "dano", se desvanece y se destruye.
/// </summary>
public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 3;

    [Tooltip("Segundos que la IA queda en pausa tras recibir un golpe (deja actuar el empuje).")]
    [SerializeField] private float hurtStunTime = 0.3f;
    [Tooltip("Segundos de la animación de muerte (desvanecido) antes de destruir al enemigo.")]
    [SerializeField] private float deathDuration = 0.45f;

    private int currentHealth;
    private Rigidbody2D rb;
    private Animator animator;
    private MonoBehaviour[] behaviours;
    private float stunTimer;
    private float deathTimer;
    private SpriteRenderer[] renderers;

    public bool IsDead { get; private set; }

    /// <summary>Se lanza una vez al morir por daño (EnemyLoot lo usa para soltar Cristales).</summary>
    public event System.Action Died;
    public bool IsStunned => stunTimer > 0f;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    private void Awake()
    {
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        // IA del enemigo (PatrolEnemy, HearingEnemy, EnemyMeleeAttack, EnemyJump...): todo lo del mismo objeto menos esto.
        var all = GetComponents<MonoBehaviour>();
        var list = new System.Collections.Generic.List<MonoBehaviour>();
        foreach (var b in all)
            if (b != this && !(b is EnemyDamage)) list.Add(b);
        behaviours = list.ToArray();
    }

    public void TakeDamage(int damage, Vector2 knockbackDirection, float knockbackForce)
    {
        if (IsDead) return;

        // Cubierto con el escudo y golpeado de frente: no hace daño.
        var escudo = GetComponent<IBloqueaGolpes>();
        if (escudo != null && escudo.BloqueaGolpe(knockbackDirection)) { Sonido.Efecto(Sonido.Sfx.Bloqueo); return; }

        currentHealth -= damage;
        if (currentHealth <= 0) Sonido.DeEnemigo(gameObject, "muerte", Sonido.Sfx.MuerteEnemigo);
        else Sonido.DeEnemigo(gameObject, "golpe", Sonido.Sfx.GolpeEnemigo);
        Game.UI.Pantallas.Numero(Cabeza(), damage, Game.UI.Pantallas.TipoNumero.Dano);

        var attack = GetComponent<EnemyMeleeAttack>();
        if (attack != null) attack.Cancel();

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.AddForce(knockbackDirection.normalized * knockbackForce, ForceMode2D.Impulse);
        }

        if (animator != null) animator.SetTrigger("dano");

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        stunTimer = hurtStunTime;
        SetBehaviours(false);

        // La IA reacciona al golpe aunque no hubiera visto al jugador (se gira y va a por él).
        SendMessage("AlRecibirGolpe", SendMessageOptions.DontRequireReceiver);
    }

    /// <summary>
    /// Daño sin empuje ni aturdimiento (quemadura del Aceite de fuego). Hace parpadear al enemigo en rojo.
    /// </summary>
    public void TakeDotDamage(int damage)
    {
        if (IsDead || damage <= 0) return;
        currentHealth -= damage;
        Game.UI.Pantallas.Numero(Cabeza(), damage, Game.UI.Pantallas.TipoNumero.Dano);
        if (currentHealth <= 0)
        {
            Die();
            return;
        }
        dotFlashTimer = 0.12f;
    }

    private float dotFlashTimer;

    // Encima de la cabeza (para el número de daño).
    private Vector3 Cabeza()
    {
        var col = GetComponent<Collider2D>();
        return col != null ? new Vector3(col.bounds.center.x, col.bounds.max.y, 0f) : transform.position;
    }

    private void LateUpdate()
    {
        if (IsDead || dotFlashTimer <= 0f) return;
        dotFlashTimer -= Time.deltaTime;
        if (renderers == null) renderers = GetComponentsInChildren<SpriteRenderer>();
        Color tint = dotFlashTimer > 0f ? new Color(1f, 0.55f, 0.35f, 1f) : Color.white;
        foreach (SpriteRenderer r in renderers)
            if (r != null) r.color = new Color(tint.r, tint.g, tint.b, r.color.a);
    }

    private void Update()
    {
        if (IsDead)
        {
            deathTimer -= Time.deltaTime;
            float a = Mathf.Clamp01(deathTimer / deathDuration);
            if (renderers != null)
                foreach (var r in renderers)
                    if (r != null) { var c = r.color; c.a = a; r.color = c; }
            if (deathTimer <= 0f) Destroy(gameObject);
            return;
        }

        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            if (stunTimer <= 0f) SetBehaviours(true);
        }
    }

    private readonly System.Collections.Generic.List<MonoBehaviour> paused = new System.Collections.Generic.List<MonoBehaviour>();

    // Solo se vuelven a activar los que esta clase apagó.
    private void SetBehaviours(bool enabledValue)
    {
        if (behaviours == null) return;
        if (!enabledValue)
        {
            foreach (var b in behaviours)
                if (b != null && b.enabled) { b.enabled = false; paused.Add(b); }
        }
        else
        {
            foreach (var b in paused)
                if (b != null) b.enabled = true;
            paused.Clear();
        }
    }

    private void Die()
    {
        IsDead = true;
        SetBehaviours(false);

        var contact = GetComponent<EnemyDamage>();
        if (contact != null) contact.enabled = false;

        // Que no siga empujando ni dañando al jugador mientras se desvanece.
        foreach (var col in GetComponentsInChildren<Collider2D>())
            if (col.attachedRigidbody == rb) col.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        Died?.Invoke();

        renderers = GetComponentsInChildren<SpriteRenderer>();
        deathTimer = deathDuration;
        if (deathDuration <= 0f) Destroy(gameObject);
    }
}
