using Game.Audio;
using System;
using System.Collections;
using System.Collections.Generic;
using _Scripts.Player;
using Game.Progress;
using Game.UI;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Las dos habilidades equipadas en los Altares (hueco I y hueco II). Todas gastan corrupción y tienen recarga.
    /// Teclas por defecto: Z = hueco I, V = hueco II (quedan junto a X = atacar y C = dash).
    ///
    /// | Habilidad              | Corrupción | Recarga | Efecto                                                   |
    /// | Disparo de corrupción  | 10         | 1 s     | Cristal que atraviesa enemigos, 15 de daño               |
    /// | Embestida sangrienta   | 15         | 3 s     | Dash de 4 casillas, 10 de daño, invulnerable al hacerlo  |
    /// | Estallido              | 25         | 6 s     | Onda alrededor: 20 de daño y empuja                      |
    /// | Drenar                 | 20         | 8 s     | El siguiente golpe de espada cura el 50 % de su daño     |
    /// | Lluvia de cristales    | 35         | 10 s    | 5 cristales caen delante, 12 de daño cada uno            |
    ///
    /// Va en el jugador (lo añade el menú Blood and Essence > Combate).
    /// </summary>
    public class PlayerAbilities : MonoBehaviour
    {
        public readonly struct AbilityInfo
        {
            public readonly int Cost;
            public readonly float Cooldown;

            public AbilityInfo(int cost, float cooldown)
            {
                Cost = cost;
                Cooldown = cooldown;
            }
        }

        public static readonly Dictionary<string, AbilityInfo> Abilities = new Dictionary<string, AbilityInfo>
        {
            { "disparo_corrupcion", new AbilityInfo(10, 1f) },
            { "embestida_sangrienta", new AbilityInfo(15, 3f) },
            { "estallido", new AbilityInfo(25, 6f) },
            { "drenar", new AbilityInfo(20, 8f) },
            { "lluvia_cristales", new AbilityInfo(35, 10f) },
        };

        [Header("Teclas")]
        [SerializeField] private KeyCode _slotOneKey = KeyCode.Z;
        [SerializeField] private KeyCode _slotTwoKey = KeyCode.V;

        [Header("Disparo de corrupción")]
        [SerializeField] private int _shotDamage = 15;
        [SerializeField] private float _shotSpeed = 9f;
        [SerializeField] private float _shotLifetime = 1.2f;
        [Tooltip("Sprite del cristal. Vacío = uno sencillo dibujado por código.")]
        [SerializeField] private Sprite _shotSprite;

        [Header("Embestida sangrienta")]
        [SerializeField] private int _dashDamage = 10;
        [Tooltip("4 casillas de 16 px = 2,4 unidades.")]
        [SerializeField] private float _dashDistance = 2.4f;
        [SerializeField] private float _dashDuration = 0.2f;
        [SerializeField] private float _dashKnockback = 6f;

        [Header("Estallido")]
        [SerializeField] private int _burstDamage = 20;
        [SerializeField] private float _burstRadius = 1.6f;
        [SerializeField] private float _burstKnockback = 12f;

        [Header("Drenar")]
        [Range(0f, 1f)] [SerializeField] private float _drainPercent = 0.5f;

        [Header("Lluvia de cristales")]
        [SerializeField] private int _rainDamage = 12;
        [SerializeField] private int _rainCount = 5;
        [Tooltip("Distancia delante del jugador del primer cristal y separación entre cristales.")]
        [SerializeField] private float _rainStart = 0.8f;
        [SerializeField] private float _rainSpacing = 0.6f;
        [SerializeField] private float _rainHeight = 3f;
        [SerializeField] private float _rainSpeed = 12f;
        [SerializeField] private float _rainStagger = 0.08f;
        [SerializeField] private Sprite _rainSprite;

        public static PlayerAbilities Instance { get; private set; }

        /// <summary>Se lanza al usar una habilidad (id).</summary>
        public event Action<string> Used;

        public KeyCode SlotOneKey => _slotOneKey;
        public KeyCode SlotTwoKey => _slotTwoKey;

        /// <summary>Drenar está preparado: el siguiente golpe de espada cura.</summary>
        public bool DrainReady { get; private set; }

        private readonly Dictionary<string, float> _cooldowns = new Dictionary<string, float>();
        private PlayerHealth _health;
        private PlayerMovement _movement;
        private Rigidbody2D _rigidbody;
        private Collider2D _collider;
        private bool _dashing;
        private Animator _animator;
        private SpriteRenderer _arma;
        private float _estelaTimer;
        private bool _armaTenida;

        private void Awake()
        {
            Instance = this;
            _health = GetComponent<PlayerHealth>();
            _movement = GetComponent<PlayerMovement>();
            _rigidbody = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _animator = GetComponent<Animator>();
        }

        // Pose del personaje al usar una habilidad ("cast" = lanzar, "lunge" = embestida). Si el Animator
        // no tiene el parámetro (no se ha ejecutado Jugador > Crear animaciones de habilidades) no hace nada.
        private void Pose(string trigger)
        {
            if (_animator == null) return;
            foreach (AnimatorControllerParameter p in _animator.parameters)
                if (p.name == trigger) { _animator.SetTrigger(trigger); return; }
        }

        private SpriteRenderer Arma
        {
            get
            {
                if (_arma == null)
                {
                    SwordHitbox hitbox = GetComponentInChildren<SwordHitbox>(true);
                    if (hitbox != null) _arma = hitbox.GetComponentInChildren<SpriteRenderer>(true);
                }
                return _arma;
            }
        }

        // Drenar preparado: el arma late en rojo y suelta gotas hasta que golpea.
        private void LateUpdate()
        {
            SpriteRenderer arma = Arma;
            if (arma == null) return;
            if (!DrainReady)
            {
                if (_armaTenida) { arma.color = Color.white; _armaTenida = false; }
                return;
            }
            _armaTenida = true;
            float pulso = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            arma.color = Color.Lerp(Color.white, CombatFx.Sangre, 0.35f + 0.4f * pulso);
            _estelaTimer -= Time.deltaTime;
            if (_estelaTimer <= 0f && arma.gameObject.activeInHierarchy)
            {
                _estelaTimer = 0.12f;
                CombatFx.Chispas(arma.bounds.center, CombatFx.Sangre, 1, 0.6f, Vector2.down, 60f, 0.4f);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ consulta (HUD)

        public static string Equipped(int slot) => PlayerProgress.GetEquipped(slot);

        /// <summary>Segundos de recarga que le quedan.</summary>
        public float CooldownLeft(string id) => id != null && _cooldowns.TryGetValue(id, out float t) ? Mathf.Max(0f, t) : 0f;

        /// <summary>Fracción de recarga que queda (1 = recién usada, 0 = lista).</summary>
        public float CooldownFraction(string id)
        {
            if (id == null || !Abilities.TryGetValue(id, out AbilityInfo info) || info.Cooldown <= 0f) return 0f;
            return Mathf.Clamp01(CooldownLeft(id) / info.Cooldown);
        }

        public bool CanAfford(string id) =>
            id != null && Abilities.TryGetValue(id, out AbilityInfo info) &&
            PlayerCorruption.Instance != null && PlayerCorruption.Instance.CanSpend(info.Cost);

        // ------------------------------------------------------------------ uso

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldowns.Count > 0)
            {
                var keys = new List<string>(_cooldowns.Keys);
                foreach (string key in keys) _cooldowns[key] = Mathf.Max(0f, _cooldowns[key] - dt);
            }

            if (PauseMenu.IsPaused || UiModal.BlocksInput || Time.timeScale <= 0f) return;
            if (_health != null && (_health.IsDead || _health.IsKnockedBack)) return;

            if (Input.GetKeyDown(_slotOneKey)) TryUse(Equipped(0));
            if (Input.GetKeyDown(_slotTwoKey)) TryUse(Equipped(1));
        }

        public bool TryUse(string id)
        {
            if (string.IsNullOrEmpty(id) || _dashing) return false;
            if (!Abilities.TryGetValue(id, out AbilityInfo info)) return false;
            if (CooldownLeft(id) > 0f) return false;
            if (id == "drenar" && DrainReady) return false;

            PlayerCorruption corruption = PlayerCorruption.Instance;
            if (corruption == null || !corruption.TrySpend(info.Cost)) return false;
            Sonido.Efecto(Sonido.Sfx.Habilidad);

            _cooldowns[id] = info.Cooldown;
            switch (id)
            {
                case "disparo_corrupcion": Shoot(); break;
                case "embestida_sangrienta": StartCoroutine(Dash()); break;
                case "estallido": Burst(); break;
                case "drenar":
                    DrainReady = true;
                    Pose("cast");
                    CombatFx.Subir(Center, CombatFx.Sangre, 10, 0.4f);
                    break;
                case "lluvia_cristales": StartCoroutine(Rain()); break;
            }
            Used?.Invoke(id);
            return true;
        }

        /// <summary>La espada hizo daño: si Drenar está preparado, cura el 50 % y se gasta.</summary>
        public void OnSwordDamage(int damage)
        {
            if (!DrainReady) return;
            DrainReady = false;
            if (_health != null) _health.Heal(Mathf.Max(1, Mathf.RoundToInt(damage * _drainPercent)));
            if (Arma != null && _armaTenida) { Arma.color = Color.white; _armaTenida = false; }
            CombatFx.Subir(Center, CombatFx.Vida, 10, 0.35f);
        }

        // ------------------------------------------------------------------ habilidades

        private float Facing => _movement != null ? _movement.Facing : Mathf.Sign(transform.localScale.x);

        private Vector2 Center => _collider != null ? (Vector2)_collider.bounds.center : (Vector2)transform.position;

        private void Shoot()
        {
            float dir = Facing;
            Pose("cast");
            Vector2 start = Center + new Vector2(dir * 0.4f, 0f);
            CombatFx.Chispas(start, CombatFx.Esencia, 6, 2.5f, new Vector2(dir, 0f), 70f, 0.2f);
            AbilityProjectile.Spawn(_shotSprite != null ? _shotSprite : PixelShapes.Shard, start,
                new Vector2(dir * _shotSpeed, 0f), _shotDamage, pierce: true, _shotLifetime);
        }

        private IEnumerator Dash()
        {
            _dashing = true;
            float dir = Facing;
            Pose("lunge");
            float estela = 0f;
            float speed = _dashDistance / Mathf.Max(0.01f, _dashDuration);
            var hit = new HashSet<Component>();

            if (_health != null) _health.SetAbilityInvulnerable(true);
            if (_movement != null) _movement.LockControl(_dashDuration + 0.05f);
            float gravity = _rigidbody != null ? _rigidbody.gravityScale : 0f;
            if (_rigidbody != null) _rigidbody.gravityScale = 0f;

            float elapsed = 0f;
            while (elapsed < _dashDuration)
            {
                if (_rigidbody != null) _rigidbody.linearVelocity = new Vector2(dir * speed, 0f);

                Bounds b = _collider != null ? _collider.bounds : new Bounds(transform.position, Vector3.one * 0.5f);
                Collider2D[] enemies = Physics2D.OverlapBoxAll(b.center, b.size + new Vector3(0.2f, 0f, 0f), 0f, CombatUtil.EnemyMask);
                CombatUtil.DamageAll(enemies, _dashDamage, b.center - new Vector3(dir, 0f, 0f), _dashKnockback, hit);

                // Estela roja del personaje a lo largo de la embestida.
                estela -= Time.fixedDeltaTime;
                if (estela <= 0f)
                {
                    estela = 0.035f;
                    CombatFx.EstelaCompleta(transform, CombatFx.Sangre, 0.2f);
                }

                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            if (_rigidbody != null)
            {
                _rigidbody.gravityScale = gravity;
                _rigidbody.linearVelocity = new Vector2(0f, _rigidbody.linearVelocity.y);
            }
            if (_health != null) _health.SetAbilityInvulnerable(false);
            _dashing = false;
        }

        private void Burst()
        {
            Vector2 center = Center;
            Collider2D[] enemies = Physics2D.OverlapCircleAll(center, _burstRadius, CombatUtil.EnemyMask);
            CombatUtil.DamageAll(enemies, _burstDamage, center, _burstKnockback, new HashSet<Component>());
            Pose("cast");
            AbilityRing.Spawn(transform, _burstRadius);
            AbilityRing.Spawn(transform, _burstRadius * 0.6f, 0.22f);
            CombatFx.Chispas(center, CombatFx.Esencia, 16, _burstRadius * 3f, null, 360f, 0.35f);
        }

        private IEnumerator Rain()
        {
            float dir = Facing;
            Pose("cast");
            CombatFx.Subir(Center + new Vector2(dir * 0.3f, 0.4f), CombatFx.Esencia, 8, 0.25f);
            Vector2 origin = Center;
            Sprite sprite = _rainSprite != null ? _rainSprite : PixelShapes.FallingShard;
            for (int i = 0; i < _rainCount; i++)
            {
                var position = new Vector2(origin.x + dir * (_rainStart + i * _rainSpacing), origin.y + _rainHeight);
                AbilityProjectile.Spawn(sprite, position, new Vector2(0f, -_rainSpeed), _rainDamage, pierce: false,
                    lifetime: 1.5f, radius: 0.2f, knockback: 2f);
                yield return new WaitForSeconds(_rainStagger);
            }
        }
    }
}
