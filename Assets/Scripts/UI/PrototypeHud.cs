using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OsrDungeon
{
    public sealed class PrototypeHud : MonoBehaviour
    {
        [SerializeField] private Camera dungeonCamera;
        [SerializeField] private TimedDoor door;
        [SerializeField] private RectTransform interactionPanel;
        [SerializeField] private Text interactionMessage;
        [SerializeField] private DoorTimingDial timingDial;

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

        public void ShowTiming(double elapsed)
        {
            if (!timingDial.gameObject.activeSelf)
            {
                interactionMessage.text = "Press again in the gold sector";
                timingDial.gameObject.SetActive(true);
            }

            timingDial.SetTiming(door.WindowStart, door.WindowEnd, door.GetProgress(elapsed));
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
            if (door == null || !interactionPanel.gameObject.activeSelf)
                return;

            Vector2 position = dungeonCamera.WorldToViewportPoint(door.transform.position);
            interactionPanel.anchorMin = position;
            interactionPanel.anchorMax = position;
        }
    }
}
