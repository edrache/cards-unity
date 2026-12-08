using UnityEngine;

namespace OsrDungeon
{
    [CreateAssetMenu(menuName = "OSR/Profiles/Furniture", fileName = "Furniture_")]
    public sealed class FurnitureProfile : ScriptableObject
    {
        [SerializeField, Min(0.1f)] private float mass = 8f;
        [SerializeField] private bool movable = true;
        [SerializeField] private bool canPivot;
        [Tooltip("Floor resistance while sliding.")]
        [SerializeField, Min(0f)] private float slideDamping = 12f;
        [Tooltip("Floor resistance while turning.")]
        [SerializeField, Min(0f)] private float turnDamping = 16f;

        public float Mass => Mathf.Max(0.1f, mass);
        public bool Movable => movable;
        public bool CanPivot => canPivot;
        public float SlideDamping => Mathf.Max(0f, slideDamping);
        public float TurnDamping => Mathf.Max(0f, turnDamping);
    }
}
