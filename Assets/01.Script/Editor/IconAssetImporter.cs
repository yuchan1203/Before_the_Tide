using System.Collections.Generic;
using System.IO;
using BeforeTheTide.Data;
using UnityEditor;
using UnityEngine;

namespace BeforeTheTide.Editor
{
    public static class IconAssetImporter
    {
        private const string IconsFolder = "Assets/04.Image/Icons";
        private const string CatalogPath = "Assets/03.Data/VisualAssetCatalog.asset";

        [MenuItem("BeforeTheTide/Import & Bind UI Icons")]
        public static int ImportAndBindIcons()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var catalog = AssetDatabase.LoadAssetAtPath<VisualAssetCatalogSO>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[IconAssetImporter] Catalog not found at {CatalogPath}");
                return 0;
            }

            if (!Directory.Exists(IconsFolder))
            {
                Debug.LogError($"[IconAssetImporter] Folder not found: {IconsFolder}");
                return 0;
            }

            string[] files = Directory.GetFiles(IconsFolder, "icon_*.png", SearchOption.TopDirectoryOnly);
            var list = new List<NamedSprite>(files.Length);

            for (int i = 0; i < files.Length; i++)
            {
                string assetPath = files[i].Replace("\\", "/");
                ConfigureSpriteImporter(assetPath, Vector4.zero, TextureWrapMode.Clamp);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sprite == null) continue;

                string fileName = Path.GetFileNameWithoutExtension(assetPath);
                string id = fileName.StartsWith("icon_") ? fileName.Substring(5) : fileName;
                list.Add(new NamedSprite { Id = id, Sprite = sprite });
            }

            catalog.UiIcons = list.ToArray();

            catalog.SkillTreeBgTile = ImportSpecialSprite($"{IconsFolder}/bg_skill_brick.png", Vector4.zero, TextureWrapMode.Repeat);
            catalog.SkillNodeCompleted = ImportSpecialSprite($"{IconsFolder}/frame_node_completed.png", Vector4.zero, TextureWrapMode.Clamp);
            catalog.SkillNodePurchasable = ImportSpecialSprite($"{IconsFolder}/frame_node_purchasable.png", Vector4.zero, TextureWrapMode.Clamp);
            catalog.SkillNodeUnaffordable = ImportSpecialSprite($"{IconsFolder}/frame_node_unaffordable.png", Vector4.zero, TextureWrapMode.Clamp);
            catalog.SkillNodeLocked = ImportSpecialSprite($"{IconsFolder}/frame_node_locked.png", Vector4.zero, TextureWrapMode.Clamp);
            catalog.SkillRibbonGreen = ImportSpecialSprite($"{IconsFolder}/ribbon_green.png", Vector4.zero, TextureWrapMode.Clamp);
            catalog.SkillRibbonRed = ImportSpecialSprite($"{IconsFolder}/ribbon_red.png", Vector4.zero, TextureWrapMode.Clamp);
            catalog.SkillTooltipFrame = ImportSpecialSprite($"{IconsFolder}/frame_tooltip.png", new Vector4(24f, 24f, 24f, 24f), TextureWrapMode.Clamp);

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return list.Count;
        }

        private static Sprite ImportSpecialSprite(string assetPath, Vector4 border, TextureWrapMode wrapMode)
        {
            if (!File.Exists(assetPath)) return null;
            ConfigureSpriteImporter(assetPath, border, wrapMode);
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void ConfigureSpriteImporter(string assetPath, Vector4 border, TextureWrapMode wrapMode)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; dirty = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; dirty = true; }
            if (importer.wrapMode != wrapMode) { importer.wrapMode = wrapMode; dirty = true; }
            if (importer.spriteBorder != border) { importer.spriteBorder = border; dirty = true; }
            if (dirty) importer.SaveAndReimport();
        }
    }
}
