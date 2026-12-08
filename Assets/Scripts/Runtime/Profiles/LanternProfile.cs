using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Shared tuning for every <see cref="ExpeditionLight"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Lantern", fileName = "Lantern_")]
    public sealed class LanternProfile : ScriptableObject
    {
        [SerializeField, Min(1f)] private float burnDuration = 60f;

        public float BurnDuration => burnDuration;
    }
}
