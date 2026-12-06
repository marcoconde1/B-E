using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Genera BoxCollider2D pixel-perfect a partir del canal alfa de un sprite (pixel art).
/// Junta los píxeles sólidos en rectángulos grandes y los fusiona con un CompositeCollider2D.
/// No usa PolygonCollider2D ni cambia la configuración de importación del PNG.
///
/// Menú: Tools > Colliders de Piso
/// </summary>
public static class GeneradorCollidersPixel
{
    const string NombreContenedor = "Colisiones_Piso";
    const string NombreSpritePiso = "2_piso";
    // Capa del suelo del proyecto: la que miran el jugador (isGrounded, salto) y los enemigos (GroundCheck).
    const string NombreLayer = "Ground";

    // Un píxel con alfa mayor o igual a esto cuenta como sólido (0-255).
    const byte UmbralAlfa = 128;

    [MenuItem("Tools/Colliders de Piso/Generar en objetos seleccionados")]
    static void GenerarEnSeleccion()
    {
        var renderers = new List<SpriteRenderer>();
        foreach (var go in Selection.gameObjects)
        {
            var sr = go.GetComponent<SpriteRenderer>();
            if (sr != null) renderers.Add(sr);
        }

        if (renderers.Count == 0)
        {
            EditorUtility.DisplayDialog("Colliders de Piso",
                "Selecciona uno o más objetos con SpriteRenderer.", "OK");
            return;
        }
        Generar(renderers);
    }

    //[MenuItem("Tools/Colliders de Piso/Generar en todos los '2_piso' de la escena")]
    static void GenerarEnEscena()
    {
        var renderers = new List<SpriteRenderer>();
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr.sprite == null) continue;
            if (sr.gameObject.name.StartsWith(NombreSpritePiso) || sr.sprite.texture.name == NombreSpritePiso)
                renderers.Add(sr);
        }

        if (renderers.Count == 0)
        {
            EditorUtility.DisplayDialog("Colliders de Piso",
                "No se encontró ningún SpriteRenderer llamado '2_piso' en la escena.", "OK");
            return;
        }
        Generar(renderers);
    }

    [MenuItem("Tools/Colliders de Piso/Borrar colliders de los seleccionados")]
    static void BorrarEnSeleccion()
    {
        foreach (var go in Selection.gameObjects)
        {
            var t = go.transform.Find(NombreContenedor);
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    static void Generar(List<SpriteRenderer> renderers)
    {
        int totalCajas = 0;
        Undo.SetCurrentGroupName("Generar Colliders de Piso");
        int grupo = Undo.GetCurrentGroup();

        foreach (var sr in renderers)
        {
            int cajas = GenerarPara(sr);
            if (cajas >= 0)
            {
                totalCajas += cajas;
                Debug.Log($"[Colliders de Piso] {RutaJerarquia(sr.transform)}: {cajas} cajas.", sr);
            }
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[Colliders de Piso] Listo: {renderers.Count} sprite(s), {totalCajas} cajas en total.");
    }

    /// <returns>Número de cajas creadas, o -1 si hubo error.</returns>
    public static int GenerarPara(SpriteRenderer sr)
    {
        Sprite sprite = sr.sprite;
        if (sprite == null) return -1;

        // Leemos el PNG directo del disco: así no hace falta activar Read/Write en la importación.
        string ruta = AssetDatabase.GetAssetPath(sprite.texture);
        if (string.IsNullOrEmpty(ruta) || !File.Exists(ruta))
        {
            Debug.LogError($"[Colliders de Piso] No se encontró el archivo de '{sprite.name}'.", sr);
            return -1;
        }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(ruta)))
        {
            Debug.LogError($"[Colliders de Piso] No se pudo leer '{ruta}'.", sr);
            Object.DestroyImmediate(tex);
            return -1;
        }

        // Por si Unity redujo la textura al importarla (Max Size), escalamos el rect del sprite.
        float escala = (float)tex.width / sprite.texture.width;
        Rect r = sprite.rect;
        int x0 = Mathf.RoundToInt(r.x * escala);
        int y0 = Mathf.RoundToInt(r.y * escala);
        int ancho = Mathf.RoundToInt(r.width * escala);
        int alto = Mathf.RoundToInt(r.height * escala);

        Color32[] pixeles = tex.GetPixels32();
        int texAncho = tex.width;
        Object.DestroyImmediate(tex);

        // Mapa de píxeles sólidos (y = 0 es la fila de abajo, igual que en Unity).
        var solido = new bool[ancho, alto];
        for (int y = 0; y < alto; y++)
            for (int x = 0; x < ancho; x++)
                solido[x, y] = pixeles[(y0 + y) * texAncho + (x0 + x)].a >= UmbralAlfa;

        List<RectInt> rects = JuntarEnRectangulos(solido, ancho, alto);

        // Contenedor nuevo (borra el anterior si existía).
        Transform viejo = sr.transform.Find(NombreContenedor);
        if (viejo != null) Undo.DestroyObjectImmediate(viejo.gameObject);

        var contenedor = new GameObject(NombreContenedor);
        Undo.RegisterCreatedObjectUndo(contenedor, "Crear colliders");
        contenedor.transform.SetParent(sr.transform, false);

        int layer = LayerMask.NameToLayer(NombreLayer);
        if (layer < 0) Debug.LogWarning($"[Colliders de Piso] No existe la capa '{NombreLayer}': se usa la del sprite.", sr);
        contenedor.layer = layer >= 0 ? layer : sr.gameObject.layer;

        var rb = contenedor.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;

        var composite = contenedor.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        composite.generationType = CompositeCollider2D.GenerationType.Synchronous;

        // Unidades por píxel del sprite (PPU) y pivote en píxeles.
        float ppu = sprite.pixelsPerUnit;
        Vector2 pivot = sprite.pivot * escala;
        float pxAUnidad = 1f / (ppu * escala);
        float signoX = sr.flipX ? -1f : 1f;
        float signoY = sr.flipY ? -1f : 1f;

        foreach (RectInt rect in rects)
        {
            var box = contenedor.AddComponent<BoxCollider2D>();
            Vector2 centroPx = new Vector2(rect.x + rect.width * 0.5f, rect.y + rect.height * 0.5f);
            box.offset = new Vector2((centroPx.x - pivot.x) * pxAUnidad * signoX,
                                     (centroPx.y - pivot.y) * pxAUnidad * signoY);
            box.size = new Vector2(rect.width * pxAUnidad, rect.height * pxAUnidad);
            box.compositeOperation = Collider2D.CompositeOperation.Merge;
        }

        composite.GenerateGeometry();
        return rects.Count;
    }

    /// <summary>
    /// Greedy meshing: toma el primer píxel sólido libre, lo extiende a la derecha
    /// todo lo posible y luego hacia arriba mientras la fila completa siga siendo sólida.
    /// </summary>
    static List<RectInt> JuntarEnRectangulos(bool[,] solido, int ancho, int alto)
    {
        var usado = new bool[ancho, alto];
        var rects = new List<RectInt>();

        for (int y = 0; y < alto; y++)
        {
            for (int x = 0; x < ancho; x++)
            {
                if (!solido[x, y] || usado[x, y]) continue;

                int w = 1;
                while (x + w < ancho && solido[x + w, y] && !usado[x + w, y]) w++;

                int h = 1;
                bool puedeCrecer = true;
                while (puedeCrecer && y + h < alto)
                {
                    for (int i = 0; i < w; i++)
                    {
                        if (!solido[x + i, y + h] || usado[x + i, y + h]) { puedeCrecer = false; break; }
                    }
                    if (puedeCrecer) h++;
                }

                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                        usado[x + i, y + j] = true;

                rects.Add(new RectInt(x, y, w, h));
            }
        }
        return rects;
    }

    static string RutaJerarquia(Transform t)
    {
        string ruta = t.name;
        while (t.parent != null) { t = t.parent; ruta = t.name + "/" + ruta; }
        return ruta;
    }
}
