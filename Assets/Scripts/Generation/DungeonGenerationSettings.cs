using System;
using System.Collections.Generic;

namespace OsrDungeon.Generation
{
    /// <summary>
    /// Tunable generation parameters. All values are provisional (see docs/DUNGEON_GENERATION.md,
    /// "Open decisions"); one grid cell is one floor or wall tile.
    /// </summary>
    [Serializable]
    public sealed class DungeonGenerationSettings
    {
        /// <summary>Grid size in cells, including the outer wall margin.</summary>
        public int Width = 64;
        public int Height = 64;

        /// <summary>Default room bounding-box side range in interior cells (rooms may override).</summary>
        public int MinRoomSize = 4;
        public int MaxRoomSize = 9;

        /// <summary>Relative weights used to pick a shape kind for each variant.</summary>
        public float RectangleWeight = 3f;
        public float LShapeWeight = 2f;
        public float TShapeWeight = 1f;
        public float ChamferedWeight = 1f;
        public float IrregularWeight = 1f;

        /// <summary>How many shape variants are generated per room before placement.</summary>
        public int ShapeVariantsPerRoom = 4;

        /// <summary>Best-scoring placements kept per room as backtracking alternatives.</summary>
        public int CandidatesPerRoom = 6;

        /// <summary>Placement attempts allowed per restart before the attempt fails.</summary>
        public int MaxPlacementTrials = 300;

        /// <summary>Deterministic restarts (with derived seeds) before generation reports failure.</summary>
        public int MaxRestarts = 6;

        /// <summary>Score weight for interior cells that face another room across a shared wall.</summary>
        public float ContactWeight = 1f;

        /// <summary>Score penalty per cell of growth of the dungeon's bounding box.</summary>
        public float CompactnessWeight = 0.05f;

        /// <summary>Random score jitter; gives seeded variation among similarly scored candidates.</summary>
        public float VariationWeight = 1.5f;

        public DungeonGenerationSettings Clone() => (DungeonGenerationSettings)MemberwiseClone();

        public float GetWeight(ShapeKind kind)
        {
            switch (kind)
            {
                case ShapeKind.Rectangle: return RectangleWeight;
                case ShapeKind.LShape: return LShapeWeight;
                case ShapeKind.TShape: return TShapeWeight;
                case ShapeKind.Chamfered: return ChamferedWeight;
                case ShapeKind.Irregular: return IrregularWeight;
                default: return 0f;
            }
        }

        public List<string> Validate()
        {
            var errors = new List<string>();
            if (Width < 8 || Height < 8)
                errors.Add("Dungeon must be at least 8x8 cells.");
            if (MinRoomSize < 3)
                errors.Add("MinRoomSize must be at least 3 (doors need a straight wall of three cells).");
            if (MaxRoomSize < MinRoomSize)
                errors.Add("MaxRoomSize must not be smaller than MinRoomSize.");
            if (ShapeVariantsPerRoom < 1 || CandidatesPerRoom < 1 || MaxPlacementTrials < 1 || MaxRestarts < 0)
                errors.Add("Variant, candidate and trial budgets must be positive.");

            float total = 0f;
            foreach (ShapeKind kind in (ShapeKind[])Enum.GetValues(typeof(ShapeKind)))
            {
                float weight = GetWeight(kind);
                if (weight < 0f)
                    errors.Add($"{kind} weight must not be negative.");
                total += Math.Max(0f, weight);
            }

            if (total <= 0f)
                errors.Add("At least one shape weight must be positive.");

            return errors;
        }
    }
}
