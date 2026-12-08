using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace OsrDungeon
{
    /// <summary>
    /// Keys carried in a pocket (no hand needed). A key fits every lock of its <see cref="LockProfile"/>
    /// and is never used up; a second key of a type already carried adds nothing.
    /// </summary>
    public sealed class KeyRing : MonoBehaviour
    {
        [SerializeField] private Text countLabel;
        [SerializeField] private List<LockProfile> startingKeyTypes = new List<LockProfile>();

        private readonly List<LockProfile> carried = new List<LockProfile>();

        public int Count => carried.Count;

        private void Awake()
        {
            foreach (LockProfile type in startingKeyTypes)
                Add(type);
            Refresh();
        }

        public bool Has(LockProfile type)
        {
            return type != null && carried.Contains(type);
        }

        /// <summary>Puts a key of <paramref name="type"/> in the pocket. False when one is already there.</summary>
        public bool Add(LockProfile type)
        {
            if (type == null || carried.Contains(type))
                return false;

            carried.Add(type);
            Refresh();
            return true;
        }

        private void Refresh()
        {
            if (countLabel == null)
                return;

            if (carried.Count == 0)
            {
                countLabel.text = "Keys: none";
                return;
            }

            var text = new StringBuilder("Keys: ");
            for (int i = 0; i < carried.Count; i++)
            {
                if (i > 0)
                    text.Append(", ");
                text.Append(carried[i].DisplayName);
            }

            countLabel.text = text.ToString();
        }
    }
}
