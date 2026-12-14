using System.Collections.Generic;
using _Scripts.Player;
using Game.Progress;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Flecha del Arco de espinas. Vuela recta, daña al primer enemigo o jefe que toca (la cargada los atraviesa)
    /// y se clava en las paredes (capa Ground), donde se apaga poco a poco.
    /// Un acierto cuenta como un golpe del arma, igual que la espada: gasta 1 hit (una vez por disparo o ráfaga),
    /// da corrupción, aplica el Aceite de fuego y la curación de Drenar.
    /// La crea PlayerAttack con Flecha.Disparar.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class Flecha : MonoBehaviour
    {
        /// <summary>Un disparo (o una ráfaga): el desgaste y la corrupción solo cuentan una vez.</summary>
        public class Volea
        {
            public bool acerto;
        }

        private const float Radio = 0.12f;
        private const float Apagado = 0.6f;   // lo que tarda en desaparecer clavada en la pared

        private Vector2 _velocidad;
        private int _dano;
        private float _empuje;
        private bool _atraviesa;
        private float _vida;
        private Color _estelaColor;
        private Volea _volea;
        private SpriteRenderer _sr;
        private float _estela;
        private float _clavada = -1f;
        private readonly HashSet<Component> _golpeados = new HashSet<Component>();

        public static Flecha Disparar(Sprite sprite, SpriteRenderer comoEste, Vector2 posicion, float direccion,
            float velocidad, int dano, float empuje, bool atraviesa, float vida, Color tinte, Color estela, Volea volea)
        {
            var go = new GameObject("Flecha");
            go.transform.position = posicion;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = tinte;
            sr.flipX = direccion < 0f;
            if (comoEste != null)
            {
                sr.sortingLayerID = comoEste.sortingLayerID;
                sr.sortingOrder = comoEste.sortingOrder + 1;
            }
            else sr.sortingOrder = 20;

            Flecha f = go.AddComponent<Flecha>();
            f._sr = sr;
            f._velocidad = new Vector2(Mathf.Sign(direccion) * velocidad, 0f);
            f._dano = dano;
            f._empuje = empuje;
            f._atraviesa = atraviesa;
            f._vida = vida;
            f._estelaColor = estela;
            f._volea = volea ?? new Volea();
            return f;
        }

        private void Update()
        {
            if (_clavada < 0f) return;
            // Clavada: se queda quieta y se desvanece.
            _clavada += Time.deltaTime;
            Color c = _sr.color;
            c.a = Mathf.Clamp01(1f - _clavada / Apagado);
            _sr.color = c;
            if (_clavada >= Apagado) Destroy(gameObject);
        }

        private void FixedUpdate()
        {
            if (_clavada >= 0f) return;
            float dt = Time.fixedDeltaTime;
            _vida -= dt;
            if (_vida <= 0f)
            {
                CombatFx.Chispas(transform.position, _estelaColor, 3, 1f, null, 360f, 0.2f);
                Destroy(gameObject);
                return;
            }

            Vector2 pos = transform.position;
            Vector2 paso = _velocidad * dt;

            // Enemigos en el camino (barrido, para que una flecha rápida no atraviese a uno delgado).
            foreach (RaycastHit2D hit in Physics2D.CircleCastAll(pos, Radio, paso.normalized, paso.magnitude, CombatUtil.EnemyMask))
            {
                Component objetivo = CombatUtil.TargetOf(hit.collider);
                if (objetivo == null || !_golpeados.Add(objetivo)) continue;
                Golpear(objetivo, hit.point);
                if (!_atraviesa)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            // Pared o suelo: se clava.
            RaycastHit2D muro = Physics2D.Raycast(pos, paso.normalized, paso.magnitude + Radio, CombatUtil.GroundMask);
            if (muro.collider != null)
            {
                transform.position = muro.point - paso.normalized * Radio;
                CombatFx.Chispas(muro.point, CombatFx.Impacto, 4, 2f, -_velocidad, 120f, 0.2f);
                _clavada = 0f;
                return;
            }

            transform.position = pos + paso;

            _estela -= dt;
            if (_estela <= 0f)
            {
                _estela = 0.03f;
                CombatFx.Estela(_sr, _estelaColor, 0.1f);
            }
        }

        private void Golpear(Component objetivo, Vector2 punto)
        {
            int dano = _dano;
            bool fuego = PlayerPotions.FireOilActive;
            if (fuego) dano += PlayerPotions.FireOilBonusDamage;
            Vector2 dir = new Vector2(Mathf.Sign(_velocidad.x), 0.2f);
            CombatUtil.Damage(objetivo, dano, dir, _empuje);
            CombatFx.Chispas(punto, fuego ? new Color(1f, 0.55f, 0.15f) : CombatFx.Impacto, fuego ? 7 : 5, 3f, dir, 100f, 0.25f);
            if (fuego) BurnEffect.Apply(objetivo, PlayerPotions.BurnDamagePerSecond, PlayerPotions.BurnDuration);

            PlayerAbilities habilidades = PlayerAbilities.Instance;
            if (habilidades != null) habilidades.OnSwordDamage(dano);

            if (!_volea.acerto)
            {
                _volea.acerto = true;
                RunState.UseWeaponHit();
                if (PlayerCorruption.Instance != null) PlayerCorruption.Instance.OnSwordHit();
            }
        }
    }
}
