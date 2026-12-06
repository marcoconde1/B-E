using UnityEngine;

namespace Game.Loot
{
    /// <summary>
    /// Cristales de Sangre que suelta un enemigo común al morir (tabla de Enemigos del High Concept):
    /// Mirón 5, Oyente 5, Mago Explosivo 10, Centinela 15.
    /// Va en la raíz del prefab del enemigo, junto a EnemyHealth.
    /// Si el Mago Explosivo se inmola él solo no suelta nada: solo cuenta lo que mata el jugador.
    /// </summary>
    [RequireComponent(typeof(EnemyHealth))]
    public class EnemyLoot : MonoBehaviour
    {
        [Tooltip("Cristales de Sangre que da en total.")]
        [SerializeField] private int _crystals = 5;
        [Tooltip("Cristales que vale cada pieza que cae (5 = un Centinela suelta 3 piezas).")]
        [SerializeField] private int _crystalsPerPiece = 5;
        [Tooltip("Prefab Botin_CristalSangre. Si falta, los Cristales se suman directamente.")]
        [SerializeField] private CurrencyPickup _crystalPrefab;
        [Tooltip("Altura desde el pivote del enemigo a la que salen las piezas.")]
        [SerializeField] private float _spawnHeight = 0.5f;

        private EnemyHealth _health;

        public int Crystals => _crystals;

        // Se suscribe en Awake y no en OnEnable: EnemyHealth apaga los componentes del enemigo al recibir daño.
        private void Awake()
        {
            _health = GetComponent<EnemyHealth>();
            _health.Died += Drop;
        }

        private void OnDestroy()
        {
            if (_health != null) _health.Died -= Drop;
        }

        private void Drop()
        {
            CurrencyPickup.Spawn(_crystalPrefab, transform.position + Vector3.up * _spawnHeight,
                _crystals, _crystalsPerPiece, Currency.Cristales);
        }
    }
}
