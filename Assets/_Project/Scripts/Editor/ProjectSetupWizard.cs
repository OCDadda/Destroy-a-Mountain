using System.Collections.Generic;
using System.IO;
using DestroyAMountain.Bootstrap;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mountain;
using DestroyAMountain.Tools;
using DestroyAMountain.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DestroyAMountain.EditorTools
{
    /// <summary>
    /// One-click project setup: URP pipeline asset, materials, data assets (materials, mountains,
    /// tools) and the Main scene with a configured GameBootstrapper. Idempotent: existing assets are kept.
    /// Menu: Destroy a Mountain ▸ Setup Project.
    /// </summary>
    public static class ProjectSetupWizard
    {
        private const string Root = "Assets/_Project";
        private const string Settings = Root + "/Settings";
        private const string MaterialsDir = Root + "/Art/Materials";
        private const string DataDir = Root + "/ScriptableObjects";
        private const string ScenePath = Root + "/Scenes/Main.unity";

        [MenuItem("Destroy a Mountain/Setup Project (URP + Main Scene)", priority = 0)]
        public static void SetupAll()
        {
            ConfigurePlayer();
            SetupUrp();
            var lit = CreateMaterial(MaterialsDir + "/VoxelLit.mat", new[] { "Universal Render Pipeline/Lit", "Standard" }, m =>
            {
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
            });
            var particles = CreateMaterial(MaterialsDir + "/Particles.mat", new[] { "Universal Render Pipeline/Particles/Unlit", "Sprites/Default" }, null);
            var lines = CreateMaterial(MaterialsDir + "/Lines.mat", new[] { "Sprites/Default" }, null);
            var sky = CreateMaterial(MaterialsDir + "/Sky.mat", new[] { "Skybox/Procedural" }, m =>
            {
                if (m.HasProperty("_SunSize")) m.SetFloat("_SunSize", 0.045f);
                if (m.HasProperty("_AtmosphereThickness")) m.SetFloat("_AtmosphereThickness", 0.75f);
                if (m.HasProperty("_SkyTint")) m.SetColor("_SkyTint", new Color(0.45f, 0.62f, 0.95f));
                if (m.HasProperty("_GroundColor")) m.SetColor("_GroundColor", new Color(0.42f, 0.55f, 0.36f));
                if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", 1.3f);
            });

            var database = CreateDataAssets(out var tools, out _, out _);
            CreateMainScene(lit, particles, lines, sky, database, tools);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Done. Open " + ScenePath + " and press Play. If the Input System handler changed, restart the Editor.");
        }

        [MenuItem("Destroy a Mountain/Open Save Folder", priority = 20)]
        public static void OpenSaveFolder()
        {
            Directory.CreateDirectory(SaveController.DefaultDirectory);
            EditorUtility.RevealInFinder(SaveController.DefaultDirectory);
        }

        [MenuItem("Destroy a Mountain/Delete Saves", priority = 21)]
        public static void DeleteSaves()
        {
            if (!EditorUtility.DisplayDialog("Delete saves", "Delete every local save slot?", "Delete", "Cancel")) return;
            if (Directory.Exists(SaveController.DefaultDirectory)) Directory.Delete(SaveController.DefaultDirectory, true);
        }

        // ---------------------------------------------------------------- player / input

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Destroy a Mountain Team";
            PlayerSettings.productName = "Destroy a Mountain";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true; // streams keep running when the window loses focus

            // activeInputHandler: 0 = legacy, 1 = Input System, 2 = both. Not exposed by a public API.
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings != null && settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue == 0)
                {
                    prop.intValue = 2;
                    so.ApplyModifiedProperties();
                    Debug.LogWarning("[Setup] Active input handling set to 'Both'. Restart the Editor to apply.");
                }
            }
        }

        // ---------------------------------------------------------------- URP

        private static void SetupUrp()
        {
            if (GraphicsSettings.defaultRenderPipeline != null)
            {
                Debug.Log("[Setup] A render pipeline is already assigned; keeping it.");
                return;
            }
            EnsureFolder(Settings);
            var rendererPath = Settings + "/DAM_URP_Renderer.asset";
            var assetPath = Settings + "/DAM_URP.asset";

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(renderer);
                urp.shadowDistance = 350f;
                urp.msaaSampleCount = 4;
                urp.supportsHDR = true;
                AssetDatabase.CreateAsset(urp, assetPath);
            }

            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;
            Debug.Log("[Setup] URP asset assigned: " + assetPath);
        }

        // ---------------------------------------------------------------- materials

        private static Material CreateMaterial(string path, string[] shaderNames, System.Action<Material> configure)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = null;
            foreach (var n in shaderNames)
            {
                shader = Shader.Find(n);
                if (shader != null) break;
            }
            if (shader == null)
            {
                Debug.LogWarning("[Setup] No shader found for " + path);
                return null;
            }
            var m = new Material(shader);
            configure?.Invoke(m);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------------------------------------------------------- data assets

        private static MaterialDatabase CreateDataAssets(out List<ToolDefinition> tools, out MountainDefinition training, out MountainDefinition billion)
        {
            EnsureFolder(DataDir + "/Materials");
            EnsureFolder(DataDir + "/Mountains");
            EnsureFolder(DataDir + "/Tools");

            var dbPath = DataDir + "/MaterialDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<MaterialDatabase>(dbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<MaterialDatabase>();
                AssetDatabase.CreateAsset(db, dbPath);
            }
            bool refresh = !db.IsUpToDate;
            if (refresh)
            {
                Debug.LogWarning("[Setup] Data assets are from balance v" + db.defaultsVersion + "; refreshing materials and tools to v" +
                                 MaterialDatabase.CurrentDefaultsVersion + " (custom edits to those assets are replaced).");
                db.materials.Clear();
            }
            if (db.materials.Count == 0)
            {
                foreach (var m in MaterialCatalog.CreateDefault().All)
                {
                    var asset = LoadOrCreate<MaterialDefinition>(DataDir + "/Materials/Material_" + m.Key + ".asset");
                    asset.data = m.Clone();
                    EditorUtility.SetDirty(asset);
                    db.materials.Add(asset);
                }
                db.defaultsVersion = MaterialDatabase.CurrentDefaultsVersion;
                EditorUtility.SetDirty(db);
            }

            training = LoadOrCreate<MountainDefinition>(DataDir + "/Mountains/Mountain_TrainingHill.asset");
            if (training.data.Id != MountainPresets.TrainingHill().Id || training.data.Seed != MountainPresets.TrainingHill().Seed)
            {
                training.data = MountainPresets.TrainingHill();
                EditorUtility.SetDirty(training);
            }
            billion = LoadOrCreate<MountainDefinition>(DataDir + "/Mountains/Mountain_BillionMountain.asset");
            if (billion.data.Id != MountainPresets.BillionMountain().Id)
            {
                billion.data = MountainPresets.BillionMountain();
                EditorUtility.SetDirty(billion);
            }

            tools = new List<ToolDefinition>();
            foreach (var t in ToolCatalog.CreateDefault())
            {
                var asset = LoadOrCreate<ToolDefinition>(DataDir + "/Tools/Tool_" + t.Id + ".asset");
                if (refresh || string.IsNullOrEmpty(asset.data.Id))
                {
                    asset.data = t;
                    EditorUtility.SetDirty(asset);
                }
                tools.Add(asset);
            }
            return db;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        // ---------------------------------------------------------------- scene

        private static void CreateMainScene(Material lit, Material particles, Material lines, Material sky, MaterialDatabase db, List<ToolDefinition> tools)
        {
            EnsureFolder(Root + "/Scenes");
            if (File.Exists(ScenePath))
            {
                Debug.Log("[Setup] Scene already exists, not overwriting: " + ScenePath);
            }
            else
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
                cam.transform.position = new Vector3(48f, 20f, -40f);

                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

                var boot = new GameObject("GameBootstrapper").AddComponent<GameBootstrapper>();
                boot.voxelMaterial = lit;
                boot.particleMaterial = particles;
                boot.lineMaterial = lines;
                boot.skyboxMaterial = sky;
                boot.materialDatabase = db;
                boot.tools = tools;

                if (sky != null) RenderSettings.skybox = sky;
                RenderSettings.sun = sun;
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath)) scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string path)
        {
            path = path.TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
