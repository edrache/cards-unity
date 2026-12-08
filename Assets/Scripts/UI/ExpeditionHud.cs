using UnityEngine;
using UnityEngine.UI;

namespace OsrDungeon
{
    public sealed class ExpeditionHud : MonoBehaviour
    {
        [SerializeField] private Text leftHand;
        [SerializeField] private Text rightHand;
        [SerializeField] private GameObject hintPanel;
        [SerializeField] private Text hintText;

        public void Show(bool lanternHeld, bool poleHeld, string hint)
        {
            leftHand.text = lanternHeld ? "Lantern" : "Free";
            rightHand.text = poleHeld ? "Pole" : "Free";
            hintText.text = hint;
            hintPanel.SetActive(hint.Length != 0);
        }
    }
}
