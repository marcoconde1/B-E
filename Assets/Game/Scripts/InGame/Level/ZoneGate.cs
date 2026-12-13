using Game.Progress;
using UnityEngine;

/// <summary>
/// Desbloqueo de zonas (High Concept: "si completa la zona, desbloquea la siguiente"):
/// enciende los objetos de "abierto" si la zona requerida está superada (PlayerProgress, se conserva al morir)
/// y los de "cerrado" si no. Úsalo en el Hub para el portal de la siguiente zona: el portal en "abierto"
/// y, si se quiere, una reja o un cartel en "cerrado". ZoneExit marca la zona al morir su jefe.
/// </summary>
public class ZoneGate : MonoBehaviour
{
    [Tooltip("Zona que hay que haber superado (el mismo id que en ZoneExit, por ejemplo \"zona1\").")]
    [SerializeField] private string zonaRequerida = "zona1";
    [Tooltip("Se encienden con la zona superada (el portal a la siguiente zona).")]
    [SerializeField] private GameObject[] abierto;
    [Tooltip("Se encienden mientras no esté superada (reja, cartel de bloqueado...).")]
    [SerializeField] private GameObject[] cerrado;

    public bool Abierta => PlayerProgress.IsZoneCompleted(zonaRequerida);

    private void OnEnable()
    {
        Aplicar();
        PlayerProgress.Changed += Aplicar;
    }

    private void OnDisable() => PlayerProgress.Changed -= Aplicar;

    private void Aplicar()
    {
        bool abierta = Abierta;
        foreach (GameObject go in abierto) if (go != null) go.SetActive(abierta);
        foreach (GameObject go in cerrado) if (go != null) go.SetActive(!abierta);
    }
}
