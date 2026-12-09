using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Proyectil de las habilidades: el cristal del Disparo de corrupción (atraviesa enemigos) y los de la
    /// Lluvia de cristales (caen y se rompen al primer golpe). Se mueve en línea recta, daña una vez a cada
    /// objetivo y se destruye al chocar con el suelo o una pared (capa Ground) o al acabar su vida.
    /// Lo crea PlayerAbilities con AbilityProjectile.Spawn.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class AbilityProjectile : MonoBehaviour
    {
        private Vector2 _velocity;
        private int _damage;
        private bool _pierce;
        private float _life;
        private float _radius;
        private float _knockback;
        private readonly HashSet<Component> _hit = new HashSet<Component>();
        private SpriteRenderer _sr;
        private float _estela;

        public static AbilityProjectile Spawn(Sprite sprite, Vector2 position, Vector2 velocity, int damage, bool pierce,
            float lifetime, float radius = 0.18f, float knockback = 3f)
        {
            var go = new GameObject(pierce ? "Disparo_Corrupcion" : "Cristal_Lluvia");
            go.transform.position = position;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 20;
            sr.flipX = velocity.x < 0f;

            AbilityProjectile p = go.AddComponent<AbilityProjectile>();
            p._sr = sr;
            p._velocity = velocity;
            p._damage = damage;
            p._pierce = pierce;
            p._life = lifetime;
            p._radius = radius;
            p._knockback = knockback;
            return p;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            _life -= dt;
            if (_life <= 0f)
            {
                Romper(false);
                return;
            }

            Vector2 position = transform.position;
            Vector2 step = _velocity * dt;

            // Suelo o pared en el camino: se rompe.
            if (Physics2D.CircleCast(position, _radius * 0.5f, step.normalized, step.magnitude, CombatUtil.GroundMask))
            {
                Romper(true);
                return;
            }

            transform.position = position + step;

            // Estela morada mientras vuela.
            _estela -= dt;
            if (_estela <= 0f)
            {
                _estela = 0.04f;
                CombatFx.Estela(_sr, CombatFx.Esencia, 0.12f);
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, _radius, CombatUtil.EnemyMask);
            foreach (Collider2D collider in hits)
            {
                Component target = CombatUtil.TargetOf(collider);
                if (target == null || !_hit.Add(target)) continue;

                Vector2 direction = new Vector2(Mathf.Sign(_velocity.x == 0f ? target.transform.position.x - position.x : _velocity.x), 0.3f);
                CombatUtil.Damage(target, _damage, direction, _knockback);
                CombatFx.Chispas(target.transform.position + Vector3.up * 0.5f, CombatFx.Impacto, 5, 3f, -_velocity, 120f, 0.25f);

                if (!_pierce)
                {
                    Romper(true);
                    return;
                }
            }
        }

        // Se rompe en esquirlas (al chocar) o se apaga (al acabar su vida).
        private void Romper(bool choque)
        {
            if (choque) CombatFx.Chispas(transform.position, CombatFx.Esencia, 7, 2.5f, -_velocity, 150f, 0.3f);
            else CombatFx.Chispas(transform.position, CombatFx.Esencia, 3, 1f, null, 360f, 0.2f);
            Destroy(gameObject);
        }
    }
}
