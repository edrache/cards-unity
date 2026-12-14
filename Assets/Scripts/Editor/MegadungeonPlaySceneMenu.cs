using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace OsrDungeon.EditorTools
{
    /// <summary>
    /// Creates (or opens) a playable megadungeon scene: a copy of the OSR prototype with the
    /// hand-authored room removed and a <see cref="GeneratedDungeon"/> that builds the level on Play.
    /// </summary>
    public static class MegadungeonPlaySceneMenu
    {
        private const string SourcePath = "Assets/Scenes/OSRPrototype.unity";
        private const string ScenePath = "Assets/Scenes/MegadungeonPlay.unity";
        private const string TilePath = "Assets/OSRPrototype/Tiles/";

        // Children of the "Dungeon" root that the generated level still needs.
        private static readonly string[] KeptDungeonChildren = { "Dungeon Grid", "Pole Contact Feedback", "Loose Ten-foot Pole" };

        [MenuItem("OSR/Open Megadungeon Play Scene")]
        public static void OpenPlayScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                if (!AssetDatabase.CopyAsset(SourcePath, ScenePath))
                {
                    Debug.LogError($"Could not copy {SourcePath} to {ScenePath}.");
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!Configure(scene))
                    return;

                EditorSceneManager.SaveScene(scene);
                AddToBuildSettings();
                Debug.Log($"Created {ScenePath}. Press Play to explore a new megadungeon; change the seed on the 'Dungeon' object.");
            }
            else
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var dungeon = Object.FindAnyObjectByType<GeneratedDungeon>();
            if (dungeon != null)
                Selection.activeGameObject = dungeon.gameObject;
        }

        private static bool Configure(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            GameObject dungeon = roots.FirstOrDefault(root => root.name == "Dungeon");
            GameObject player = roots.FirstOrDefault(root => root.name == "Delver");
            GameObject camera = roots.FirstOrDefault(root => root.name == "Dungeon Camera");
            if (dungeon == null || player == null || camera == null)
            {
                Debug.LogError("The prototype scene no longer has 'Dungeon', 'Delver' and 'Dungeon Camera' roots; update MegadungeonPlaySceneMenu.");
                return false;
            }

            foreach (GameObject root in roots.Where(root => root.name == "Prototype Door" || root.name == "Heavy Door"))
                Object.DestroyImmediate(root);

            foreach (Transform child in dungeon.transform.Cast<Transform>().ToArray())
            {
                if (!KeptDungeonChildren.Contains(child.name))
                    Object.DestroyImmediate(child.gameObject);
            }

            Transform grid = dungeon.transform.Find("Dungeon Grid");
            Tilemap floors = grid.Find("Floor").GetComponent<Tilemap>();
            Tilemap walls = grid.Find("Walls").GetComponent<Tilemap>();
            floors.ClearAllTiles();
            walls.ClearAllTiles();

            var generated = dungeon.AddComponent<GeneratedDungeon>();
            var config = new SerializedObject(generated);
            config.FindProperty("floors").objectReferenceValue = floors;
            config.FindProperty("walls").objectReferenceValue = walls;
            config.FindProperty("floorTile").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TileBase>(TilePath + "Flagstone.asset");
            config.FindProperty("wallTile").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TileBase>(TilePath + "Masonry.asset");
            config.FindProperty("player").objectReferenceValue = player.transform;
            config.FindProperty("startItem").objectReferenceValue = dungeon.transform.Find("Loose Ten-foot Pole");
            config.ApplyModifiedPropertiesWithoutUndo();

            var follow = camera.GetComponent<CameraFollow>();
            if (follow == null)
                follow = camera.AddComponent<CameraFollow>();
            var followConfig = new SerializedObject(follow);
            followConfig.FindProperty("target").objectReferenceValue = player.transform;
            followConfig.ApplyModifiedPropertiesWithoutUndo();

            const string ambiencePath = "Assets/OSRPrototype/Profiles/Ambience_Default.asset";
            var ambienceProfile = AssetDatabase.LoadAssetAtPath<AmbienceProfile>(ambiencePath);
            if (ambienceProfile == null)
                Debug.LogError($"Megadungeon: missing profile asset {ambiencePath}.");
            var ambience = camera.GetComponent<DungeonAmbience>();
            if (ambience == null)
                ambience = camera.AddComponent<DungeonAmbience>();
            var ambienceConfig = new SerializedObject(ambience);
            ambienceConfig.FindProperty("profile").objectReferenceValue = ambienceProfile;
            ambienceConfig.ApplyModifiedPropertiesWithoutUndo();

            // One minute of light suits the small prototype room, not a hundred-room dungeon.
            const string longLanternPath = "Assets/OSRPrototype/Profiles/Lantern_Long.asset";
            var longLantern = AssetDatabase.LoadAssetAtPath<LanternProfile>(longLanternPath);
            if (longLantern == null)
                Debug.LogError($"Megadungeon: missing profile asset {longLanternPath}.");
            var light = Object.FindAnyObjectByType<ExpeditionLight>();
            if (light != null && longLantern != null)
            {
                var lightConfig = new SerializedObject(light);
                lightConfig.FindProperty("profile").objectReferenceValue = longLantern;
                lightConfig.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }

        private static void AddToBuildSettings()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes.Any(entry => entry.path == ScenePath))
                return;

            EditorBuildSettings.scenes = scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }
    }
}
