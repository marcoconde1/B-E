using Game.Progress;
using UnityEngine;

/// <summary>
/// Salida de la zona: al morir el jefe final marca la zona como superada (PlayerProgress, se conserva al morir)
/// y, tras "retraso" segundos, activa el portal de vuelta al Hub (un Portal_Nivel hijo, apagado hasta entonces).
/// </summary>
public class ZoneExit : MonoBehaviour
{
    [SerializeField] private BossBase jefe;
    [Tooltip("Portal_Nivel que lleva al Hub. Empieza apagado.")]
    [SerializeField] private GameObject portal;
    [Tooltip("Id de la zona para PlayerProgress (por ejemplo \"zona1\").")]
    [SerializeField] private string zonaId = "zona1";
    [Tooltip("Segundos tras la muerte del jefe (deja ver su animación y recoger las Esencias).")]
    [SerializeField] private float retraso = 2.5f;

    private float timer = -1f;

    private void Awake()
    {
        if (portal != null) portal.SetActive(false);
    }

    private void OnEnable()
    {
        if (jefe != null) jefe.Murio += AlMorirJefe;
    }

    private void OnDisable()
    {
        if (jefe != null) jefe.Murio -= AlMorirJefe;
    }

    private void AlMorirJefe()
    {
        PlayerProgress.MarkZoneCompleted(zonaId);
        timer = retraso;
    }

    private void Update()
    {
        if (timer < 0f) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = -1f;
        if (portal != null) portal.SetActive(true);
    }
}
