using _Scripts.Player.Attack;
using Game.Progress;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Arco de espinas: importa su arte (norma pixel art), crea Resources/ArteArco.asset y lo añade a los
    /// catálogos del Mercader (150 cristales, el arma más cara) y de los Altares (10 Esencias).
    /// Se puede repetir: solo añade lo que falta.
    /// </summary>
    public static class AnadirArco
    {
        private const string Armas = "Assets/Game/Sprites/Player/Weapons/";
        private const string Iconos = "Assets/Game/Sprites/UI/Iconos/";
        private const string Ruta = "Assets/Game/Resources/ArteArco.asset";

        // Empuñadura del arco en el lienzo de 18 × 25 (los dos fotogramas la tienen en el mismo píxel).
        private static readonly Vector2 PivoteArco = new Vector2(10.5f / 18f, 1f - 12.5f / 25f);

        private const string Descripcion = "Dispara flechas desde lejos. El tercer disparo es una ráfaga de tres.";

        [MenuItem("Blood and Essence/Armas/Añadir el arco")]
        public static void Anadir()
        {
            Importar(Armas + "arma_arco_de_espinas.png", PixelArt.PPU, PivoteArco);
            Importar(Armas + "arma_arco_de_espinas_tenso.png", PixelArt.PPU, PivoteArco);
            Importar(Armas + "arma_arco_de_espinas_medio.png", PixelArt.PPU, PivoteArco);
            Importar(Armas + "flecha_arco.png", PixelArt.PPU, new Vector2(0.5f, 0.5f));
            Importar(Iconos + "icono_arma_arco_de_espinas.png", 16f, new Vector2(0.5f, 0.5f));

            var arte = AssetDatabase.LoadAssetAtPath<ArteArco>(Ruta);
            bool nuevo = arte == null;
            if (nuevo) arte = ScriptableObject.CreateInstance<ArteArco>();
            arte.reposo = AssetDatabase.LoadAssetAtPath<Sprite>(Armas + "arma_arco_de_espinas.png");
            arte.tenso = AssetDatabase.LoadAssetAtPath<Sprite>(Armas + "arma_arco_de_espinas_tenso.png");
            arte.medio = AssetDatabase.LoadAssetAtPath<Sprite>(Armas + "arma_arco_de_espinas_medio.png");
            arte.flecha = AssetDatabase.LoadAssetAtPath<Sprite>(Armas + "flecha_arco.png");
            arte.icono = AssetDatabase.LoadAssetAtPath<Sprite>(Iconos + "icono_arma_arco_de_espinas.png");
            if (nuevo) AssetDatabase.CreateAsset(arte, Ruta);
            EditorUtility.SetDirty(arte);

            AnadirAlMercader(arte.icono);
            AnadirALosAltares(arte.icono);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Armas] Arco de espinas listo: arte {(arte.reposo && arte.tenso && arte.flecha && arte.icono ? "completo" : "INCOMPLETO")}, " +
                      "Mercader 150 cristales, Altares 10 Esencias.");
        }

        private static void Importar(string ruta, float ppu, Vector2 pivote)
        {
            AssetDatabase.ImportAsset(ruta, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(ruta) as TextureImporter;
            if (imp == null) { Debug.LogError($"[Armas] No encuentro {ruta}."); return; }
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            var ajustes = new TextureImporterSettings();
            imp.ReadTextureSettings(ajustes);
            ajustes.spriteAlignment = (int)SpriteAlignment.Custom;
            ajustes.spritePivot = pivote;
            ajustes.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(ajustes);
            if (Mathf.Approximately(ppu, PixelArt.PPU)) SpriteRule.Apply(imp);
            else
            {
                imp.spritePixelsPerUnit = ppu;
                imp.filterMode = FilterMode.Point;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.mipmapEnabled = false;
            }
            imp.SaveAndReimport();
        }

        private static void AnadirAlMercader(Sprite icono)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MerchantCatalog"))
            {
                var cat = AssetDatabase.LoadAssetAtPath<MerchantCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (cat == null) continue;
                MerchantItem item = cat.Find(ArteArco.Id);
                if (item == null)
                {
                    item = new MerchantItem(ArteArco.Id, ArteArco.Nombre, MerchantItemKind.Arma, Descripcion, 150, 70);
                    // Junto a las demás armas (después de la guadaña).
                    int i = cat.items.FindIndex(x => x != null && x.id == "guadana_maldita");
                    cat.items.Insert(i >= 0 ? i + 1 : cat.items.Count, item);
                }
                item.icon = icono;
                EditorUtility.SetDirty(cat);
            }
        }

        private static void AnadirALosAltares(Sprite icono)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ShopCatalog"))
            {
                var cat = AssetDatabase.LoadAssetAtPath<ShopCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (cat == null) continue;
                ShopItem item = cat.Find(ArteArco.Id);
                if (item == null)
                {
                    item = new ShopItem(ArteArco.Id, ArteArco.Nombre, ShopCategory.Armas, Descripcion,
                        "Daño: 8 por flecha\nVelocidad: Media\nAlcance: A distancia\nHits: 70", 10);
                    int i = cat.items.FindIndex(x => x != null && x.id == "guadana_maldita");
                    cat.items.Insert(i >= 0 ? i + 1 : cat.items.Count, item);
                }
                item.icon = icono;
                EditorUtility.SetDirty(cat);
            }
        }
    }
}
