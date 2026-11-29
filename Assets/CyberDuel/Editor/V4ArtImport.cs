using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CyberDuel.V4;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CyberDuel.Editor
{
    public sealed class V4ArtImport : AssetPostprocessor
    {
        private const string Root = "Assets/CyberDuel/V4/";
        private const string ResourcesDir = Root + "Resources/";
        private const string Media = ResourcesDir + "Media/";
        private const string Originals = "Assets/Art/";
        private static readonly Dictionary<string, string> Sources = new()
        {
            { "Menu_Background", Originals + "Backgrounds/Menu_Background.png" },
            { "WhiteHat_Workstation", Root + "Art/WhiteHat_Workstation_Framed.png" },
            { "BlackHat_Workstation", Originals + "Backgrounds/BlackHat_Workstation.png" },
            { "Aegis_Wallpaper", Originals + "Wallpapers/Aegis_Wallpaper.png" },
            { "Ghost_Wallpaper", Originals + "Wallpapers/Ghost_Wallpaper.png" },
            { "Faction_Emblems_AEGIS", Originals + "Branding/Faction_Emblems_AEGIS.png" },
            { "Faction_Emblems_GHOST", Originals + "Branding/Faction_Emblems_GHOST.png" },
            { "Interference_Overlay", Root + "Art/Interference_Band.png" },
        };

        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(Originals, StringComparison.Ordinal) || assetPath.StartsWith(Root, StringComparison.Ordinal))
                ConfigureTexture((TextureImporter)assetImporter);
        }

        private static bool ConfigureTexture(TextureImporter importer)
        {
            string path = importer.assetPath;
            int maxSize = path.StartsWith(Media + "Icons/") ? 128 :
                path.StartsWith(Media) ? 256 : path.Contains("/Branding/") ? 512 : 2048;
            var compression = path.StartsWith(Media) ? TextureImporterCompression.Uncompressed :
                TextureImporterCompression.CompressedHQ;
            bool differs = importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single || importer.mipmapEnabled ||
                importer.npotScale != TextureImporterNPOTScale.None || importer.maxTextureSize != maxSize ||
                importer.textureCompression != compression || importer.isReadable || !importer.alphaIsTransparency ||
                importer.wrapMode != TextureWrapMode.Clamp;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = compression;
            importer.maxTextureSize = maxSize;
            importer.isReadable = false;
            return differs;
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Media + "Audio/", StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter;
            bool music = Path.GetFileNameWithoutExtension(assetPath) == "ambient";
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = music ? 0.7f : 1f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !music;
        }

        [MenuItem("Cyber Duel/V4/Preparar medios")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            foreach (string directory in new[] { Originals, Root })
            foreach (string path in Directory.GetFiles(directory, "*.png", SearchOption.AllDirectories))
            {
                if (AssetImporter.GetAtPath(path.Replace('\\', '/')) is TextureImporter importer &&
                    ConfigureTexture(importer)) importer.SaveAndReimport();
            }
            const string catalogPath = ResourcesDir + "V4Media.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<MediaCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<MediaCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }
            catalog.Configure(Sources.Select(pair => new MediaCatalog.Picture
            {
                name = pair.Key,
                sprite = Load<Sprite>(pair.Value)
            }).ToArray());
            EditorUtility.SetDirty(catalog);
            if (UnityEngine.Resources.Load<TMP_Settings>("TMP Settings") == null ||
                Shader.Find("TextMeshPro/Mobile/Distance Field") == null)
                throw new InvalidOperationException("Faltan los recursos de TMP. Ejecuta python Tools/art_tmp_essentials.py.");
            PrepareFont("InterUI", "Inter");
            PrepareFont("PlexMono", "Plex");
            foreach (string directory in new[] { "Malware", "Crypto", "Hardware", "Icons" })
                foreach (string path in Directory.GetFiles(Media + directory, "*.png"))
                    Load<Sprite>(path.Replace('\\', '/'));
            foreach (string path in Directory.GetFiles(Media + "Audio"))
                if (!path.EndsWith(".meta")) Load<AudioClip>(path.Replace('\\', '/'));
            AssetDatabase.SaveAssets();
            Debug.Log("Cyber Duel · catálogo de arte, sprites, audio y fuentes TMP preparados");
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("Medio sin importar: " + path);
            return asset;
        }

        private static void PrepareFont(string source, string family)
        {
            string fontPath = Media + "Fonts/" + family + ".asset";
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
            if (fontAsset == null)
            {
                var font = Load<Font>(Media + "Fonts/" + source + ".ttf");
                fontAsset = TMP_FontAsset.CreateFontAsset(font, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024);
                if (fontAsset == null) throw new InvalidOperationException("TMP: " + family);
                fontAsset.name = family;
                AssetDatabase.CreateAsset(fontAsset, fontPath);
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            string required = new string(Enumerable.Range(32, 95).Select(c => (char)c).ToArray())
                + "áéíóúÁÉÍÓÚüÜñÑ¿¡«»·—…";
            fontAsset.TryAddCharacters(required, out string missing);
            if (!string.IsNullOrEmpty(missing))
                throw new InvalidOperationException("Faltan glifos en " + family + ": " + missing);
            EditorUtility.SetDirty(fontAsset);
            EditorUtility.SetDirty(fontAsset.atlasTexture);
        }
    }
}
