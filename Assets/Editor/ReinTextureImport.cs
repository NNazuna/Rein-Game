using UnityEditor;
using UnityEngine;

namespace Rein.EditorTools
{
    /// <summary>
    /// Gambar baru di Assets/Art atau Assets/rein assets otomatis diimpor sebagai sprite pixel art:
    /// 16 piksel per unit, filter Point, tanpa kompresi. Hanya berlaku saat file pertama kali masuk,
    /// jadi pengaturan yang sudah kamu ubah manual di Inspector tidak ditimpa.
    /// </summary>
    public class ReinTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith("Assets/Art/") && !path.StartsWith("Assets/rein assets/")) return;

            var importer = (TextureImporter)assetImporter;
            if (!importer.importSettingsMissing) return;

            Apply(importer);
        }

        public static void Apply(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
        }

        [MenuItem("Rein/Atur ulang impor gambar terpilih (pixel art 16 PPU)")]
        private static void ApplyToSelection()
        {
            foreach (Object o in Selection.objects)
            {
                string p = AssetDatabase.GetAssetPath(o);
                if (AssetImporter.GetAtPath(p) is TextureImporter ti)
                {
                    Apply(ti);
                    ti.SaveAndReimport();
                }
            }
        }
    }
}
