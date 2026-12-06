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
                Destroy(gameObject);
                return;
            }

            Vector2 position = transform.position;
            Vector2 step = _velocity * dt;

            // Suelo o pared en el camino: se rompe.
            if (Physics2D.CircleCast(position, _radius * 0.5f, step.normalized, step.magnitude, CombatUtil.GroundMask))
            {
                Destroy(gameObject);
                return;
            }

            transform.position = position + step;

            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, _radius, CombatUtil.EnemyMask);
            foreach (Collider2D collider in hits)
            {
                Component target = CombatUtil.TargetOf(collider);
                if (target == null || !_hit.Add(target)) continue;

                Vector2 direction = new Vector2(Mathf.Sign(_velocity.x == 0f ? target.transform.position.x - position.x : _velocity.x), 0.3f);
                CombatUtil.Damage(target, _damage, direction, _knockback);

                if (!_pierce)
                {
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }
}
