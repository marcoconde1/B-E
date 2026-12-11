using UnityEngine;

/// <summary>
/// Puerta que cierra la salida de la sala de un jefe hasta que muere (Zona 2: la salida del Tribunal se abre al
/// vencer al Inquisidor). Es un collider sólido de la capa Ground; al morir el jefe se apaga.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class PuertaJefe : MonoBehaviour
{
    [SerializeField] private BossBase jefe;

    private void OnEnable()
    {
        if (jefe == null || jefe.Muerto) { Abrir(); return; }
        jefe.Murio += Abrir;
    }

    private void OnDisable()
    {
        if (jefe != null) jefe.Murio -= Abrir;
    }

    private void Abrir()
    {
        foreach (var c in GetComponents<Collider2D>()) c.enabled = false;
        foreach (var r in GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
    }
}
