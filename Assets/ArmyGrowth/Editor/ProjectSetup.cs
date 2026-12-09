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
            AssetDatabase.SaveAssets();
            Debug.Log("[ArmyGrowth] Project setup complete.");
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

        static bool Build(bool appBundle)
        {
            Setup();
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
