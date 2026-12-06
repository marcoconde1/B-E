using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Quemadura del Aceite de fuego: 2 de daño por segundo durante 3 s (High Concept).
    /// Se añade sola al enemigo o jefe con BurnEffect.Apply; si ya está quemándose, se reinicia el tiempo.
    /// </summary>
    public class BurnEffect : MonoBehaviour
    {
        private Component _target;
        private int _damagePerTick;
        private float _left;
        private float _tickTimer;

        public static void Apply(Component target, int damagePerSecond, float duration)
        {
            if (target == null) return;
            BurnEffect burn = target.GetComponent<BurnEffect>();
            if (burn == null) burn = target.gameObject.AddComponent<BurnEffect>();
            burn._target = target;
            burn._damagePerTick = damagePerSecond;
            burn._left = duration;
            if (burn._tickTimer <= 0f) burn._tickTimer = 1f;
        }

        private void Update()
        {
            if (_target == null || _left <= 0f)
            {
                Destroy(this);
                return;
            }

            float dt = Time.deltaTime;
            _left -= dt;
            _tickTimer -= dt;
            if (_tickTimer > 0f) return;

            _tickTimer += 1f;
            CombatUtil.DamageOverTime(_target, _damagePerTick);
        }
    }
}
