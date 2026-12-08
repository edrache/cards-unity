using System;
using System.Collections.Generic;

namespace OsrDungeon
{
    /// <summary>The kind of foot that made a print; decides its shape so a reader can tell who passed.</summary>
    public enum FootKind
    {
        Boot
    }

    public enum TrackShape
    {
        Footprint,
        Smear
    }

    public enum FootSide
    {
        Left,
        Right
    }

    /// <summary>One print or smear on the floor: where, facing which way, of what, by whom and when.</summary>
    public readonly struct TrackRecord
    {
        public TrackRecord(float x, float y, float angleDegrees, SubstanceKind substance, int makerId, FootKind foot,
            TrackShape shape, FootSide side, double madeAt, float strength, double lifetime)
        {
            X = x;
            Y = y;
            AngleDegrees = angleDegrees;
            Substance = substance;
            MakerId = makerId;
            Foot = foot;
            Shape = shape;
            Side = side;
            MadeAt = madeAt;
            Strength = strength;
            Lifetime = lifetime;
        }

        public float X { get; }
        public float Y { get; }

        /// <summary>Rotation of the print; 0 means the toe points along +Y.</summary>
        public float AngleDegrees { get; }

        public SubstanceKind Substance { get; }
        public int MakerId { get; }
        public FootKind Foot { get; }
        public TrackShape Shape { get; }
        public FootSide Side { get; }
        public double MadeAt { get; }

        /// <summary>Opacity when fresh, from the maker's foot load.</summary>
        public float Strength { get; }

        public double Lifetime { get; }
    }

    /// <summary>
    /// Every live print in a scene, oldest first. The single source of truth for drawing prints and for
    /// anything that reads them (later: monsters tracking the delver). A print fades linearly with age and is
    /// gone after its lifetime; when the log is full the oldest print is dropped.
    /// </summary>
    public sealed class TrackLog
    {
        public const int DefaultCapacity = 1000;

        private readonly List<TrackRecord> records = new List<TrackRecord>();
        private readonly int capacity;

        public TrackLog(int capacity = DefaultCapacity)
        {
            this.capacity = Math.Max(1, capacity);
        }

        public int Count => records.Count;
        public IReadOnlyList<TrackRecord> Records => records;

        public static float Opacity(in TrackRecord record, double now)
        {
            double life = 1.0 - (now - record.MadeAt) / record.Lifetime;
            return record.Strength * (float)Math.Max(0.0, Math.Min(1.0, life));
        }

        public void Add(TrackRecord record)
        {
            if (records.Count >= capacity)
                records.RemoveAt(0);
            records.Add(record);
        }

        /// <summary>Removes prints that have faded out; returns how many.</summary>
        public int Expire(double now)
        {
            return records.RemoveAll(record => Opacity(record, now) <= 0f);
        }

        /// <summary>Visible prints within <paramref name="radius"/> of a point, newest first.</summary>
        public List<TrackRecord> Near(float x, float y, float radius, double now)
        {
            var found = new List<TrackRecord>();
            float radiusSquared = radius * radius;
            for (int i = records.Count - 1; i >= 0; i--)
            {
                TrackRecord record = records[i];
                float dx = record.X - x;
                float dy = record.Y - y;
                if (dx * dx + dy * dy <= radiusSquared && Opacity(record, now) > 0f)
                    found.Add(record);
            }

            return found;
        }
    }
}
