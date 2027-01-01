using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArmyGrowth.EditorTools
{
    /// <summary>
    /// One-click project configuration and Android builds.
    /// Menu: Army Growth/1. Setup Project, 2. Build Android APK, 3. Build Android App Bundle.
    /// Command line: -executeMethod ArmyGrowth.EditorTools.ProjectSetup.BuildApkCommandLine
    /// </summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/ArmyGrowth/Scenes/Main.unity";
        const string MaterialsFolder = "Assets/ArmyGrowth/Resources/Materials";
        const string ApkPath = "Builds/Android/ArmyGrowth.apk";
        const string AabPath = "Builds/Android/ArmyGrowth.aab";
        const string PackageId = "com.baniantreee.armygrowth";

        static readonly (string asset, string shader)[] SharedMaterials =
        {
            ("AGLit", "ArmyGrowth/Lit"),
            ("AGAdditive", "ArmyGrowth/Additive"),
            ("AGTransparent", "ArmyGrowth/Transparent"),
        };

        [MenuItem("Army Growth/1. Setup Project", priority = 1)]
        public static void Setup()
        {
            ConfigurePlayer();
            ConfigureGraphics();
            EnsureMaterials();
            EnsureScene();
            EnsureIconsAndSplash();
            AssetDatabase.SaveAssets();
            Debug.Log("[ArmyGrowth] Project setup complete.");
        }

        // ------------------------------------------------------------------ icon and splash

        const string IconFolder = "Assets/ArmyGrowth/Art/Icons";

        /// <summary>Generates the icon PNGs (if missing), assigns the default and Android adaptive icons, and brands the splash.</summary>
        static void EnsureIconsAndSplash()
        {
            Directory.CreateDirectory(IconFolder);
            var full = WriteIcon("Icon_Full.png", IconArt.Layer.Full, 1024);
            var bg = WriteIcon("Icon_AdaptiveBackground.png", IconArt.Layer.Background, 432);
            var fg = WriteIcon("Icon_AdaptiveForeground.png", IconArt.Layer.Foreground, 432);
            WriteIcon("Splash_Emblem.png", IconArt.Layer.Foreground, 512, sprite: true);

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
#if UNITY_ANDROID
            // Unity 6.6+ supports only adaptive launcher icons on Android (legacy/round kinds were removed).
            var adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive);
            foreach (var icon in adaptive) icon.SetTextures(bg, fg);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, UnityEditor.Android.AndroidPlatformIconKind.Adaptive, adaptive);
#endif
            // Splash: brand navy, our emblem, and the "Made with Unity" logo Unity Personal requires.
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.03f, 0.07f, 0.18f);
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/Splash_Emblem.png");
            if (sprite != null) PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(1.6f, sprite) };
        }

        static Texture2D WriteIcon(string file, IconArt.Layer layer, int size, bool sprite = false)
        {
            string path = $"{IconFolder}/{file}";
            if (!File.Exists(path))
            {
                var tex = IconArt.ToTexture(IconArt.Render(size, layer), size);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            if (AssetImporter.GetAtPath(path) is TextureImporter imp)
            {
                bool dirty = false;
                var want = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
                if (imp.textureType != want) { imp.textureType = want; dirty = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Writes every synthesised sound effect and music loop to Exports/Audio as 16-bit WAV.</summary>
        [MenuItem("Army Growth/Export Sound Effects (WAV)", priority = 40)]
        public static void ExportAudio()
        {
            const string dir = "Exports/Audio";
            Directory.CreateDirectory(dir);
            foreach (ArmyGrowth.Sfx s in System.Enum.GetValues(typeof(ArmyGrowth.Sfx)))
                File.WriteAllBytes($"{dir}/{s}.wav", ArmyGrowth.SfxSynth.ToWav(ArmyGrowth.SfxSynth.Generate(s)));
            foreach (ArmyGrowth.MusicTrack t in System.Enum.GetValues(typeof(ArmyGrowth.MusicTrack)))
                File.WriteAllBytes($"{dir}/Music_{t}.wav", ArmyGrowth.SfxSynth.ToWav(ArmyGrowth.SfxSynth.Music(t)));
            Debug.Log($"[ArmyGrowth] Exported audio to {Path.GetFullPath(dir)}");
        }

        public static void ExportAudioCommandLine()
        {
            ExportAudio();
            EditorApplication.Exit(0);
        }

        [MenuItem("Army Growth/2. Build Android APK", priority = 20)]
        public static void BuildApkMenu() => Build(false);

        [MenuItem("Army Growth/3. Build Android App Bundle (Play Store)", priority = 21)]
        public static void BuildAabMenu() => Build(true);

        /// <summary>Entry point for build_apk.sh. Exits Unity with 0 on success, 1 on failure.</summary>
        /// <summary>Entry point for build_aab.sh (Play Store bundle).</summary>
        public static void BuildAabCommandLine()
        {
            bool ok;
            try { ok = Build(true); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BuildApkCommandLine()
        {
            bool ok;
            try { ok = Build(false); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Development build for macOS in a portrait window, used to play-test and screenshot the game
        /// on this Mac (see AutoPilot for the -ag-* flags). Not a shipping target.
        /// </summary>
        public static void BuildMacCommandLine()
        {
            bool ok;
            try
            {
                Setup();
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 540;
                PlayerSettings.defaultScreenHeight = 1170;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = true;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = "Builds/Mac/ArmyGrowth.app",
                    target = BuildTarget.StandaloneOSX,
                    options = BuildOptions.Development
                });
                Debug.Log($"[ArmyGrowth] Mac build {report.summary.result}, {report.summary.totalErrors} errors");
                ok = report.summary.result == BuildResult.Succeeded;
            }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void ConfigurePlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Baniantreee Games";
            PlayerSettings.productName = "Army Growth";
            PlayerSettings.SetApplicationIdentifier(android, PackageId);
            PlayerSettings.bundleVersion = ArmyGrowth.GameConfig.Version;
            PlayerSettings.Android.bundleVersionCode = 1;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.colorSpace = ColorSpace.Gamma; // cheapest on low-end GPUs; art is tuned for it
            PlayerSettings.muteOtherAudioSources = false;
            PlayerSettings.gcIncremental = true; // spread GC work over frames instead of one long pause
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
            PlayerSettings.Android.renderOutsideSafeArea = true; // full screen; the UI keeps to Screen.safeArea itself
            PlayerSettings.Android.forceInternetPermission = true; // Arena (Firebase REST) and automatic updates
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly; // http only for the local emulators in dev builds
            PlayerSettings.Android.bundleVersionCode = VersionCode;

            // The game uses the classic Input Manager (Input.GetTouch / Escape for the back button).
            SetSerialized("ProjectSettings/ProjectSettings.asset", "activeInputHandler", 0);

            // Fully offline: no Unity cloud services (analytics, diagnostics, purchasing) are used.
            SetSerialized("ProjectSettings/UnityConnectSettings.asset", "m_Enabled", 0);
        }

        static void ConfigureGraphics()
        {
            // Materials are created at runtime from code paths too, so keep every instancing variant.
            SetSerialized("ProjectSettings/GraphicsSettings.asset", "m_InstancingStripping", 2);
            QualitySettings.shadows = ShadowQuality.Disable; // blob shadows are drawn by the game
            QualitySettings.antiAliasing = 2;
        }

        static void SetSerialized(string assetPath, string property, int value)
        {
            var objects = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (objects == null || objects.Length == 0) { Debug.LogWarning($"[ArmyGrowth] {assetPath} not found."); return; }
            var so = new SerializedObject(objects[0]);
            var p = so.FindProperty(property);
            if (p == null) { Debug.LogWarning($"[ArmyGrowth] {property} not found in {assetPath}."); return; }
            p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureMaterials()
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder("Assets/ArmyGrowth/Resources", "Materials");

            foreach (var (asset, shaderName) in SharedMaterials)
            {
                string path = $"{MaterialsFolder}/{asset}.mat";
                var shader = Shader.Find(shaderName);
                if (shader == null) { Debug.LogError($"[ArmyGrowth] Shader {shaderName} failed to compile."); continue; }
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = shader;
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>Play Store version code: must increase with every upload (1.0.0 → 1, 1.1.0 → 2, 1.2.0 → 3).</summary>
        const int VersionCode = 3;

        /// <summary>
        /// Release signing comes from environment variables so no password is ever stored in the
        /// project: AG_KEYSTORE (path to .keystore), AG_KEYSTORE_PASS, AG_KEY_ALIAS, AG_KEY_PASS.
        /// Without them the build is signed with Unity's debug key (fine for testing, not for Play).
        /// </summary>
        static bool ConfigureSigning()
        {
            string ks = System.Environment.GetEnvironmentVariable("AG_KEYSTORE");
            string ksPass = System.Environment.GetEnvironmentVariable("AG_KEYSTORE_PASS");
            string alias = System.Environment.GetEnvironmentVariable("AG_KEY_ALIAS");
            string keyPass = System.Environment.GetEnvironmentVariable("AG_KEY_PASS");
            bool release = !string.IsNullOrEmpty(ks) && File.Exists(ks) && !string.IsNullOrEmpty(alias);
            PlayerSettings.Android.useCustomKeystore = release;
            if (release)
            {
                PlayerSettings.Android.keystoreName = ks;
                PlayerSettings.Android.keystorePass = ksPass ?? "";
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = keyPass ?? ksPass ?? "";
            }
            Debug.Log(release ? $"[ArmyGrowth] Signing with release key '{alias}'." : "[ArmyGrowth] No AG_KEYSTORE set: signing with the debug key (not uploadable to Google Play).");
            return release;
        }

        static bool Build(bool appBundle)
        {
            Setup();
            ConfigureSigning();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = appBundle;

            string output = appBundle ? AabPath : ApkPath;
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });

            var s = report.summary;
            Debug.Log($"[ArmyGrowth] Build {s.result}: {output} ({s.totalSize / (1024f * 1024f):0.0} MB, {s.totalErrors} errors, {s.totalTime})");
            return s.result == BuildResult.Succeeded;
        }
    }
}
