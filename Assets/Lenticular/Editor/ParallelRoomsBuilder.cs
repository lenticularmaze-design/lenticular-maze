using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular.EditorTools
{
    /// <summary>
    /// Builds the ParallelRooms scene shell: lighting, the nine dimensions (numbered 1-9) as empty
    /// layers, the player and third-person camera, the HUD, the title screen, and the few assets
    /// the game needs (shaders, start/goal glow, lenticular overlay).
    /// Everything else happens at runtime: <see cref="MazeWorld"/> generates the mazes, colours
    /// them from the chosen palette, applies the chosen maze skin (None or Castle) and builds the
    /// chosen runner. Re-run from the menu any time.
    /// </summary>
    public static class ParallelRoomsBuilder
    {
        const string ScenePath = "Assets/Scenes/ParallelRooms.unity";
        const string MaterialFolder = "Assets/Lenticular/Materials";

        const float CellSize = 3f;        // metres per cell
        const float WallHeight = 3f;
        const float WallThickness = 0.3f;

        // The nine dimensions, in number order, with starting names/colours (the Classic palette);
        // recoloured at runtime. Each gets its own layer (Universe_<name>).
        static readonly (string name, Color color)[] Universes =
        {
            ("Red",    new Color(0.85f, 0.15f, 0.15f)),
            ("Blue",   new Color(0.15f, 0.35f, 0.90f)),
            ("Green",  new Color(0.15f, 0.70f, 0.25f)),
            ("Yellow", new Color(0.95f, 0.82f, 0.15f)),
            ("Orange", new Color(0.95f, 0.50f, 0.10f)),
            ("Purple", new Color(0.55f, 0.20f, 0.80f)),
            ("Cyan",   new Color(0.10f, 0.75f, 0.85f)),
            ("Pink",   new Color(0.95f, 0.45f, 0.70f)),
            ("Silver", new Color(0.82f, 0.82f, 0.86f)),
        };

        /// <summary>
        /// Adds any missing dimensions (up to nine) to the open scene's dimension list, each with
        /// its own layer and empty root, without rebuilding anything else. Saves the scene.
        /// </summary>
        [MenuItem("Lenticular/Add Missing Dimensions To Scene")]
        public static string AddMissingDimensions()
        {
            var manager = Object.FindAnyObjectByType<UniverseManager>();
            if (manager == null) return "No UniverseManager in the open scene.";
            var list = new List<UniverseManager.Universe>(manager.universes);
            int added = 0;
            for (int i = list.Count; i < Universes.Length; i++)
            {
                var (name, color) = Universes[i];
                int layer = EnsureLayer($"Universe_{name}");
                var root = new GameObject($"Universe_{name}") { layer = layer };
                root.transform.SetParent(manager.transform, false);
                list.Add(new UniverseManager.Universe { name = name, color = color, root = root, layer = layer });
                added++;
            }
            if (added == 0) return $"Scene already has {list.Count} dimensions.";
            Undo.RecordObject(manager, "Add dimensions");
            manager.universes = list.ToArray();
            EditorUtility.SetDirty(manager);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            EditorSceneManager.SaveScene(manager.gameObject.scene);
            return $"Added {added} dimensions (now {list.Count}); scene saved.";
        }

        [MenuItem("Lenticular/Build Parallel Rooms Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        /// <summary>No-dialog entry point for automation; refuses to discard unsaved scene edits.</summary>
        public static string BuildFromCli()
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    return "Refused: an open scene has unsaved changes.";
            BuildScene();
            return $"Built {ScenePath}";
        }

        static void BuildScene()
        {
            EnsureFolder("Assets", "Lenticular");
            EnsureFolder("Assets/Lenticular", "Materials");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting: one sun plus bright flat ambient so corridors aren't dark.
            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.85f, 0.85f, 0.85f);

            // Universes: empty roots on their own layers; MazeWorld fills and colours them at runtime.
            var manager = new GameObject("Universes").AddComponent<UniverseManager>();
            manager.universes = new UniverseManager.Universe[Universes.Length];
            for (int i = 0; i < Universes.Length; i++)
            {
                var (name, color) = Universes[i];
                int layer = EnsureLayer($"Universe_{name}");
                var root = new GameObject($"Universe_{name}") { layer = layer };
                root.transform.SetParent(manager.transform, false);
                manager.universes[i] = new UniverseManager.Universe
                {
                    name = name, color = color, root = root, layer = layer,
                };
            }

            // Player (its look, the "runner", is built at runtime from the saved choice).
            int playerLayer = EnsureLayer("Player");
            var player = new GameObject("Player") { layer = playerLayer };

            // Third-person camera: its own object, following the player from behind.
            var cam = new GameObject("Main Camera") { tag = "MainCamera", layer = playerLayer };
            var camera = cam.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 60f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.07f, 0.1f);
            cam.AddComponent<AudioListener>();
            var follow = cam.AddComponent<ThirdPersonCamera>();
            follow.target = player.transform;
            follow.universes = manager;
            cam.transform.position = new Vector3(0f, follow.height, -follow.distance);
            cam.transform.LookAt(new Vector3(0f, follow.lookHeight, follow.lookAhead));

            var shift = cam.AddComponent<LenticularTransition>();
            shift.mainCamera = camera;
            shift.shiftMaterial = GetShiftMaterial();
            manager.viewCamera = camera;
            manager.transition = shift;

            int allUniverses = 0;
            foreach (var u in manager.universes) allUniverses |= 1 << u.layer;
            camera.cullingMask = ~allUniverses | (1 << manager.universes[0].layer);

            var mover = player.AddComponent<CardinalMover>();
            mover.universes = manager;
            player.AddComponent<DimensionShifter>(); // shift keys -> N/E/S/W universes

            var goal = new GameObject("MazeGoal").AddComponent<MazeGoal>();
            goal.mover = mover;
            goal.universes = manager;

            var hud = new GameObject("HUD").AddComponent<MazeHud>();
            hud.universes = manager;
            hud.mover = mover;
            hud.goal = goal;

            // Runtime maze generator + look (palette, maze skin, runner).
            var world = new GameObject("MazeWorld").AddComponent<MazeWorld>();
            world.universes = manager;
            world.mover = mover;
            world.goal = goal;
            world.hud = hud;
            world.litShader = Shader.Find("Universal Render Pipeline/Lit");
            world.watercolorShader = Shader.Find("Lenticular/Watercolor");
            if (world.watercolorShader == null)
                throw new System.InvalidOperationException("Shader 'Lenticular/Watercolor' not found; let the project finish importing and rebuild.");
            world.auraShader = Shader.Find("Lenticular/WispAura");
            if (world.auraShader == null)
                throw new System.InvalidOperationException("Shader 'Lenticular/WispAura' not found; let the project finish importing and rebuild.");
            world.cellSize = CellSize;
            world.wallHeight = WallHeight;
            world.wallThickness = WallThickness;
            world.startMaterial = GetGlowMaterial("Marker_Start", new Color(0.35f, 1f, 0.55f), 1.6f);
            world.goalMaterial = GetGlowMaterial("Marker_Goal", new Color(1f, 0.82f, 0.2f), 2.5f);

            // Title screen: shown on start; Start builds a maze with the chosen settings.
            var title = new GameObject("TitleScreen").AddComponent<TitleScreen>();
            title.world = world;
            title.followCamera = follow;

            // Music: the home loop and one lofi loop per maze skin.
            var music = new GameObject("Music").AddComponent<MusicDirector>();
            music.world = world;
            music.title = title;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AddToBuildSettings(ScenePath);
            Debug.Log($"[Lenticular] Built {ScenePath} (mazes are generated when you press Play)");
        }

        // ---------------- Helpers ----------------

        static Material GetGlowMaterial(string name, Color color, float intensity)
        {
            var mat = GetMaterial(name, color);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.SetColor("_EmissionColor", color * intensity);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetMaterial(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            color.a = 1f;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetShiftMaterial()
        {
            string path = $"{MaterialFolder}/LenticularShift.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            var shader = Shader.Find("Lenticular/ShiftOverlay");
            if (shader == null)
                throw new System.InvalidOperationException("Shader 'Lenticular/ShiftOverlay' not found; let the project finish importing and rebuild.");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>Returns the index of a named layer, adding it to the first free user slot if needed.</summary>
        static int EnsureLayer(string layerName)
        {
            int existing = LayerMask.NameToLayer(layerName);
            if (existing >= 0) return existing;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var slot = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = layerName;
                    tagManager.ApplyModifiedPropertiesWithoutUndo();
                    return i;
                }
            }
            throw new System.InvalidOperationException($"No free layer slot for '{layerName}'.");
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
                AssetDatabase.CreateFolder(parent, child);
        }

        static void AddToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes;
            foreach (var s in scenes)
                if (s.path == path) return;
            var list = new List<EditorBuildSettingsScene>(scenes) { new EditorBuildSettingsScene(path, true) };
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
