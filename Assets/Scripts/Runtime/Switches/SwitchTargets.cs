using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Unity cannot serialize interface fields, so switches keep their targets as components and check them
    /// here: a target that does not implement the interface is reported and skipped.
    /// </summary>
    public static class SwitchTargets
    {
        public static void Validate<T>(Object owner, MonoBehaviour[] targets) where T : class
        {
            if (targets == null)
                return;

            foreach (MonoBehaviour target in targets)
            {
                if (target != null && !(target is T))
                    Debug.LogError($"{owner.name}: '{target.name}' ({target.GetType().Name}) is not a {typeof(T).Name}; it is ignored.", owner);
            }
        }

        public static void Send(MonoBehaviour[] targets, SwitchSignal signal)
        {
            if (targets == null)
                return;

            foreach (MonoBehaviour target in targets)
            {
                if (target != null && target.isActiveAndEnabled && target is ISwitchTarget switchTarget)
                    switchTarget.Switch(signal);
            }
        }
    }
}
