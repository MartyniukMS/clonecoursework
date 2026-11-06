using UnityEditor;
using UnityEngine;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Налаштування імпорту моделей і текстур музею (Assets/Museum/...).
    /// </summary>
    public class MuseumModelPostprocessor : AssetPostprocessor
    {
        const string Root = "Assets/Museum/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root + "Models/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.bakeAxisConversion = true;
            mi.useFileScale = true;
            mi.globalScale = 1f;
            mi.preserveHierarchy = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.importBlendShapes = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = false;
            mi.addCollider = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.generateSecondaryUV = false;
            mi.optimizeMeshPolygons = true;
            mi.optimizeMeshVertices = true;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var ti = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);

            if (assetPath.StartsWith(Root + "Textures/UI/"))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                if (file.StartsWith("RoundedRect")) ti.spriteBorder = new Vector4(30, 30, 30, 30);
                return;
            }

            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;

            if (file.EndsWith("_Normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (file.EndsWith("_Occlusion") || file.EndsWith("_Mask"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
            }

            if (assetPath.StartsWith(Root + "Textures/Paintings/"))
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.anisoLevel = 8;
            }
            else if (assetPath.StartsWith(Root + "Models/"))
            {
                ti.maxTextureSize = 2048;
            }
            else if (assetPath.StartsWith(Root + "Textures/Generated/"))
            {
                ti.wrapMode = file.StartsWith("Halo") || file.StartsWith("Glow") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.maxTextureSize = 1024;
                if (file.StartsWith("Halo") || file.StartsWith("Glow")) ti.alphaIsTransparency = true;
            }
        }
    }
}
