using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Efecto parallax para una capa (fondo, decoración, primer plano).
/// Se actualiza justo después de que Cinemachine mueve la cámara, así no hay temblor (jitter).
///
/// ¿Qué es el parallax?
///   Es una ilusión de profundidad: lo que está lejos parece moverse más lento que lo que está cerca
///   (como cuando vas en coche: las montañas casi no se mueven y los postes pasan rapidísimo).
///   Aquí lo imitamos moviendo cada capa una FRACCIÓN de lo que se mueve la cámara.
///
/// Fórmula:
///   posiciónCapa = posiciónInicialCapa + (movimientoDeLaCámara * parallaxFactor)
///   Lo que se ve en pantalla es: movimientoDeLaCámara * (1 - parallaxFactor)
///
/// Factor de parallax:
///   1    = la capa se queda pegada a la cámara (como si estuviera infinitamente lejos)
///   0.5  = se mueve a la mitad de velocidad (fondo lejano)
///   0    = no hay parallax, se mueve igual que el mundo (piso / jugador)
///  -0.3  = se mueve MÁS rápido que el mundo (primer plano, más cerca de la cámara)
///
/// Uso:
///   1. Crea un GameObject vacío por capa y mete ahí sus sprites.
///   2. Añade este componente y ajusta el factor (más cerca de 1 = más lejos).
///   3. El orden de dibujado se controla con Sorting Layer / Order in Layer, no con este script.
/// </summary>
public class Parallax : MonoBehaviour
{
    [Tooltip("Cámara a seguir. Si se deja vacío usa Camera.main (la que tiene el CinemachineBrain).")]
    private Transform cameraTransform;

    [Tooltip("X: horizontal, Y: vertical. 1 = pegado a la cámara, 0 = sin parallax, negativo = primer plano.")]
    [SerializeField] private Vector2 parallaxFactor = new Vector2(-0.05f, 0f);

    // Posición de la capa al empezar. Es el "punto de referencia" desde el que se calcula el desplazamiento.
    private Vector3 startPosition;
    // Posición de la cámara al empezar. Con ella sabemos cuánto se ha movido la cámara desde el inicio.
    private Vector3 cameraStartPosition;

    private void Awake()
    {
        // Si no se asignó cámara en el Inspector, usamos la cámara principal (la del CinemachineBrain).
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        // Guardamos las posiciones iniciales de la capa y de la cámara.
        startPosition = transform.position;
        cameraStartPosition = cameraTransform.position;
    }

    // Nos suscribimos al evento de Cinemachine en lugar de usar Update/LateUpdate.
    // Así la capa se mueve DESPUÉS de que la cámara ya esté en su sitio en este frame,
    // y no va un frame atrasada (que es lo que provoca el temblor).
    private void OnEnable()  => CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
    private void OnDisable() => CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);

    // Se llama cada vez que el CinemachineBrain termina de posicionar la cámara.
    private void OnCameraUpdated(CinemachineBrain brain)
    {
        if (cameraTransform == null) return;

        // 1) ¿Cuánto se ha movido la cámara desde que empezó la escena?
        Vector3 camDelta = cameraTransform.position - cameraStartPosition;

        // 2) Movemos la capa solo una fracción de ese movimiento (el parallaxFactor).
        //    La Z no se toca para no alterar la profundidad de la capa.
        transform.position = new Vector3(
            startPosition.x + camDelta.x * parallaxFactor.x,
            startPosition.y + camDelta.y * parallaxFactor.y,
            startPosition.z);
    }
}
