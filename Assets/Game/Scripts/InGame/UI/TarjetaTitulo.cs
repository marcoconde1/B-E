using System.Collections;
using UnityEngine;

/// <summary>
/// Tarjeta de título (nombre de zona, presentación de jefe...).
/// Va en el empty que quieres mostrar. Al llamar a Mostrar():
///   aparece (fade + escala) → se queda unos segundos → desaparece → se desactiva.
///
/// Funciona con:
///   - UI (Canvas): si el empty tiene un CanvasGroup lo usa para el fade (se añade solo si hay un Canvas).
///   - Sprites en el mundo: hace el fade de todos los SpriteRenderer hijos.
///   - Animator (opcional): si el empty tiene un Animator, lanza el trigger "animTrigger"
///     para que puedas hacer tu propia animación además del fade.
///
/// Uso: deja el empty DESACTIVADO en la escena y pon un ActivadorTarjeta en la sala que lo dispara.
/// </summary>
public class TarjetaTitulo : MonoBehaviour
{
    [Header("Tiempos (segundos)")]
    [SerializeField] private float duracionEntrada = 0.6f;
    [SerializeField] private float duracionVisible = 2.5f;
    [SerializeField] private float duracionSalida = 0.6f;

    [Header("Efecto de escala al aparecer")]
    [Tooltip("Escala inicial relativa. 1 = sin efecto de escala, 0.8 = crece un poco al aparecer.")]
    [SerializeField] private float escalaInicial = 0.85f;

    [Header("Animator (opcional)")]
    [Tooltip("Trigger que se lanza en el Animator al mostrarse. Déjalo vacío si no usas Animator.")]
    [SerializeField] private string animTrigger = "Mostrar";

    [Tooltip("Usar tiempo real (sigue funcionando aunque pongas Time.timeScale = 0, p. ej. al presentar un jefe).")]
    [SerializeField] private bool usarTiempoReal = true;

    private CanvasGroup canvasGroup;
    private SpriteRenderer[] sprites;
    private Color[] coloresOriginales;
    private Vector3 escalaOriginal;
    private Coroutine rutina;
    private bool inicializado;

    private void Inicializar()
    {
        if (inicializado) return;
        inicializado = true;

        escalaOriginal = transform.localScale;
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null && GetComponentInParent<Canvas>(true) != null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        sprites = GetComponentsInChildren<SpriteRenderer>(true);
        coloresOriginales = new Color[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
            coloresOriginales[i] = sprites[i].color;
    }

    /// <summary>Muestra la tarjeta. Si ya se estaba mostrando, vuelve a empezar.</summary>
    public void Mostrar()
    {
        Inicializar();
        gameObject.SetActive(true);

        if (rutina != null) StopCoroutine(rutina);
        rutina = StartCoroutine(Secuencia());

        Animator animator = GetComponent<Animator>();
        if (animator != null && !string.IsNullOrEmpty(animTrigger))
            animator.SetTrigger(animTrigger);
    }

    private IEnumerator Secuencia()
    {
        // Entrada: de transparente y pequeño a visible y tamaño normal.
        yield return Animar(duracionEntrada, t => Aplicar(t, Mathf.Lerp(escalaInicial, 1f, Suavizar(t))));

        // Se queda visible.
        if (usarTiempoReal) yield return new WaitForSecondsRealtime(duracionVisible);
        else yield return new WaitForSeconds(duracionVisible);

        // Salida: se desvanece.
        yield return Animar(duracionSalida, t => Aplicar(1f - t, 1f));

        rutina = null;
        gameObject.SetActive(false);
    }

    private IEnumerator Animar(float duracion, System.Action<float> paso)
    {
        float tiempo = 0f;
        while (tiempo < duracion)
        {
            paso(tiempo / duracion);
            tiempo += usarTiempoReal ? Time.unscaledDeltaTime : Time.deltaTime;
            yield return null;
        }
        paso(1f);
    }

    // alpha: 0 = invisible, 1 = visible. escala: relativa a la escala original.
    private void Aplicar(float alpha, float escala)
    {
        if (canvasGroup != null) canvasGroup.alpha = alpha;

        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] == null) continue;
            Color c = coloresOriginales[i];
            c.a *= alpha;
            sprites[i].color = c;
        }

        transform.localScale = escalaOriginal * escala;
    }

    private static float Suavizar(float t) => t * t * (3f - 2f * t);
}
