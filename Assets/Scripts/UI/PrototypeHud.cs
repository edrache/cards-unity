using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OsrDungeon
{
    public sealed class PrototypeHud : MonoBehaviour
    {
        [SerializeField] private Camera dungeonCamera;
        [SerializeField] private RectTransform interactionPanel;
        [SerializeField] private Text interactionMessage;
        [SerializeField] private DoorTimingDial timingDial;

        private Transform anchor;

        /// <summary>The world object the interaction panel follows (null leaves it where it is).</summary>
        public void SetAnchor(Transform target)
        {
            anchor = target;
        }

        public void ShowMessage(string message)
        {
            interactionMessage.text = message;
            timingDial.gameObject.SetActive(false);
            interactionPanel.gameObject.SetActive(true);
        }

        public void HideInteraction()
        {
            interactionPanel.gameObject.SetActive(false);
        }

        public void ShowLock(string message, float windowStart, float windowEnd, float progress, int reached, int total)
        {
            interactionMessage.text = message;
            timingDial.gameObject.SetActive(true);
            interactionPanel.gameObject.SetActive(true);
            timingDial.SetTiming(windowStart, windowEnd, progress, reached, total);
        }

        public bool IsOverTimingDial(Vector2 screenPoint)
        {
            return timingDial.isActiveAndEnabled
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(timingDial.rectTransform, screenPoint, null, out Vector2 position)
                && position.sqrMagnitude <= Mathf.Pow(timingDial.rectTransform.rect.width * 0.5f, 2f);
        }

        public void Restart()
        {
            SceneManager.LoadScene(gameObject.scene.path);
        }

        private void LateUpdate()
        {
            if (anchor == null || !interactionPanel.gameObject.activeSelf)
                return;

            Vector2 position = dungeonCamera.WorldToViewportPoint(anchor.position);
            interactionPanel.anchorMin = position;
            interactionPanel.anchorMax = position;
        }
    }
}
