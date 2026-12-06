using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Funciones comunes para hacer daño a enemigos comunes (EnemyHealth) y jefes (BossBase) desde la espada,
    /// las habilidades y la quemadura, sin repetir el mismo código en cada sitio.
    /// </summary>
    public static class CombatUtil
    {
        public static int EnemyMask => LayerMask.GetMask("Enemy");
        public static int GroundMask => LayerMask.GetMask("Ground");

        /// <summary>EnemyHealth o BossBase vivo al que pertenece el collider, o null.</summary>
        public static Component TargetOf(Collider2D collider)
        {
            if (collider == null) return null;

            BossBase boss = collider.GetComponentInParent<BossBase>();
            if (boss != null) return boss.Muerto ? null : boss;

            EnemyHealth health = collider.GetComponentInParent<EnemyHealth>();
            return health != null && !health.IsDead ? health : null;
        }

        /// <summary>
        /// Hace daño a un objetivo. Los enemigos comunes reciben empuje en "direction"; los jefes no (su IA lo controla).
        /// </summary>
        public static void Damage(Component target, int damage, Vector2 direction, float knockback)
        {
            if (target == null || damage <= 0) return;
            switch (target)
            {
                case BossBase boss:
                    boss.RecibirDano(damage);
                    break;
                case EnemyHealth health:
                    health.TakeDamage(damage, direction, knockback);
                    break;
            }
        }

        /// <summary>Daño sin empuje ni reacción (quemadura).</summary>
        public static void DamageOverTime(Component target, int damage)
        {
            switch (target)
            {
                case BossBase boss:
                    boss.RecibirDano(damage, false);
                    break;
                case EnemyHealth health:
                    health.TakeDotDamage(damage);
                    break;
            }
        }

        /// <summary>
        /// Daña una vez a cada objetivo de la lista que no esté ya en "done". El empuje va desde "origin" hacia fuera.
        /// Devuelve cuántos objetivos nuevos golpeó.
        /// </summary>
        public static int DamageAll(Collider2D[] colliders, int damage, Vector2 origin, float knockback,
            HashSet<Component> done)
        {
            int count = 0;
            foreach (Collider2D collider in colliders)
            {
                Component target = TargetOf(collider);
                if (target == null || !done.Add(target)) continue;

                float side = Mathf.Sign(target.transform.position.x - origin.x);
                if (side == 0f) side = 1f;
                Damage(target, damage, new Vector2(side, 0.3f), knockback);
                count++;
            }
            return count;
        }
    }
}
