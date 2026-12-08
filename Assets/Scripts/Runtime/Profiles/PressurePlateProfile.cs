using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Shared tuning for every <see cref="PressurePlateTrap"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Pressure Plate", fileName = "PressurePlate_")]
    public sealed class PressurePlateProfile : ScriptableObject
    {
        [SerializeField] private Color wedgedColor = new Color32(149, 206, 163, 255);
        [SerializeField] private Color sprungColor = new Color32(225, 133, 107, 255);
        [SerializeField, Min(0.1f)] private float probeRange = 2.5f;

        public Color WedgedColor => wedgedColor;
        public Color SprungColor => sprungColor;
        public float ProbeRange => probeRange;
    }
}
