using UnityEngine;
using UnityEngine.UI;

namespace OsrDungeon
{
    /// <summary>Universal keys carried in a pocket (no hand needed).</summary>
    public sealed class KeyRing : MonoBehaviour
    {
        [SerializeField] private Text countLabel;
        [SerializeField, Min(0)] private int startingKeys;

        public int Count { get; private set; }

        private void Awake()
        {
            Count = startingKeys;
            Refresh();
        }

        public void Add(int amount)
        {
            Count += Mathf.Max(0, amount);
            Refresh();
        }

        public bool TryUse()
        {
            if (Count == 0)
                return false;

            Count--;
            Refresh();
            return true;
        }

        private void Refresh()
        {
            if (countLabel != null)
                countLabel.text = $"Keys: {Count}";
        }
    }
}
