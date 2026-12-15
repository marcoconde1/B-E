using UnityEngine;

/// <summary>
/// Indicador "E" de interactuar (indicador_interactuar): siempre del mismo tamaño en pantalla, aunque cuelgue de
/// un objeto escalado (el Mercader va a 0,8) o volteado (un enemigo o NPC mirando a la izquierda).
/// LevelPortal, ShopTrigger, LootChest y CurrencyPickup lo añaden a su indicador al empezar.
/// Jugando con mando enseña el botón de Interactuar (Y por defecto) en vez de la "E".
/// </summary>
public class IndicadorE : MonoBehaviour
{
    private SpriteRenderer _sr;
    private Sprite _teclado;

    /// <summary>Añade el componente al indicador si no lo tiene.</summary>
    public static void Igualar(GameObject indicador)
    {
        if (indicador != null && indicador.GetComponent<IndicadorE>() == null) indicador.AddComponent<IndicadorE>();
    }

    private void OnEnable()
    {
        Controles.DispositivoCambiado += PonerSprite;
        Controles.Cambiado += PonerSprite;
        PonerSprite();
        Ajustar();
    }

    private void OnDisable()
    {
        Controles.DispositivoCambiado -= PonerSprite;
        Controles.Cambiado -= PonerSprite;
    }

    private void PonerSprite()
    {
        if (_sr == null)
        {
            _sr = GetComponentInChildren<SpriteRenderer>(true);
            if (_sr == null) return;
            _teclado = _sr.sprite;
        }
        if (_teclado == null) return;
        _sr.sprite = Controles.UsandoMando
            ? Game.UI.TeclasMando.Sprite(Controles.BotonCorto(Controles.Boton(Controles.Accion.Interactuar)),
                                         _teclado.pixelsPerUnit)
            : _teclado;
    }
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
