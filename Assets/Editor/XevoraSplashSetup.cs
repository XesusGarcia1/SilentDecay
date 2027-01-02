#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace SilentDecay.EditorTools
{
    /// <summary>
    /// Configura automáticamente el Splash Screen nativo de Unity 6 (PC y Android):
    /// Primero muestra el logo de Unity sobre fondo negro puro y luego el logo de Xevora Game Studio.
    /// </summary>
    [InitializeOnLoad]
    public static class XevoraSplashSetup
    {
        private const string LogoAssetPath = "Assets/Resources/Texturas/UI/XevoraGameStudio_Logo.png";

        static XevoraSplashSetup()
        {
            EditorApplication.delayCall += EnsureSplashConfiguredOnce;
        }

        private static void EnsureSplashConfiguredOnce()
        {
            // Solo auto-configura si aún no hay logos propios configurados
            var existing = PlayerSettings.SplashScreen.logos;
            if (existing != null && existing.Length > 0)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    if (existing[i].logo != null && existing[i].logo.name == "XevoraGameStudio_Logo")
                        return;
                }
            }

            ApplyXevoraSplashScreen(silent: true);
        }

        [MenuItem("Tools/Silent Decay/Configurar Splash Xevora Game Studio")]
        public static void ApplyFromMenu()
        {
            ApplyXevoraSplashScreen(silent: false);
        }

        private static void ApplyXevoraSplashScreen(bool silent)
        {
            TextureImporter importer = AssetImporter.GetAtPath(LogoAssetPath) as TextureImporter;
            if (importer == null)
            {
                if (!silent)
                    Debug.LogWarning("[XevoraSplashSetup] No se encontró el logo en: " + LogoAssetPath);
                return;
            }

            bool needsReimport = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                needsReimport = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                needsReimport = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                needsReimport = true;
            }
            if (needsReimport)
            {
                importer.SaveAndReimport();
            }

            Sprite logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoAssetPath);
            if (logoSprite == null)
            {
                if (!silent)
                    Debug.LogWarning("[XevoraSplashSetup] No se pudo cargar el Sprite desde: " + LogoAssetPath);
                return;
            }

            // Secuencia nativa PC + Android: primero Made with Unity (blanco sobre negro), luego Xevora Game Studio
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = true;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.backgroundColor = Color.black;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            PlayerSettings.SplashScreen.overlayOpacity = 1f;
            PlayerSettings.SplashScreen.logos = new[]
            {
                PlayerSettings.SplashScreenLogo.Create(2.8f, logoSprite)
            };

            AssetDatabase.SaveAssets();

            if (!silent)
            {
                Debug.Log("[XevoraSplashSetup] Splash Screen configurado: Unity -> Xevora Game Studio (2.8s) en PC y Android.");
            }
        }
    }
}
#endif
