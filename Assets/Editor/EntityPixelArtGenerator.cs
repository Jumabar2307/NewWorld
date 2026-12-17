using System.IO;
using NewWorld.Rendering;
using UnityEditor;
using UnityEngine;

namespace NewWorld.Editor
{
    /// <summary>
    /// Genera el atlas pixel-art base en Assets/Art/Entities/entities_atlas.png siguiendo
    /// el contrato compartido EntityArtLayout para que Mani pueda mejorarlo libremente
    /// sin que se sobrescriba automáticamente.
    /// </summary>
    public static class EntityPixelArtGenerator
    {
        public static Texture2D EnsureAtlasExists(bool forceOverwrite = false)
        {
            Texture2D existing = LoadAtlas();
            bool outdatedDimensions = existing != null &&
                                      (existing.width != EntityArtLayout.AtlasWidth ||
                                       existing.height != EntityArtLayout.AtlasHeight);

            if (forceOverwrite || outdatedDimensions || !File.Exists(EntityArtLayout.AtlasAssetPath))
            {
                string dir = Path.GetDirectoryName(EntityArtLayout.AtlasAssetPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                Texture2D tex = EntityRenderer.BuildDefaultAtlasTexture();
                byte[] png = tex.EncodeToPNG();
                Object.DestroyImmediate(tex);
                File.WriteAllBytes(EntityArtLayout.AtlasAssetPath, png);

                AssetDatabase.Refresh();
                ConfigureAtlasImporter(EntityArtLayout.AtlasAssetPath);
                AssetDatabase.Refresh();
            }

            return LoadAtlas();
        }

        public static Texture2D LoadAtlas()
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(EntityArtLayout.AtlasAssetPath);
        }

        [MenuItem("NewWorld/Regenerate Default Entity Atlas")]
        public static void RegenerateFromMenu()
        {
            EnsureAtlasExists(forceOverwrite: true);
            Debug.Log("[NewWorld] Atlas base de criaturas regenerado en Assets/Art/Entities/entities_atlas.png.");
        }

        private static void ConfigureAtlasImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }
    }
}
