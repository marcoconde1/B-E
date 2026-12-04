/// <summary>
/// Norma de pixel art del proyecto: todos los sprites del mundo (escenario, personajes, jefes, NPC, VFX)
/// usan el mismo tamaño de píxel y se colocan a escala ×1.
///   - 1 píxel del arte = <see cref="Unidad"/> unidades (0,0375): una sala de 400 × 270 px mide 15 × 10,125 u.
///   - Se consigue con <see cref="PPU"/> = 80/3 px por unidad (el antiguo 16 px/u a escala 0,6).
///   - Ningún Transform con sprites lleva escala distinta de 1 (solo -1 para voltear).
/// No entran los sprites de UI (Canvas: se miden en píxeles del lienzo de 480 × 270) ni el menú principal
/// (ilustración a pantalla completa con Pixel Perfect Camera, que necesita 16 px/u).
/// La comprueba y la aplica "Blood and Essence/Norma pixel art".
/// </summary>
public static class PixelArt
{
    public const float PPU = 80f / 3f;
    public const float Unidad = 1f / PPU;

    /// <summary>Convierte píxeles del arte a unidades del mundo.</summary>
    public static float Px(float pixels) => pixels * Unidad;
}
