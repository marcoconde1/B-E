# Blood and Essence

## Norma de pixel art (obligatoria)

Todos los sprites del mundo tienen el mismo tamaño de píxel y van a escala ×1.

- **1 píxel del arte = 0,0375 unidades** → `PixelArt.PPU = 80/3` (≈ 26,667 px/u). Una sala de 400 × 270 px mide 15 × 10,125 u.
- **Ningún Transform con sprites lleva escala distinta de 1** (solo -1 para voltear). Nada de escalar un personaje o una sala para que "encaje": el tamaño lo da el arte.
- Al importar sprites nuevos del mundo: Sprite (Single), `PixelArt.PPU` px/u, filtro Point, sin compresión, sin mipmaps (`SpriteRule.Apply`).
- En código, convierte píxeles del arte con `PixelArt.Px(px)`; no escribas 100, 16, 0,6 ni 5,187 a mano.
- Fuera de la norma: la UI (Canvas de 480 × 270, sprites a 16 px/u) y el menú principal (Pixel Perfect Camera a 16 px/u).

Herramientas (menú **Blood and Essence → Norma pixel art**):
- **Comprobar norma**: lista los sprites con otro tamaño de píxel y los objetos con escala distinta de 1.
- **Normalizar todo a ×1**: convierte prefabs y escenas a la norma (posiciones, colliders y animaciones incluidos).

Código: `Assets/Game/Scripts/PixelArt.cs` y `Assets/Game/Scripts/Editor/NormaPixelArt.cs`.
