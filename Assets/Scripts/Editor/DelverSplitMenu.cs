using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OsrDungeon.EditorTools
{
    /// <summary>
    /// Replaces the delver's single body sprite in the open scene with a torso and a separate head,
    /// and adds <see cref="DelverGait"/> to animate them. Safe to run again: it only fills in what is missing.
    /// </summary>
    public static class DelverSplitMenu
    {
        private const string SheetPath = "Assets/OSRPrototype/DelverSheetV2.png";
        // Head centre sits one art pixel (1/32 unit) ahead of the shoulders.
        private static readonly Vector3 HeadPosition = new Vector3(0f, 1f / 32f, 0f);

        [MenuItem("OSR/Split Delver Into Torso And Head")]
        public static void Split()
        {
            DelverAim aim = Object.FindFirstObjectByType<DelverAim>();
            if (aim == null)
            {
                Debug.LogError("No delver (DelverAim) in the open scene.");
                return;
            }

            Sprite torsoSprite = LoadFromSheet("Delver_Torso");
            Sprite headSprite = LoadFromSheet("Delver_Head");
            if (torsoSprite == null || headSprite == null)
            {
                Debug.LogError($"Missing sprites Delver_Torso or Delver_Head in {SheetPath}.");
                return;
            }

            var aimData = new SerializedObject(aim);
            var rig = (Transform)aimData.FindProperty("rig").objectReferenceValue;
            var leftHand = (Transform)aimData.FindProperty("leftHand").objectReferenceValue;
            var rightHand = (Transform)aimData.FindProperty("rightHand").objectReferenceValue;

            Transform torso = rig.Find("Torso");
            if (torso == null)
                torso = rig.Find("Delver Sprite");
            if (torso == null)
            {
                Debug.LogError("The rig has neither a 'Torso' nor a 'Delver Sprite' child.");
                return;
            }

            Undo.RecordObject(torso.gameObject, "Split Delver");
            torso.name = "Torso";
            var torsoRenderer = torso.GetComponent<SpriteRenderer>();
            Undo.RecordObject(torsoRenderer, "Split Delver");
            torsoRenderer.sprite = torsoSprite;

            Transform head = rig.Find("Head");
            if (head == null)
            {
                var headObject = new GameObject("Head");
                Undo.RegisterCreatedObjectUndo(headObject, "Split Delver");
                head = headObject.transform;
                head.SetParent(rig, false);
                head.SetSiblingIndex(torso.GetSiblingIndex() + 1);
                head.localPosition = HeadPosition;
                var headRenderer = headObject.AddComponent<SpriteRenderer>();
                headRenderer.sprite = headSprite;
                headRenderer.sharedMaterial = torsoRenderer.sharedMaterial;
                headRenderer.sortingLayerID = torsoRenderer.sortingLayerID;
                headRenderer.sortingOrder = torsoRenderer.sortingOrder + 1;
            }

            if (!aim.TryGetComponent(out DelverGait gait))
                gait = Undo.AddComponent<DelverGait>(aim.gameObject);
            var gaitData = new SerializedObject(gait);
            gaitData.FindProperty("rig").objectReferenceValue = rig;
            gaitData.FindProperty("torso").objectReferenceValue = torso;
            gaitData.FindProperty("head").objectReferenceValue = head;
            gaitData.FindProperty("leftHand").objectReferenceValue = leftHand;
            gaitData.FindProperty("rightHand").objectReferenceValue = rightHand;
            gaitData.FindProperty("profile").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<DelverProfile>("Assets/OSRPrototype/Profiles/Delver_Default.asset");
            gaitData.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(aim.gameObject.scene);
            Selection.activeObject = gait;
            Debug.Log($"Delver split into torso and head in scene '{aim.gameObject.scene.name}'. Save the scene to keep it.");
        }

        private static Sprite LoadFromSheet(string name)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(SheetPath))
            {
                if (asset is Sprite sprite && sprite.name == name)
                    return sprite;
            }

            return null;
        }
    }
}
