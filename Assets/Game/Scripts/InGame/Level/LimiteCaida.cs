using _Scripts.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Caer fuera del nivel mata: al cargar cada escena con jugador mide dónde está todo el suelo (capa Ground)
/// y, si el jugador baja "margen" unidades por debajo del suelo más bajo (o se sale por los lados), muere
/// con PlayerHealth.InstantKill. A los enemigos que se caen se les quita del todo.
/// No hace falta ponerlo en ninguna escena: se crea solo.
/// </summary>
public class LimiteCaida : MonoBehaviour
{
    private const float Margen = 3f;

    private Bounds limites;
    private PlayerHealth jugador;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
        AlCargar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void AlCargar(Scene escena, LoadSceneMode modo)
    {
        if (FindAnyObjectByType<LimiteCaida>() != null) return;
        if (FindAnyObjectByType<PlayerHealth>() == null) return;
        var go = new GameObject("LimiteCaida");
        SceneManager.MoveGameObjectToScene(go, escena);
        go.AddComponent<LimiteCaida>();
    }

    private void Start()
    {
        jugador = FindAnyObjectByType<PlayerHealth>();
        int suelo = LayerMask.NameToLayer("Ground");
        bool hay = false;
        foreach (Collider2D c in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (c.isTrigger || c.gameObject.layer != suelo) continue;
            if (!hay) { limites = c.bounds; hay = true; }
            else limites.Encapsulate(c.bounds);
        }
        if (!hay) enabled = false;
    }

    private bool Fuera(Vector3 p) =>
        p.y < limites.min.y - Margen || p.x < limites.min.x - Margen || p.x > limites.max.x + Margen;

    private void Update()
    {
        if (jugador == null) jugador = FindAnyObjectByType<PlayerHealth>();
        if (jugador != null && !jugador.IsDead && Fuera(jugador.transform.position))
            jugador.InstantKill();
    }

    private float revisarEnemigos;

    private void LateUpdate()
    {
        revisarEnemigos -= Time.deltaTime;
        if (revisarEnemigos > 0f) return;
        revisarEnemigos = 0.5f;
        foreach (EnemyHealth e in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            if (!e.IsDead && Fuera(e.transform.position)) Destroy(e.gameObject);
    }
}
