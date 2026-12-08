using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Tunable numbers and colour of one floor substance (blood, water, chalk...). The rules only see the
    /// <see cref="SubstanceProfile"/> built from it.
    /// </summary>
    [CreateAssetMenu(menuName = "OSR/Substance", fileName = "Substance")]
    public sealed class SubstanceDefinition : ScriptableObject
    {
        [SerializeField] private SubstanceKind kind;
        [Tooltip("Tint of the patch and of its prints; alpha is the opacity of a fresh print.")]
        [SerializeField] private Color color = Color.white;
        [Tooltip("Prints a full load leaves before it runs out.")]
        [SerializeField, Min(1)] private int stepsOnFeet = 10;
        [Tooltip("Seconds of world time until the substance on the feet has dried or worn off.")]
        [SerializeField, Min(0.1f)] private float secondsOnFeet = 60f;
        [Tooltip("Seconds of world time a print stays on the floor.")]
        [SerializeField, Min(0.1f)] private float printLifetime = 300f;

        public SubstanceKind Kind => kind;
        public Color Color => color;
        public SubstanceProfile Profile => new SubstanceProfile(kind, stepsOnFeet, secondsOnFeet, printLifetime);

#if UNITY_EDITOR
        /// <summary>Sets every value; used by the Gym builder when it creates the asset.</summary>
        public void Configure(SubstanceKind substance, Color tint, int steps, float seconds, float lifetime)
        {
            kind = substance;
            color = tint;
            stepsOnFeet = steps;
            secondsOnFeet = seconds;
            printLifetime = lifetime;
        }
#endif
    }
}
