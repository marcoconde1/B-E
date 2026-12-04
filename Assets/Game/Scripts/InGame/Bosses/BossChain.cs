using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cadena del Carcelero dibujada por código: repite carcelero_cadena_eslabon (4 × 6) cada 5 px desde la mano
/// y pone carcelero_cadena_grillete en la punta, como indica el arte. Se crea con Crear().
/// </summary>
public class BossChain : MonoBehaviour
{
    private Sprite eslabon;
    private Sprite grillete;
    private float escala;
    private int orden;
    private readonly List<SpriteRenderer> eslabones = new List<SpriteRenderer>();
    private SpriteRenderer punta;

    public static BossChain Crear(Sprite eslabon, Sprite grillete, float escala, int orden)
    {
        var go = new GameObject("Cadena");
        var chain = go.AddComponent<BossChain>();
        chain.eslabon = eslabon;
        chain.grillete = grillete;
        chain.escala = escala;
        chain.orden = orden;
        chain.punta = chain.NuevaPieza("Grillete", grillete, orden + 1);
        chain.Ocultar();
        return chain;
    }

    private SpriteRenderer NuevaPieza(string nombre, Sprite sprite, int ordenDibujo)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * escala;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = ordenDibujo;
        return sr;
    }

    /// <summary>Dibuja la cadena recta de "desde" (la mano) a "hasta" (la punta).</summary>
    public void Dibujar(Vector2 desde, Vector2 hasta)
    {
        Vector2 d = hasta - desde;
        float largo = d.magnitude;
        if (largo < 0.01f)
        {
            Ocultar();
            return;
        }

        Vector2 dir = d / largo;
        // Los sprites cuelgan hacia abajo desde su pivote: se giran para que "abajo" apunte a lo largo de la cadena.
        Quaternion giro = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
        // Un eslabón cada 5 px del arte, con el tamaño de píxel del propio sprite.
        float paso = 5f / (eslabon != null ? eslabon.pixelsPerUnit : PixelArt.PPU) * escala;
        int n = Mathf.Max(0, Mathf.FloorToInt(largo / paso));

        while (eslabones.Count < n) eslabones.Add(NuevaPieza("Eslabon", eslabon, orden));
        for (int i = 0; i < eslabones.Count; i++)
        {
            bool visible = i < n;
            eslabones[i].enabled = visible;
            if (!visible) continue;
            eslabones[i].transform.SetPositionAndRotation(desde + dir * (i * paso), giro);
        }

        punta.enabled = true;
        punta.transform.SetPositionAndRotation(hasta, giro);
    }

    public void Ocultar()
    {
        foreach (SpriteRenderer sr in eslabones) sr.enabled = false;
        if (punta != null) punta.enabled = false;
    }
}
