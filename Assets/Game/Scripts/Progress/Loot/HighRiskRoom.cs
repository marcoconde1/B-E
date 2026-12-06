using System.Collections.Generic;
using UnityEngine;

namespace Game.Loot
{
    /// <summary>
    /// Sala de alto riesgo: cuando mueren todos sus enemigos aparece 1 Esencia de los Caídos (High Concept).
    ///
    /// Montaje: añade este componente al objeto de la sala (por ejemplo "Sala6") y deja los enemigos como hijos,
    /// o arrástralos a "Enemigos". Si "Enemigos" está vacío se usan todos los EnemyHealth hijos.
    /// La Esencia aparece en "Punto de recompensa" (o en el centro de la sala si está vacío).
    /// </summary>
    public class HighRiskRoom : MonoBehaviour
    {
        [SerializeField] private List<EnemyHealth> _enemies = new List<EnemyHealth>();
        [SerializeField] private int _essences = 1;
        [Tooltip("Prefab Botin_Esencia. Si falta, la Esencia se suma directamente.")]
        [SerializeField] private CurrencyPickup _essencePrefab;
        [SerializeField] private Transform _rewardPoint;

        public bool Cleared { get; private set; }

        private void Start()
        {
            if (_enemies.Count == 0) _enemies.AddRange(GetComponentsInChildren<EnemyHealth>(true));
            if (_enemies.Count == 0)
                Debug.LogWarning($"HighRiskRoom ({name}): no tiene enemigos asignados ni hijos con EnemyHealth.", this);
        }

        private void Update()
        {
            if (Cleared || _enemies.Count == 0) return;

            foreach (EnemyHealth enemy in _enemies)
            {
                // Un enemigo destruido (null) o muerto cuenta como vencido.
                if (enemy != null && !enemy.IsDead) return;
            }

            Cleared = true;
            Vector3 position = _rewardPoint != null ? _rewardPoint.position : transform.position;
            CurrencyPickup.Spawn(_essencePrefab, position, _essences, 1, Currency.Esencias);
        }
    }
}
