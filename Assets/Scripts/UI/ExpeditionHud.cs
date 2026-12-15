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

        [SerializeField] private bool helmetCandle;

        internal string LightName => helmetCandle ? "Candle" : "Lantern";
        internal string LightNoun => helmetCandle ? "candle" : "lantern";

        public void Show(bool lanternHeld, bool poleHeld, string hint)
        {
            leftHand.text = lanternHeld ? LightName : "Free";
            rightHand.text = poleHeld ? "Pole" : "Free";
            hintText.text = hint;
            hintPanel.SetActive(hint.Length != 0);
        }
    }
}
