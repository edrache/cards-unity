using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Switch target for a test station: any switch (on or off) first gives the delver back the tools lying in
    /// the station's area, then resets each element to how it was when play started, in list order.
    /// </summary>
    public sealed class StationReset : MonoBehaviour, ISwitchTarget
    {
        [Tooltip("Components implementing IResettable, reset in this order.")]
        [SerializeField] private MonoBehaviour[] elements = new MonoBehaviour[0];
        [SerializeField] private DelverHands hands;
        [Tooltip("Box centred on this object: a pole or lantern lying inside goes back to the hands.")]
        [SerializeField] private Vector2 areaSize = new Vector2(4f, 4f);

        private void OnValidate()
        {
            SwitchTargets.Validate<IResettable>(this, elements);
        }

        private void Awake()
        {
            SwitchTargets.Validate<IResettable>(this, elements);
        }

        public void Switch(SwitchSignal signal)
        {
            if (hands != null && hands.isActiveAndEnabled)
            {
                // Before the elements: a pole jammed in a hinge is pulled out before the lid is reset.
                if (hands.PoleLying && Contains(hands.LoosePolePosition))
                    hands.RecallPole();
                if (!hands.HoldsLantern && Contains(hands.LanternPosition))
                    hands.RecallLantern();
            }

            foreach (MonoBehaviour element in elements)
            {
                if (element != null && element.isActiveAndEnabled && element is IResettable resettable)
                    resettable.ResetToStart();
            }
        }

        private bool Contains(Vector2 point)
        {
            Vector2 offset = point - (Vector2)transform.position;
            return Mathf.Abs(offset.x) <= areaSize.x * 0.5f && Mathf.Abs(offset.y) <= areaSize.y * 0.5f;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.6f);
            Gizmos.DrawWireCube(transform.position, areaSize);
        }
    }
}
