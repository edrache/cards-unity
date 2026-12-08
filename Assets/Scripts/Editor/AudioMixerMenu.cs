using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon.EditorTools
{
    /// <summary>
    /// OSR → Build Audio Mixer: creates (or completes) the game's mixer and routes every sound profile to its
    /// group. Safe to run again: existing groups, their settings and references are kept.
    /// Unity has no public API for creating mixer groups, so this uses the editor's internal mixer controller.
    /// </summary>
    public static class AudioMixerMenu
    {
        public const string MixerPath = "Assets/OSRPrototype/Audio/OSRMixer.mixer";
        private const string ProfilePath = "Assets/OSRPrototype/Profiles/";

        // Child → parent. Order matters: a parent is created before its children.
        private static readonly (string group, string parent)[] Layout =
        {
            ("Ambience", "Master"),
            ("SFX", "Master"),
            ("Delver", "SFX"),
            ("Footsteps", "Delver"),
            ("Traps", "SFX"),
            ("Doors", "SFX"),
            ("Mechanisms", "SFX"),
        };

        [MenuItem("OSR/Build Audio Mixer")]
        public static void Build()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath) ?? CreateMixer();
            if (mixer == null)
                return;

            foreach ((string group, string parent) in Layout)
                EnsureGroup(mixer, group, parent);

            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            RouteProfiles(mixer);
            Debug.Log($"Audio mixer ready at {MixerPath}: {string.Join(", ", AllGroups(mixer).Select(g => g.name))}");
        }

        public static AudioMixerGroup Group(AudioMixer mixer, string name)
        {
            return AllGroups(mixer).FirstOrDefault(g => g.name == name);
        }

        private static void RouteProfiles(AudioMixer mixer)
        {
            AudioMixerGroup traps = Group(mixer, "Traps");
            AudioMixerGroup doors = Group(mixer, "Doors");
            AudioMixerGroup delver = Group(mixer, "Delver");

            foreach (string name in new[] { "Tripwire_Default", "PressurePlate_Default", "Trapdoor_Default", "RubbleClimb_Default" })
                SetGroup(ProfilePath + name + ".asset", "mixerGroup", traps);
            foreach (string name in new[] { "Lantern_Default", "Lantern_Long" })
                SetGroup(ProfilePath + name + ".asset", "mixerGroup", delver);
            SetGroup(ProfilePath + "Ambience_Default.asset", "mixerGroup", Group(mixer, "Ambience"));
            foreach (string name in new[] { "TriggerPlate_Default", "Lever_Default" })
                SetGroup(ProfilePath + name + ".asset", "mixerGroup", Group(mixer, "Mechanisms"));

            string delverPath = ProfilePath + "Delver_Default.asset";
            SetGroup(delverPath, "mixerGroup", delver);
            SetGroup(delverPath, "footstepMixerGroup", Group(mixer, "Footsteps"));
            SetGroup(delverPath, "doorMixerGroup", doors);

            foreach (string guid in AssetDatabase.FindAssets("t:LockProfile"))
                SetGroup(AssetDatabase.GUIDToAssetPath(guid), "mixerGroup", doors);

            AssetDatabase.SaveAssets();
        }

        private static void SetGroup(string assetPath, string field, AudioMixerGroup group)
        {
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (asset == null)
            {
                Debug.LogError($"Audio mixer: missing asset {assetPath}");
                return;
            }

            var serialized = new SerializedObject(asset);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"Audio mixer: {assetPath} has no field {field}");
                return;
            }

            property.objectReferenceValue = group;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static IEnumerable<AudioMixerGroup> AllGroups(AudioMixer mixer)
        {
            return mixer.FindMatchingGroups(string.Empty) ?? Array.Empty<AudioMixerGroup>();
        }

        private static Type ControllerType => typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");

        private static AudioMixer CreateMixer()
        {
            object mixer = ControllerType?.GetMethod("CreateMixerControllerAtPath")?.Invoke(null, new object[] { MixerPath });
            if (mixer == null)
                Debug.LogError("Audio mixer: this Unity version does not expose AudioMixerController.CreateMixerControllerAtPath. " +
                               "Create the mixer by hand (Assets > Create > Audio Mixer) at " + MixerPath + " and run the menu again.");
            AssetDatabase.ImportAsset(MixerPath);
            return mixer as AudioMixer;
        }

        private static void EnsureGroup(AudioMixer mixer, string name, string parentName)
        {
            if (Group(mixer, name) != null)
                return;

            AudioMixerGroup parent = Group(mixer, parentName);
            Type controller = ControllerType;
            object group = controller.GetMethod("CreateNewGroup")?.Invoke(mixer, new object[] { name, false });
            var addChild = controller.GetMethods().FirstOrDefault(m => m.Name == "AddChildToParent" && m.GetParameters().Length == 2);
            if (group == null || parent == null || addChild == null)
            {
                Debug.LogError($"Audio mixer: could not create group {name} under {parentName}. Add it by hand in the Audio Mixer window.");
                return;
            }

            addChild.Invoke(mixer, new[] { group, parent });
        }
    }
}
