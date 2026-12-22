using System;
using UnityEditor;
using UnityEngine;

namespace DeviceForge.EditorTools
{
    /// <summary>
    /// Import settings for the rendered pictures (Art/Resources/DFArt/&lt;group&gt;/*.png, docs/VISUAL.md §1.5), so that no .meta
    /// file has to be edited by hand. Icons, parts, research and people are shown much smaller than they are drawn: they get
    /// mipmaps and trilinear filtering, or they shimmer. Scenes are shown near their size: no mipmaps.
    /// Raise <see cref="GetVersion"/> when a rule changes; Unity then imports the pictures again.
    /// </summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        private const string Root = "Assets/DeviceForge/Art/Resources/DFArt/";

        private const string LabRoot = "Assets/DeviceForge/Client/Lab/Resources/DFArt/";   // the people in the lab

        public override uint GetVersion() { return 2; }

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            string root = path.StartsWith(Root, StringComparison.Ordinal) ? Root : path.StartsWith(LabRoot, StringComparison.Ordinal) ? LabRoot : null;
            if (root == null) return;
            string rest = path.Substring(root.Length);
            int slash = rest.IndexOf('/');
            if (slash < 0) return;
            string group = rest.Substring(0, slash), name = rest.Substring(slash + 1);
            bool scene = group == "scenes";
            if (!scene && group != "icons" && group != "parts" && group != "research" && group != "people" && group != "lab") return;
            // backdrops and rooms are soft and lie behind everything: half the memory
            bool soft = scene && (name.StartsWith("bg_", StringComparison.Ordinal) || name.StartsWith("room_", StringComparison.Ordinal));
            int max = scene ? 2048 : 512;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;   // bleeds the edge colour outwards: no dark rim when scaled
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.isReadable = false;
            ti.mipmapEnabled = !scene;
            ti.streamingMipmaps = false;
            ti.filterMode = scene ? FilterMode.Bilinear : FilterMode.Trilinear;
            ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            ti.anisoLevel = 1;
            ti.maxTextureSize = max;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.crunchedCompression = false;

            var astc = soft ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6;
            Platform(ti, "iPhone", max, astc);
            Platform(ti, "Android", max, astc);
            // block compression on Windows needs sides that divide by 4; every size in the asset list does
            Platform(ti, "Standalone", max, TextureImporterFormat.BC7);
        }

        private static void Platform(TextureImporter ti, string platform, int max, TextureImporterFormat format)
        {
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = platform, overridden = true, maxTextureSize = max, format = format,
                textureCompression = TextureImporterCompression.CompressedHQ, compressionQuality = 50,
            });
        }
    }
}
