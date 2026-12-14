using UnityEditor;
using UnityEngine;

namespace OsrDungeon.EditorTools
{
    internal static class DelverPreview
    {
        private const string Path = "OSR/Preview Knockdown";

        [MenuItem(Path, true)]
        private static bool CanPreview() => Application.isPlaying && Object.FindAnyObjectByType<DelverHold>() != null;

        [MenuItem(Path)]
        private static void Preview()
        {
            var hold = Object.FindAnyObjectByType<DelverHold>();
            if (hold != null)
                hold.KnockDown();
        }
    }
}
