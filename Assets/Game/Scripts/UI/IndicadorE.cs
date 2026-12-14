using UnityEngine;

/// <summary>
/// Indicador "E" de interactuar (indicador_interactuar): siempre del mismo tamaño en pantalla, aunque cuelgue de
/// un objeto escalado (el Mercader va a 0,8) o volteado (un enemigo o NPC mirando a la izquierda).
/// LevelPortal, ShopTrigger, LootChest y CurrencyPickup lo añaden a su indicador al empezar.
/// </summary>
public class IndicadorE : MonoBehaviour
{
    /// <summary>Añade el componente al indicador si no lo tiene.</summary>
    public static void Igualar(GameObject indicador)
    {
        if (indicador != null && indicador.GetComponent<IndicadorE>() == null) indicador.AddComponent<IndicadorE>();
    }

    private void OnEnable() => Ajustar();
    private void LateUpdate() => Ajustar();

    // Escala local que deja la escala en el mundo en (1, 1): compensa la de los padres.
    private void Ajustar()
    {
        Transform padre = transform.parent;
        if (padre == null) { transform.localScale = Vector3.one; return; }
        Vector3 p = padre.lossyScale;
        if (Mathf.Approximately(p.x, 0f) || Mathf.Approximately(p.y, 0f)) return;
        transform.localScale = new Vector3(1f / p.x, 1f / p.y, 1f);
    }
}
