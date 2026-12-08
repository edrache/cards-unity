using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace OsrDungeon.EditorTools
{
    /// <summary>Creates (or opens) a scene containing the dungeon generator debug view.</summary>
    public static class DungeonPreviewSceneMenu
    {
        private const string ScenePath = "Assets/Scenes/DungeonGenerationPreview.unity";
        private const float GridSize = 64f;

        [MenuItem("OSR/Open Dungeon Generation Preview")]
        public static void OpenPreviewScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                CreateScene();
            }

            var preview = Object.FindAnyObjectByType<DungeonLayoutPreview>();
            if (preview != null)
                Selection.activeGameObject = preview.gameObject;

            FrameSceneView();
        }

        private static void CreateScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Preview Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = GridSize * 0.55f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.07f, 0.09f);
            cameraObject.transform.position = new Vector3(GridSize * 0.5f, GridSize * 0.5f, -10f);
            cameraObject.tag = "MainCamera";

            var preview = new GameObject("Dungeon Layout Preview").AddComponent<DungeonLayoutPreview>();
            ConfigureTileArt(preview, camera);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            Debug.Log($"Created {ScenePath}. Select 'Dungeon Layout Preview' and change the seed, or use its context menu (Generate / Next Seed).");
        }

        internal static void ConfigureTileArt(DungeonLayoutPreview preview, Camera camera)
        {
            const string tilePath = "Assets/OSRPrototype/Tiles/";
            var config = new SerializedObject(preview);
            config.FindProperty("floorTile").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TileBase>(tilePath + "Flagstone.asset");
            config.FindProperty("wallTile").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TileBase>(tilePath + "Masonry.asset");
            config.FindProperty("previewMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            config.FindProperty("previewCamera").objectReferenceValue = camera;
            config.ApplyModifiedPropertiesWithoutUndo();
            camera.GetUniversalAdditionalCameraData().SetRenderer(1);
        }

        private static void FrameSceneView()
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null)
                return;

            view.in2DMode = true;
            view.Frame(new Bounds(new Vector3(GridSize * 0.5f, GridSize * 0.5f, 0f), new Vector3(GridSize, GridSize, 1f)), false);
        }
    }
}
