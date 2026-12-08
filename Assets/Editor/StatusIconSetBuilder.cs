using System;
using System.IO;
using GARA.Characters;
using GARA.Combat;
using UnityEditor;
using UnityEngine;

namespace GARA.EditorTools
{
    // Fills the StatusIconSet from UI/StatusIcons: each <StatusEffectKind>.png
    // is imported as a sprite, and its main colour (the most common strong
    // hue) becomes the status's tint. Colours already edited by hand are
    // kept unless the icon changed.
    public static class StatusIconSetBuilder
    {
        private const string Folder = "Assets/MainGame/UI/StatusIcons";
        private const string AssetPath = Folder + "/StatusIcons.asset";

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
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Selection.activeObject = set;
            Debug.Log($"Status icons rebuilt: {set.entries.Count} icons, {missing} statuses have no icon in {Folder}.", set);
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
