using UnityEngine;

namespace OsrDungeon
{
    /// <summary>What a switch (plate, lever) sends: its new state and who caused it.</summary>
    public readonly struct SwitchSignal
    {
        public SwitchSignal(bool on, GameObject activator)
        {
            On = on;
            Activator = activator;
        }

        /// <summary>Pressed / pulled to "on" (true) or released / pulled back (false).</summary>
        public bool On { get; }

        /// <summary>The body that stepped on or pulled, or null.</summary>
        public GameObject Activator { get; }
    }

    /// <summary>Anything a switch can drive: it decides what on and off mean for it.</summary>
    public interface ISwitchTarget
    {
        void Switch(SwitchSignal signal);
    }
}
