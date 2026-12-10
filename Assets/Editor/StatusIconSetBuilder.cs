using System;
using System.Collections.Generic;
using System.IO;
using GARA.Characters;
using GARA.Combat;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace GARA.EditorTools
{
    // Fills the StatusIconSet from UI/StatusIcons: each <StatusEffectKind>.png
    // is imported as a sprite, and its main colour (the most common strong
    // hue) becomes the status's tint. Colours already edited by hand are
    // kept unless the icon changed. The icons are also packed into a
    // TextMeshPro sprite asset (one sprite per kind) for inline text, along
    // with the inline-only icons in Moods (each <name>.png, e.g. Joy).
    public static class StatusIconSetBuilder
    {
        private const string Folder = "Assets/MainGame/UI/StatusIcons";
        private const string AssetPath = Folder + "/StatusIcons.asset";
        private const string TextAtlasPath = Folder + "/Text/StatusIconsText.png";
        private const string TextSpritesPath = Folder + "/Text/StatusIconsText.asset";
        private const string MoodsFolder = Folder + "/Moods";
        private const int TextIconSize = 128;

        [MenuItem("GARA/Characters/Rebuild Status Icons")]
        public static void Rebuild()
        {
            var set = AssetDatabase.LoadAssetAtPath<StatusIconSet>(AssetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<StatusIconSet>();
                AssetDatabase.CreateAsset(set, AssetPath);
            }

            Undo.RecordObject(set, "Rebuild Status Icons");
            var missing = 0;
            foreach (StatusEffectKind kind in Enum.GetValues(typeof(StatusEffectKind)))
            {
                var path = $"{Folder}/{kind}.png";
                if (!File.Exists(path))
                {
                    missing++;
                    continue;
                }

                ImportAsSprite(path);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                var entry = set.entries.Find(each => each.kind == kind);
                if (entry == null)
                {
                    entry = new StatusIconSet.Entry { kind = kind };
                    set.entries.Add(entry);
                }

                if (entry.icon != sprite || entry.color == Color.white)
                {
                    entry.icon = sprite;
                    entry.color = MainColourOf(sprite.texture);
                }
            }

            set.entries.Sort((a, b) => a.kind.CompareTo(b.kind));
            CollectTextIcons(set);
            set.textSprites = BuildTextSprites(set);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Selection.activeObject = set;
            Debug.Log($"Status icons rebuilt: {set.entries.Count} icons, {missing} statuses have no icon in {Folder}.", set);
        }

        // Every <name>.png in Moods becomes an inline icon of that name.
        private static void CollectTextIcons(StatusIconSet set)
        {
            set.textIcons.Clear();
            if (!Directory.Exists(MoodsFolder))
            {
                return;
            }

            foreach (var path in Directory.GetFiles(MoodsFolder, "*.png"))
            {
                var assetPath = path.Replace('\\', '/');
                ImportAsSprite(assetPath);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sprite != null)
                {
                    set.textIcons.Add(new StatusIconSet.TextIcon { name = Path.GetFileNameWithoutExtension(path), icon = sprite });
                }
            }

            set.textIcons.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        // Packs every icon into one atlas and maps each to a sprite named
        // after its kind. Glyphs have no point size of their own, so TMP sizes
        // them to the font's ascent line.
        private static TMP_SpriteAsset BuildTextSprites(StatusIconSet set)
        {
            var icons = new List<Texture2D>();
            var names = new List<string>();
            foreach (var entry in set.entries)
            {
                if (entry.icon != null)
                {
                    icons.Add(ReadTexture(entry.icon.texture));
                    names.Add(entry.kind.ToString());
                }
            }

            foreach (var textIcon in set.textIcons)
            {
                if (textIcon.icon != null && !string.IsNullOrEmpty(textIcon.name))
                {
                    icons.Add(ReadTexture(textIcon.icon.texture));
                    names.Add(textIcon.name);
                }
            }

            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var rects = atlas.PackTextures(icons.ToArray(), 2, 2048);
            Directory.CreateDirectory(Path.GetDirectoryName(TextAtlasPath)!);
            File.WriteAllBytes(TextAtlasPath, atlas.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(atlas);
            foreach (var icon in icons)
            {
                UnityEngine.Object.DestroyImmediate(icon);
            }

            AssetDatabase.ImportAsset(TextAtlasPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(TextAtlasPath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(TextAtlasPath);

            var sprites = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(TextSpritesPath);
            if (sprites == null)
            {
                sprites = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                AssetDatabase.CreateAsset(sprites, TextSpritesPath);
                var material = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "StatusIconsText Material" };
                AssetDatabase.AddObjectToAsset(material, sprites);
                sprites.material = material;

                // Without a version TMP "upgrades" the asset, wiping its tables.
                var so = new SerializedObject(sprites);
                so.FindProperty("m_Version").stringValue = "1.1.0";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            sprites.spriteSheet = sheet;
            sprites.material.SetTexture(ShaderUtilities.ID_MainTex, sheet);
            sprites.spriteGlyphTable.Clear();
            sprites.spriteCharacterTable.Clear();
            for (var i = 0; i < names.Count; i++)
            {
                var rect = rects[i];
                var x = Mathf.RoundToInt(rect.x * sheet.width);
                var y = Mathf.RoundToInt(rect.y * sheet.height);
                var w = Mathf.RoundToInt(rect.width * sheet.width);
                var h = Mathf.RoundToInt(rect.height * sheet.height);
                var metrics = new GlyphMetrics(w, h, 0f, h * 0.85f, w * 1.1f);
                var glyph = new TMP_SpriteGlyph((uint)i, metrics, new GlyphRect(x, y, w, h), 1f, 0);
                sprites.spriteGlyphTable.Add(glyph);
                sprites.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, sprites, glyph) { name = names[i] });
            }

            sprites.UpdateLookupTables();
            EditorUtility.SetDirty(sprites);
            return sprites;
        }

        // A readable copy, scaled to TextIconSize.
        private static Texture2D ReadTexture(Texture2D texture)
        {
            var target = RenderTexture.GetTemporary(TextIconSize, TextIconSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            var copy = new Texture2D(TextIconSize, TextIconSize, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, TextIconSize, TextIconSize), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return copy;
        }

        private static void ImportAsSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && !importer.mipmapEnabled)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = 128f;
            importer.SaveAndReimport();
        }

        // Opaque, saturated pixels vote for their hue (weighted by how vivid
        // they are); the winning hue's pixels are averaged. Greyish icons
        // fall back to their plain average.
        private static Color MainColourOf(Texture2D texture)
        {
            var pixels = ReadPixels(texture);
            const int bins = 24;
            var weight = new float[bins];
            var sum = new Vector3[bins];
            var plain = Vector3.zero;
            var plainWeight = 0f;

            foreach (var pixel in pixels)
            {
                if (pixel.a < 0.5f)
                {
                    continue;
                }

                Color.RGBToHSV(pixel, out var h, out var s, out var v);
                plain += new Vector3(pixel.r, pixel.g, pixel.b);
                plainWeight++;
                var vivid = s * v;
                if (s < 0.25f || v < 0.25f)
                {
                    continue;
                }

                var bin = Mathf.Min(bins - 1, (int)(h * bins));
                weight[bin] += vivid;
                sum[bin] += new Vector3(pixel.r, pixel.g, pixel.b) * vivid;
            }

            var best = 0;
            for (var i = 1; i < bins; i++)
            {
                if (weight[i] > weight[best])
                {
                    best = i;
                }
            }

            Vector3 rgb;
            if (weight[best] > plainWeight * 0.05f)
            {
                rgb = sum[best] / weight[best];
            }
            else
            {
                rgb = plainWeight > 0f ? plain / plainWeight : Vector3.one;
            }

            // Brighten to full value so the tint reads on additive/alpha VFX.
            Color.RGBToHSV(new Color(rgb.x, rgb.y, rgb.z), out var hue, out var sat, out _);
            return Color.HSVToRGB(hue, sat, 1f);
        }

        // Through a RenderTexture, so the texture needn't be readable.
        private static Color[] ReadPixels(Texture2D texture)
        {
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            var pixels = copy.GetPixels();
            UnityEngine.Object.DestroyImmediate(copy);
            return pixels;
        }
    }
}
