using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace OsrDungeon.EditorTools
{
    /// <summary>
    /// Builds the Gym: one large hall with a station for every game element, for testing. The scene starts as
    /// a copy of the prototype (delver, camera, HUD, lighting); everything under the "Gym" root, the tiles and
    /// the kept prototype props are rebuilt from code, so every new element gets a station here.
    /// Layout units are tilemap tiles (0.5 world units; a door cell is 2×2 tiles).
    /// </summary>
    public static class GymSceneMenu
    {
        private const string SourcePath = "Assets/Scenes/OSRPrototype.unity";
        private const string ScenePath = "Assets/Scenes/Gym.unity";
        private const string ArtPath = "Assets/OSRPrototype/";
        private const string GymRootName = "Gym";
        private const string ProfilePath = ArtPath + "Profiles/";
        private static readonly string[] RequiredProfiles =
        {
            "Delver_Default", "Lantern_Long", "TriggerPlate_Default", "Lever_Default", "Ambience_Default", "Trapdoor_Default", "Tripwire_Default", "RubbleClimb_Default", "Fire_Default",
            "Furniture_DiningTable", "Furniture_CookingHearth", "Furniture_PantryShelf",
            "Furniture_CrackedBarrel", "Furniture_PrisonCot", "Furniture_GuardTable", "Furniture_CellShackles",
            "Furniture_WeaponRack", "Furniture_Workbench", "Furniture_ForgeAnvil",
            "Furniture_StoneAltar", "Furniture_BrokenStatue", "Furniture_StatueHead",
            "Furniture_CrackedSarcophagus", "Furniture_UrnNiche", "Furniture_TorchSconce",
            "Furniture_OilJug", "Furniture_BrokenPillar", "Furniture_FadedBanner",
            "Furniture_AbandonedPack", "Furniture_StoneCistern"
        };
        private const float Tile = 0.5f;

        private static readonly string[] KeptRoots = { "Dungeon Camera", "Prototype HUD", "Black Ambient", "Delver", "Dungeon", "Event System" };
        private static readonly string[] KeptDungeonChildren =
        {
            "Dungeon Grid", "Pole Contact Feedback", "Loose Ten-foot Pole", "Pressure Plate", "Dropped Grate", "Recessed Grate Track"
        };

        private static readonly string[] DoorPrefabs =
        {
            "Doors/Door_Open.prefab", "Doors/Door_Closed.prefab", "Doors/Door_Locked_Brass.prefab",
            "Doors/Door_Locked_Iron.prefab", "Doors/Door_Locked_Steel.prefab"
        };

        private static readonly (string Prefab, float X, float Y)[] ZooProps =
        {
            ("PantryShelf", 101.5f, 20.25f),
            ("CookingHearth", 108.5f, 20.25f),
            ("PrisonCot", 101.5f, 16.5f),
            ("CrackedBarrel", 105f, 16.5f),
            ("DiningTable", 108.5f, 16.5f),
            ("GuardTable", 115.5f, 20.25f),
            ("CellShackles", 120f, 20.25f),
            ("WeaponRack", 124.5f, 20.25f),
            ("Workbench", 116.5f, 16.5f),
            ("ForgeAnvil", 123.5f, 16.5f),
            ("StoneAltar", 131.5f, 17.75f),
            ("BrokenStatue", 135.5f, 17.75f),
            ("StatueHead", 136.38f, 17.46f),
            ("CrackedSarcophagus", 140.5f, 17.75f),
            ("UrnNiche", 132f, 23.65f),
            ("TorchSconce", 140.5f, 23.75f),
            ("OilJug", 147f, 20f),
            ("BrokenPillar", 149f, 16.5f),
            ("FadedBanner", 158.5f, 23.45f),
            ("AbandonedPack", 153f, 19.4f),
            ("StoneCistern", 157.75f, 17.5f)
        };

        [MenuItem("OSR/Open Gym")]
        public static void OpenGym()
        {
            if (!StationAssetsExist())
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                return;
            }

            if (!AssetDatabase.CopyAsset(SourcePath, ScenePath))
            {
                Debug.LogError($"Could not copy {SourcePath} to {ScenePath}.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!StripPrototypeRoom(scene) || !BuildStations(scene))
                return;

            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Created {ScenePath}. Press Play to test; use OSR > Rebuild Gym Stations after adding a station.");
        }

        [MenuItem("OSR/Rebuild Gym Stations")]
        public static void RebuildGym()
        {
            if (!StationAssetsExist())
                return;

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                {
                    OpenGym();
                    return;
                }

                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;

                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (BuildStations(scene))
                EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Removes the prototype room and adds what the gym needs once (fade, fall, camera follow).</summary>
        private static bool StripPrototypeRoom(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            foreach (GameObject root in roots.Where(root => !KeptRoots.Contains(root.name)))
                Object.DestroyImmediate(root);

            GameObject dungeon = Root(scene, "Dungeon");
            GameObject player = Root(scene, "Delver");
            GameObject camera = Root(scene, "Dungeon Camera");
            GameObject hud = Root(scene, "Prototype HUD");
            if (dungeon == null || player == null || camera == null || hud == null)
            {
                Debug.LogError("The prototype scene no longer has 'Dungeon', 'Delver', 'Dungeon Camera' and 'Prototype HUD' roots; update GymSceneMenu.");
                return false;
            }

            foreach (Transform child in dungeon.transform.Cast<Transform>().ToArray())
            {
                if (!KeptDungeonChildren.Contains(child.name))
                    Object.DestroyImmediate(child.gameObject);
            }

            // Black overlay behind the HUD, used by DelverFall.
            var fadeObject = new GameObject("Fall Fade", typeof(RectTransform), typeof(Image));
            var fadeRect = (RectTransform)fadeObject.transform;
            fadeRect.SetParent(hud.transform, false);
            fadeRect.SetAsFirstSibling();
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = Vector2.zero;
            fadeRect.offsetMax = Vector2.zero;
            var fade = fadeObject.GetComponent<Image>();
            fade.color = new Color(0f, 0f, 0f, 0f);
            fade.raycastTarget = false;

            var fall = player.GetComponent<DelverFall>();
            if (fall == null)
                fall = player.AddComponent<DelverFall>();
            Set(fall, "fade", fade);

            var follow = camera.GetComponent<CameraFollow>();
            if (follow == null)
                follow = camera.AddComponent<CameraFollow>();
            Set(follow, "target", player.transform);

            var ambience = camera.GetComponent<DungeonAmbience>();
            if (ambience == null)
                ambience = camera.AddComponent<DungeonAmbience>();
            Set(ambience, "profile", LoadProfile<AmbienceProfile>("Ambience_Default"));


            Set(player.GetComponent<DelverHands>(), "farAlcove", null);
            EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }

        private static bool BuildStations(Scene scene)
        {
            GameObject dungeon = Root(scene, "Dungeon");
            GameObject player = Root(scene, "Delver");
            var hands = player != null ? player.GetComponent<DelverHands>() : null;
            var hud = Object.FindAnyObjectByType<PrototypeHud>();
            Transform grid = dungeon != null ? dungeon.transform.Find("Dungeon Grid") : null;
            if (hands == null || hud == null || grid == null)
            {
                Debug.LogError("Gym scene is missing the Delver, the HUD or the Dungeon Grid; delete Assets/Scenes/Gym.unity and use OSR > Open Gym.");
                return false;
            }

            GameObject old = Root(scene, GymRootName);
            if (old != null)
                Object.DestroyImmediate(old);

            var gym = new GameObject(GymRootName).transform;
            SceneManager.MoveGameObjectToScene(gym.gameObject, scene);
            var context = new Context(gym, dungeon.transform);
            var presentation = gym.gameObject.AddComponent<Gym3D>();
            Set(presentation, "kit", AssetDatabase.LoadAssetAtPath<GameObject>(ArtPath + "Models/GymKit.fbx").transform);
            Set(dungeon.GetComponent<Dungeon3D>(), "gym", presentation);

            grid.position = new Vector3(0f, 0f, grid.position.z);
            var floor = new HashSet<Vector2Int>();
            var trapdoors = new List<Trapdoor>();
            var climbs = new List<RubbleClimb>();

            // Aisle along the hall; the start is its west end.
            AddRect(floor, 1, 14, 62, 21);
            MovePlayer(player, Tiles(3, 18));
            Place(dungeon.transform.Find("Loose Ten-foot Pole"), Tiles(6, 18));
            context.Label("START\nlantern and pole", Tiles(4, 20.6f));

            BuildDoorStation(context, floor);
            BuildPlateStation(context, floor, dungeon.transform);
            trapdoors.Add(BuildTrapdoorStation(context, floor, climbs, hud, "Trapdoor A (ledge)", passageLeft: 10, passageWidth: 4, lidLeft: 11));
            trapdoors.Add(BuildTrapdoorStation(context, floor, climbs, hud, "Trapdoor B (full width)", passageLeft: 24, passageWidth: 3, lidLeft: 24));

            Tripwire tripwire = BuildTripwireStation(context, floor);

            TrackField tracks = BuildTracksStation(context, floor, player);

            BuildZooStation(context, floor);

            BuildFireStation(context, floor, player, hands, tracks, gym);

            BuildSwitches(context, floor, player, hands, dungeon.transform, trapdoors, tripwire);

            PaintTiles(grid, floor);

            SetArray(hands, "trapdoors", trapdoors);
            WireBoltTarget(player, hands);
            var tripwires = new[] { tripwire };
            SetArray(hands, "tripwires", tripwires);
            SetArray(player.GetComponent<PrototypePlayer>(), "tripwires", tripwires);
            Set(tripwire, "lantern", new SerializedObject(hands).FindProperty("lantern").objectReferenceValue);
            SetArray(player.GetComponent<PrototypePlayer>(), "climbs", climbs);
            Set(player.GetComponent<DelverFall>(), "profile", LoadProfile<DelverProfile>("Delver_Default"));
            var light = Object.FindAnyObjectByType<ExpeditionLight>();
            if (light != null)
            {
                SetArray(light, "drafts", trapdoors);
                // Ten minutes of light: the gym is for testing, not for the light budget.
                Set(light, "profile", LoadProfile<LanternProfile>("Lantern_Long"));
            }

            EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }

        // Tile coordinates of each station's arrival point, its return plate and (for traps) its reset lever.
        private static readonly Vector2 HubArrival = new Vector2(1.5f, 18f);
        private static readonly (string Name, Vector2 Arrival, Vector2 Back)[] Destinations =
        {
            ("Doors", new Vector2(14.5f, 24.5f), new Vector2(14.5f, 22.5f)),
            ("Pressure plate", new Vector2(44f, 26.5f), new Vector2(42.5f, 28.5f)),
            ("Trapdoor A", new Vector2(12f, 18.5f), new Vector2(9.5f, 20.5f)),
            ("Trapdoor B", new Vector2(25.5f, 18.5f), new Vector2(22.5f, 20.5f)),
            ("Tripwire", new Vector2(47.5f, 18.5f), new Vector2(44.5f, 20.5f)),
            ("Tracks", new Vector2(64.5f, 19f), new Vector2(64.5f, 21f)),
            ("Zoo", new Vector2(98.5f, 18.5f), new Vector2(98.5f, 15.5f)),
            ("Fire", new Vector2(163.5f, 19.5f), new Vector2(163.5f, 22f))
        };

        /// <summary>
        /// Teleport hub west of the start (one plate per station), a return plate at every station and in every pit,
        /// and a reset lever at every trap station. Plates and levers take their look and sound from their profiles.
        /// </summary>
        private static void BuildSwitches(Context context, HashSet<Vector2Int> floor, GameObject player, DelverHands hands,
            Transform dungeon, List<Trapdoor> trapdoors, Tripwire tripwire)
        {
            AddRect(floor, -14, 12, 0, 23);
            context.Label("TELEPORT HUB\nstep on a plate", Tiles(-6.5f, 18f));
            Transform root = context.Child("Switches", Vector2.zero);
            var plates = new List<TriggerPlate>();
            var arrivals = new List<Vector2>();

            Teleporter home = BuildTeleporter(context, root, "Teleport to Hub", Tiles(HubArrival.x, HubArrival.y), recallTools: true);
            arrivals.Add(Tiles(HubArrival.x, HubArrival.y));
            for (int n = 0; n < Destinations.Length; n++)
            {
                var (name, arrival, back) = Destinations[n];
                Teleporter there = BuildTeleporter(context, root, $"Teleport to {name}", Tiles(arrival.x, arrival.y), recallTools: false);
                arrivals.Add(Tiles(arrival.x, arrival.y));
                bool top = n < 4;
                Vector2 plate = new Vector2(-12.5f + (n % 4) * 4f, top ? 20f : 16f);
                plates.Add(BuildPlate(context, root, $"Hub Plate {name}", Tiles(plate.x, plate.y), there));
                context.Label(name.ToUpperInvariant().Replace(' ', '\n'), Tiles(plate.x, top ? 22f : 14f));
                plates.Add(BuildPlate(context, root, $"Return Plate {name}", Tiles(back.x, back.y), home));
                context.Label("BACK", Tiles(back.x, back.y + 1.3f));
            }

            foreach (Trapdoor trapdoor in trapdoors)
            {
                Vector2 landing = trapdoor.PitLanding.position;
                Vector2 back = landing + new Vector2(-1.25f, -1f);
                plates.Add(BuildPlate(context, root, $"Return Plate {trapdoor.name} Pit", back, home));
                context.Label("BACK", back + new Vector2(0f, 0.65f));
            }

            var player2 = player.GetComponent<PrototypePlayer>();
            var levers = new List<Lever>();
            var plateTrap = dungeon.Find("Pressure Plate") != null ? dungeon.Find("Pressure Plate").GetComponent<PressurePlateTrap>() : null;
            levers.Add(BuildReset(context, root, "Pressure plate", Tiles(48.5f, 28.5f), Tiles(52f, 26f), new Vector2(10.5f, 4.5f), hands, plateTrap));
            // Trapdoor areas reach from the aisle down into the pit, so a lantern dropped there comes back.
            int[] passageLefts = { 10, 24 };
            float[] leverXs = { 14.5f, 28.5f };
            for (int i = 0; i < trapdoors.Count && i < passageLefts.Length; i++)
            {
                int pitLeft = passageLefts[i] - 2;
                levers.Add(BuildReset(context, root, trapdoors[i].name, Tiles(leverXs[i], 20.5f), Tiles(pitLeft + 4f, -1f),
                    new Vector2(5f, 15f), hands, trapdoors[i]));
            }

            levers.Add(BuildReset(context, root, "Tripwire", Tiles(50.5f, 20.5f), Tiles(47f, 9f), new Vector2(5f, 6f), hands, tripwire));

            var fire = context.Root.GetComponentInChildren<FireField>(true);
            var seed = context.Root.GetComponentInChildren<OilTrailSeed>(true);
            var burning = player.GetComponent<DelverBurning>();
            levers.Add(BuildReset(context, root, "Fire", Tiles(163.5f, 15.5f), Tiles(176.5f, 19f), new Vector2(15f, 5.5f), hands,
                fire, seed, burning));

            SetArray(player2, "levers", levers);

            var teleport = player.GetComponent<DelverTeleport>();
            if (teleport == null)
                teleport = player.AddComponent<DelverTeleport>();
            Set(teleport, "profile", LoadProfile<DelverProfile>("Delver_Default"));
            Set(teleport, "visual", player.transform);
            Set(teleport, "hands", hands);
            Set(teleport, "cameraFollow", Object.FindAnyObjectByType<CameraFollow>());

            // An arrival on a plate would bounce the delver straight back.
            foreach (Vector2 arrival in arrivals)
            foreach (TriggerPlate plate in plates)
            {
                if (plate.GetComponent<Collider2D>().OverlapPoint(arrival))
                    Debug.LogError($"Gym: arrival point {arrival} lies on {plate.name}.", plate);
            }
        }

        private static Teleporter BuildTeleporter(Context context, Transform parent, string name, Vector2 arrival, bool recallTools)
        {
            Transform teleporter = context.Child(name, arrival, parent);
            Transform point = context.Child("Arrival", arrival, teleporter);
            var target = teleporter.gameObject.AddComponent<Teleporter>();
            Set(target, "destination", point);
            var config = new SerializedObject(target);
            config.FindProperty("recallTools").boolValue = recallTools;
            config.ApplyModifiedPropertiesWithoutUndo();
            return target;
        }

        private static TriggerPlate BuildPlate(Context context, Transform parent, string name, Vector2 position, params MonoBehaviour[] targets)
        {
            Transform plateObject = context.Child(name, position, parent);
            var profile = LoadProfile<TriggerPlateProfile>("TriggerPlate_Default");
            SpriteRenderer sprite = context.AddSprite("Plate", profile.ReleasedSprite, plateObject, Vector2.zero, 0f, 1f, Vector2.one * Tile);
            // Above floor tiles (-3), with substance patches.
            sprite.sortingOrder = -2;
            var trigger = plateObject.gameObject.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            // A little smaller than the stone, so brushing its edge does not press it.
            trigger.size = new Vector2(0.4f, 0.4f);
            var plate = plateObject.gameObject.AddComponent<TriggerPlate>();
            Set(plate, "profile", profile);
            Set(plate, "plate", sprite);
            SetArray(plate, "targets", targets);
            return plate;
        }

        /// <summary>A reset lever against a wall and the reset it drives (area centred on <paramref name="centre"/>).</summary>
        private static Lever BuildReset(Context context, Transform parent, string name, Vector2 leverAt, Vector2 centre, Vector2 size,
            DelverHands hands, params MonoBehaviour[] elements)
        {
            Transform resetObject = context.Child($"Reset {name}", centre, parent);
            var reset = resetObject.gameObject.AddComponent<StationReset>();
            SetArray(reset, "elements", elements.Where(element => element != null).ToList());
            Set(reset, "hands", hands);
            var config = new SerializedObject(reset);
            config.FindProperty("areaSize").vector2Value = size;
            config.ApplyModifiedPropertiesWithoutUndo();

            Transform leverObject = context.Child($"Reset Lever {name}", leverAt, parent);
            var profile = LoadProfile<LeverProfile>("Lever_Default");
            SpriteRenderer sprite = context.AddSprite("Lever", profile.OffSprite, leverObject, Vector2.zero, 0f, 1f, Vector2.one * Tile);
            sprite.sortingOrder = 1;
            var block = leverObject.gameObject.AddComponent<BoxCollider2D>();
            block.size = new Vector2(0.3f, 0.3f);
            var lever = leverObject.gameObject.AddComponent<Lever>();
            Set(lever, "profile", profile);
            Set(lever, "handle", sprite);
            SetArray(lever, "targets", new MonoBehaviour[] { reset });
            context.Label("RESET", leverAt + new Vector2(0f, 0.45f));
            return lever;
        }

        private static void BuildDoorStation(Context context, HashSet<Vector2Int> floor)
        {
            AddRect(floor, 14, 22, 37, 25);
            context.Label("DOORS AND LOCKS", Tiles(26, 21.4f));
            var keyPrefab = AssetDatabase.LoadAssetAtPath<KeyPickup>(ArtPath + "Doors/Key.prefab");
            for (int n = 0; n < DoorPrefabs.Length; n++)
            {
                int left = 15 + n * 5;
                AddRect(floor, left, 26, left + 1, 27);
                AddRect(floor, left - 1, 28, left + 2, 31);
                var prefab = AssetDatabase.LoadAssetAtPath<Door>(ArtPath + DoorPrefabs[n]);
                if (prefab != null)
                    context.Instantiate(prefab.gameObject, Tiles(left + 1, 27, prefab.transform.position.z));
                else
                    Debug.LogWarning($"Gym: door prefab {DoorPrefabs[n]} not found.");

                if (keyPrefab != null && prefab != null && prefab.HasLock)
                {
                    var key = context.Instantiate(keyPrefab.gameObject, Tiles(left + 1, 23.5f, keyPrefab.transform.position.z));
                    Set(key.GetComponent<KeyPickup>(), "lockProfile", prefab.Lock);
                }
            }
        }

        private static void BuildPlateStation(Context context, HashSet<Vector2Int> floor, Transform dungeon)
        {
            AddRect(floor, 42, 22, 49, 29);
            AddRect(floor, 50, 25, 61, 27);
            AddRect(floor, 58, 23, 61, 29);
            context.Label("PRESSURE PLATE", Tiles(46, 21.4f));
            Vector2 plate = Tiles(54, 26.5f);
            Place(dungeon.Find("Pressure Plate"), plate);
            Place(dungeon.Find("Dropped Grate"), plate + new Vector2(0.71f, 0f));
            Place(dungeon.Find("Recessed Grate Track"), plate + new Vector2(0.71f, 0f));
        }

        /// <summary>
        /// A passage south from the aisle with a 3×3-tile lid across it, and a pit below the hall with rubble
        /// that climbs out beside the lid. A wider passage leaves a one-tile ledge west of the lid.
        /// </summary>
        private static Trapdoor BuildTrapdoorStation(Context context, HashSet<Vector2Int> floor, List<RubbleClimb> climbs,
            PrototypeHud hud, string name, int passageLeft, int passageWidth, int lidLeft)
        {
            int passageRight = passageLeft + passageWidth - 1;
            AddRect(floor, passageLeft, 2, passageRight, 13);
            AddRect(floor, passageLeft - 2, 0, passageRight + 2, 1);
            context.Label(name.ToUpperInvariant(), Tiles(passageLeft + passageWidth * 0.5f, 14.6f));

            // Pit: a dark room below the hall, reachable only by falling.
            int pitLeft = passageLeft - 2;
            AddRect(floor, pitLeft, -16, pitLeft + 7, -9);
            var pit = context.Child($"{name} Pit", Tiles(pitLeft + 4, -12.5f));
            var landing = context.Child("Pit Landing", Tiles(pitLeft + 4, -12.5f), pit);

            var rubble = context.Child("Rubble Slope", Tiles(pitLeft + 4, -9.6f), pit);
            for (int n = 0; n < 4; n++)
                context.AddSprite("Rubble", context.Rubble, rubble, new Vector2(-0.6f + n * 0.4f, (n % 2) * 0.12f), 25f + n * 31f, 0.55f, Vector2.one * Tile);

            var exit = context.Child($"{name} Exit", Tiles(passageLeft + passageWidth * 0.5f, 10.5f), pit);
            var climb = rubble.gameObject.AddComponent<RubbleClimb>();
            Set(climb, "profile", LoadProfile<RubbleClimbProfile>("RubbleClimb_Default"));
            Set(climb, "hud", hud);
            Set(climb, "exitPoint", exit);
            climbs.Add(climb);

            // Lid: trigger on the trapdoor itself, hinge gap along the edge facing the aisle.
            Vector2 centre = Tiles(lidLeft + 1.5f, 7.5f);
            var trapdoorObject = context.Child(name, centre).gameObject;
            var lid = trapdoorObject.AddComponent<BoxCollider2D>();
            lid.isTrigger = true;
            lid.size = new Vector2(3 * Tile, 3 * Tile);
            var renderer = trapdoorObject.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = context.LitMaterial;
            renderer.sortingOrder = -1;

            var hingeObject = context.Child("Hinge Gap", centre + new Vector2(0f, 0.64f), trapdoorObject.transform);
            var hinge = hingeObject.gameObject.AddComponent<BoxCollider2D>();
            hinge.isTrigger = true;
            hinge.size = new Vector2(3 * Tile, 0.22f);
            var socket = context.Child("Pole Socket", centre + new Vector2(0f, 0.64f), trapdoorObject.transform);

            var trapdoor = trapdoorObject.AddComponent<Trapdoor>();
            Set(trapdoor, "lid", lid);
            Set(trapdoor, "hinge", hinge);
            Set(trapdoor, "lidRenderer", renderer);
            var profile = LoadProfile<TrapdoorProfile>("Trapdoor_Default");
            Set(trapdoor, "profile", profile);
            Set(trapdoor, "poleSocket", socket);
            Set(trapdoor, "pitLanding", landing);
            renderer.sprite = profile.ClosedSprite;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = Vector2.one * (3f * Tile);
            return trapdoor;
        }

        /// <summary>
        /// A passage south from the aisle with a wire across it and two holes in its east wall on the wire's row,
        /// firing west. The aisle side leaves room to cut the wire with the pole from outside the line of fire.
        /// </summary>
        private static Tripwire BuildTripwireStation(Context context, HashSet<Vector2Int> floor)
        {
            const int passageLeft = 46;
            const int passageRight = 48;
            const int wireRow = 10;
            AddRect(floor, passageLeft, 7, passageRight, 13);
            AddRect(floor, 43, 4, 51, 6);
            context.Label("TRIPWIRE", Tiles(47.5f, 14.6f));

            Vector2 centre = Tiles(passageLeft + 1.5f, wireRow + 0.5f);
            var wireObject = context.Child("Tripwire", centre).gameObject;
            var wire = wireObject.AddComponent<BoxCollider2D>();
            wire.isTrigger = true;
            wire.size = new Vector2(3 * Tile, 0.08f);
            SpriteRenderer intact = context.AddSprite("Wire", context.WireIntact, wireObject.transform, Vector2.zero, 0f, 1f);
            intact.sortingOrder = 1;
            SpriteRenderer cut = context.AddSprite("Cut Wire", context.WireCut, wireObject.transform, Vector2.zero, 0f, 1f);
            cut.sortingOrder = 1;
            cut.enabled = false;

            // Lane origins sit just outside the east wall face; the hole art sits on the face itself.
            float wallFace = (passageRight + 1) * Tile;
            var holes = new List<Transform>();
            var bolts = new List<SpriteRenderer>();
            foreach (float offset in new[] { -0.12f, 0.12f })
            {
                // Holes fire along their +X axis: turned 180° to fire west.
                Transform hole = context.Child("Bolt Hole", new Vector2(wallFace - 0.12f, centre.y + offset), wireObject.transform);
                hole.rotation = Quaternion.Euler(0f, 0f, 180f);
                holes.Add(hole);
                context.AddSprite("Wall Hole", context.WallHole, wireObject.transform, new Vector2(wallFace + 0.07f - centre.x, offset), 0f, 1f)
                    .sortingOrder = 2;
                SpriteRenderer bolt = context.AddSprite("Bolt", context.Bolt, wireObject.transform, new Vector2(wallFace - 0.12f - centre.x, offset), 180f, 1f);
                bolt.sortingOrder = 4;
                bolt.enabled = false;
                bolts.Add(bolt);
            }

            var tripwire = wireObject.AddComponent<Tripwire>();
            Set(tripwire, "profile", LoadProfile<TripwireProfile>("Tripwire_Default"));
            SetArray(tripwire, "holes", holes);
            SetArray(tripwire, "bolts", bolts);
            Set(tripwire, "intactWire", intact);
            Set(tripwire, "cutWire", cut);
            return tripwire;
        }

        /// <summary>
        /// Substance tracks: one patch of each substance in a row along the aisle, open floor beyond them to walk
        /// trails on. Substance assets are created with the design's starting values only if missing, so tuning
        /// done in the Inspector survives a rebuild.
        /// </summary>
        private static TrackField BuildTracksStation(Context context, HashSet<Vector2Int> floor, GameObject player)
        {
            AddRect(floor, 63, 14, 97, 21);
            context.Label("TRACKS\nstep in, walk on", Tiles(80, 20.6f));

            SubstanceDefinition[] substances =
            {
                EnsureSubstance(SubstanceKind.Water, new Color(0.35f, 0.45f, 0.55f, 0.45f), 6, 20f, 45f),
                EnsureSubstance(SubstanceKind.Blood, new Color(0.45f, 0.05f, 0.05f, 0.9f), 14, 120f, 900f),
                EnsureSubstance(SubstanceKind.Chalk, new Color(0.92f, 0.9f, 0.84f, 0.85f), 10, 300f, 600f),
                EnsureSubstance(SubstanceKind.Oil, new Color(0.08f, 0.07f, 0.06f, 0.9f), 20, 300f, 1200f),
                EnsureSubstance(SubstanceKind.Mud, new Color(0.35f, 0.24f, 0.14f, 0.9f), 12, 180f, 900f)
            };

            for (int n = 0; n < substances.Length; n++)
            {
                SubstanceDefinition substance = substances[n];
                SubstanceProfile profile = substance.Profile;
                BuildSubstancePatch(context, $"{substance.Kind} Patch", substance, Tiles(67 + 7 * n, 16f), (n % 2) * 180f);
                context.Label($"{substance.Kind}\n{profile.StepsOnFeet} steps / {profile.SecondsOnFeet:0} s\nprints {profile.PrintLifetime:0} s",
                    Tiles(67 + 7 * n, 18.4f));
            }

            var field = context.Child("Track Field", Vector2.zero).gameObject.AddComponent<TrackField>();
            Set(field, "printSprite", context.BootPrint);
            Set(field, "smearSprite", context.Smear);
            Set(field, "material", context.LitMaterial);
            SetArray(field, "substances", substances);
            var config = new SerializedObject(field);
            config.FindProperty("sortingOrder").intValue = -1;
            config.ApplyModifiedPropertiesWithoutUndo();

            var maker = player.GetComponent<TrackMaker>();
            if (maker == null)
                maker = player.AddComponent<TrackMaker>();
            Set(maker, "field", field);
            Set(maker, "profile", LoadProfile<DelverProfile>("Delver_Default"));
            var aim = player.GetComponent<DelverAim>();
            if (aim != null)
                Set(maker, "facing", new SerializedObject(aim).FindProperty("rig").objectReferenceValue);
            return field;
        }

        /// <summary>
        /// Fire bay east of the Zoo: oil pool A, a seeded fuse of oil prints (with a diagonal kink) to pool B, pool C
        /// behind a wall stub for throws over a distance and against a wall, and open floor to lay own trails.
        /// Every oil patch in the Gym holds fuel.
        /// </summary>
        private static void BuildFireStation(Context context, HashSet<Vector2Int> floor, GameObject player,
            DelverHands hands, TrackField tracks, Transform gym)
        {
            AddRect(floor, 162, 14, 190, 23);
            // Wall stub from the north wall, between the start of the bay and pool C.
            for (int y = 20; y <= 23; y++)
            for (int x = 176; x <= 177; x++)
                floor.Remove(new Vector2Int(x, y));
            context.Label("FIRE\nRMB: throw the lantern\nOn fire? Run!", Tiles(166, 22.6f));

            var oil = AssetDatabase.LoadAssetAtPath<SubstanceDefinition>(ArtPath + "Substances/Oil.asset");
            Transform station = context.Child("Fire", Tiles(162, 14));
            BuildSubstancePatch(context, "Oil Pool A", oil, Tiles(167.5f, 17.5f), 0f, station, new Vector2(2f, 2f));
            BuildSubstancePatch(context, "Oil Pool B", oil, Tiles(184f, 17.5f), 180f, station, new Vector2(2f, 2f));
            BuildSubstancePatch(context, "Oil Pool C", oil, Tiles(180f, 22f), 0f, station, new Vector2(1.5f, 1f));

            var fire = context.Child("Fire Field", Vector2.zero, station).gameObject.AddComponent<FireField>();
            Set(fire, "profile", LoadProfile<FireProfile>("Fire_Default"));
            Set(fire, "tracks", tracks);
            Set(fire, "litMaterial", context.LitMaterial);
            var oilPatches = new List<SubstancePatch>();
            foreach (SubstancePatch patch in gym.GetComponentsInChildren<SubstancePatch>(true))
            {
                if (patch.Definition != null && patch.Definition.Kind == SubstanceKind.Oil)
                    oilPatches.Add(patch);
            }
            SetArray(fire, "oilPatches", oilPatches);
            Set(tracks, "fire", fire);
            Set(hands, "fire", fire);

            var seed = context.Child("Oil Fuse", Vector2.zero, station).gameObject.AddComponent<OilTrailSeed>();
            Set(seed, "field", tracks);
            Set(seed, "oil", oil);
            var fuse = new SerializedObject(seed);
            Vector2[] trail = Trail(0.36f, Tiles(169.7f, 17.5f), Tiles(174.5f, 17.5f), Tiles(177.2f, 18.7f), Tiles(181.8f, 18.7f));
            SerializedProperty points = fuse.FindProperty("points");
            points.arraySize = trail.Length;
            for (int i = 0; i < trail.Length; i++)
                points.GetArrayElementAtIndex(i).vector2Value = trail[i];
            fuse.ApplyModifiedPropertiesWithoutUndo();

            var burning = player.GetComponent<DelverBurning>();
            if (burning == null)
                burning = player.AddComponent<DelverBurning>();
            Transform oldFlame = player.transform.Find("On Fire");
            if (oldFlame != null)
                Object.DestroyImmediate(oldFlame.gameObject);
            var flame = new GameObject("On Fire").AddComponent<SpriteRenderer>();
            flame.transform.SetParent(player.transform, false);
            flame.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            flame.transform.localScale = Vector3.one * 1.3f;
            FireProfile fireProfile = LoadProfile<FireProfile>("Fire_Default");
            flame.sharedMaterial = fireProfile.FlameMaterial;
            flame.sortingOrder = 11;
            flame.enabled = false;
            Set(burning, "field", fire);
            Set(burning, "fireProfile", fireProfile);
            Set(burning, "flame", flame);
        }

        /// <summary>Points every <paramref name="step"/> world units along a polyline.</summary>
        private static Vector2[] Trail(float step, params Vector2[] corners)
        {
            var points = new List<Vector2> { corners[0] };
            float carried = 0f;
            for (int i = 1; i < corners.Length; i++)
            {
                Vector2 from = corners[i - 1];
                Vector2 direction = corners[i] - from;
                float length = direction.magnitude;
                direction /= length;
                for (float at = step - carried; at <= length; at += step)
                    points.Add(from + direction * at);
                carried = (carried + length) % step;
            }

            return points.ToArray();
        }

        private static void BuildSubstancePatch(Context context, string name, SubstanceDefinition substance,
            Vector2 position, float angle, Transform parent = null, Vector2? size = null)
        {
            Vector2 area = size ?? new Vector2(0.9f, 0.68f);
            var patchObject = context.Child(name, position, parent);
            SpriteRenderer sprite = context.AddSprite("Patch", context.Patch, patchObject, Vector2.zero, angle, 2.4f, new Vector2(Tile, .75f * Tile));
            // The blob art covers the default trigger at scale 2.4; a bigger pool stretches it to match.
            sprite.transform.localScale = new Vector3(2.4f * area.x / 0.9f, 2.4f * area.y / 0.68f, 1f);
            sprite.color = substance.Color;
            // Patches sit above floor tiles (-3) and under prints (-1).
            sprite.sortingOrder = -2;
            var trigger = patchObject.gameObject.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = area;
            var patch = patchObject.gameObject.AddComponent<SubstancePatch>();
            Set(patch, "definition", substance);
            Set(patch, "sprite", sprite);
        }

        private static SubstanceDefinition EnsureSubstance(SubstanceKind kind, Color color, int steps, float seconds, float lifetime)
        {
            string folder = ArtPath + "Substances";
            string path = $"{folder}/{kind}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<SubstanceDefinition>(path);
            if (existing != null)
                return existing;

            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(ArtPath.TrimEnd('/'), "Substances");
            var created = ScriptableObject.CreateInstance<SubstanceDefinition>();
            created.Configure(kind, color, steps, seconds, lifetime);
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssets();
            return created;
        }

        private static void BuildZooStation(Context context, HashSet<Vector2Int> floor)
        {
            AddRect(floor, 98, 14, 161, 23);
            context.Label("ZOO / FURNITURE\nWalk into furniture to push\nPush near a corner to turn", Tiles(105, 22.65f));
            context.Label("GUARDROOM AND WORKSHOP", Tiles(120, 22.65f));
            context.Label("CHAPEL AND CRYPT", Tiles(136, 21.75f));
            context.Label("STORES AND CISTERN", Tiles(151.5f, 22.65f));
            Transform station = context.Child("Zoo", Tiles(105, 18));
            foreach (var (prefabName, x, y) in ZooProps)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<Furniture>($"{ArtPath}Furniture/{prefabName}.prefab");
                context.Instantiate(prefab.gameObject, Tiles(x, y, 0), station);
            }

            var oil = AssetDatabase.LoadAssetAtPath<SubstanceDefinition>(ArtPath + "Substances/Oil.asset");
            var water = AssetDatabase.LoadAssetAtPath<SubstanceDefinition>(ArtPath + "Substances/Water.asset");
            BuildSubstancePatch(context, "Spilled Oil", oil, Tiles(148.1f, 19.1f), 180f, station);
            BuildSubstancePatch(context, "Cistern Splash", water, Tiles(156.4f, 16.4f), 0f, station);
        }

        /// <summary>Makes the delver a bolt target that a hit knocks down.</summary>
        private static void WireBoltTarget(GameObject player, DelverHands hands)
        {
            var target = player.GetComponent<BoltTarget>();
            if (target == null)
                target = player.AddComponent<BoltTarget>();
            var hold = player.GetComponent<DelverHold>();
            if (hold == null)
                hold = player.AddComponent<DelverHold>();

            Set(hold, "target", target);
            Set(hold, "profile", LoadProfile<DelverProfile>("Delver_Default"));
            Set(hold, "hands", hands);
            var body = player.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(renderer => renderer.name == "Torso" || renderer.name == "Head" || renderer.name == "Hand Sprite")
                .ToList();
            SetArray(hold, "tinted", body);
        }

        private static void PaintTiles(Transform grid, HashSet<Vector2Int> floor)
        {
            Tilemap floors = grid.Find("Floor").GetComponent<Tilemap>();
            Tilemap walls = grid.Find("Walls").GetComponent<Tilemap>();
            var floorTile = AssetDatabase.LoadAssetAtPath<TileBase>(ArtPath + "Tiles/Flagstone.asset");
            var wallTile = AssetDatabase.LoadAssetAtPath<TileBase>(ArtPath + "Tiles/Masonry.asset");
            floors.ClearAllTiles();
            walls.ClearAllTiles();

            // Walls are derived like the generator does: every empty tile 8-adjacent to floor.
            var wallCells = new HashSet<Vector2Int>();
            foreach (Vector2Int cell in floor)
            {
                floors.SetTile(new Vector3Int(cell.x, cell.y, 0), floorTile);
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var next = new Vector2Int(cell.x + dx, cell.y + dy);
                    if (!floor.Contains(next))
                        wallCells.Add(next);
                }
            }

            foreach (Vector2Int cell in wallCells)
                walls.SetTile(new Vector3Int(cell.x, cell.y, 0), wallTile);

            if (walls.TryGetComponent(out TilemapCollider2D tilemapCollider))
                tilemapCollider.ProcessTilemapChanges();
            if (walls.TryGetComponent(out CompositeCollider2D composite))
                composite.GenerateGeometry();
        }

        private static void AddRect(HashSet<Vector2Int> floor, int left, int bottom, int right, int top)
        {
            for (int y = bottom; y <= top; y++)
            for (int x = left; x <= right; x++)
                floor.Add(new Vector2Int(x, y));
        }

        /// <summary>World position of a tile coordinate (tile x covers [x * 0.5, x * 0.5 + 0.5]).</summary>
        private static Vector2 Tiles(float x, float y)
        {
            return new Vector2(x * Tile, y * Tile);
        }

        private static Vector3 Tiles(float x, float y, float z)
        {
            return new Vector3(x * Tile, y * Tile, z);
        }

        private static void MovePlayer(GameObject player, Vector2 position)
        {
            player.transform.position = new Vector3(position.x, position.y, player.transform.position.z);
        }

        private static void Place(Transform target, Vector2 position)
        {
            if (target == null)
                return;

            target.position = new Vector3(position.x, position.y, target.position.z);
        }

        /// <summary>Profile assets hold the tuning numbers; the builder only assigns them.</summary>
        private static bool StationAssetsExist()
        {
            bool ok = true;
            foreach (string name in RequiredProfiles)
            {
                if (AssetDatabase.LoadAssetAtPath<ScriptableObject>($"{ProfilePath}{name}.asset") == null)
                {
                    Debug.LogError($"Gym: missing profile asset {ProfilePath}{name}.asset.");
                    ok = false;
                }
            }

            foreach (var (prefab, _, _) in ZooProps)
            {
                string path = $"{ArtPath}Furniture/{prefab}.prefab";
                var furniture = AssetDatabase.LoadAssetAtPath<Furniture>(path);
                if (furniture == null)
                {
                    Debug.LogError($"Gym: missing furniture prefab {path}.");
                    ok = false;
                    continue;
                }

                foreach (var piece in furniture.GetComponentsInChildren<Furniture>(true))
                {
                    if (new SerializedObject(piece).FindProperty("profile").objectReferenceValue != null)
                        continue;

                    Debug.LogError($"Gym: missing furniture profile on {piece.name} in {path}.");
                    ok = false;
                }
            }

            return ok;
        }

        private static T LoadProfile<T>(string name) where T : ScriptableObject
        {
            return AssetDatabase.LoadAssetAtPath<T>($"{ProfilePath}{name}.asset");
        }

        private static GameObject Root(Scene scene, string name)
        {
            return scene.GetRootGameObjects().FirstOrDefault(root => root.name == name);
        }

        private static void Set(Object target, string property, Object value)
        {
            if (target == null)
                return;

            var config = new SerializedObject(target);
            SerializedProperty field = config.FindProperty(property);
            if (field == null)
            {
                Debug.LogError($"Gym: {target.GetType().Name} has no serialized field '{property}'.");
                return;
            }

            field.objectReferenceValue = value;
            config.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray<T>(Object target, string property, IList<T> values) where T : Object
        {
            if (target == null)
                return;

            var config = new SerializedObject(target);
            SerializedProperty field = config.FindProperty(property);
            if (field == null)
            {
                Debug.LogError($"Gym: {target.GetType().Name} has no serialized field '{property}'.");
                return;
            }

            field.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                field.GetArrayElementAtIndex(i).objectReferenceValue = values[i];

            config.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Shared assets and helpers for building stations under the Gym root.</summary>
        private sealed class Context
        {
            private readonly Transform root;
            private readonly Font font;

            public Context(Transform root, Transform dungeon)
            {
                this.root = root;
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var plate = dungeon.Find("Pressure Plate");
                LitMaterial = plate != null ? plate.GetComponent<SpriteRenderer>().sharedMaterial : null;
                WallHole = LoadSprite(ArtPath + "Tripwire/WallHole.png");
                WireIntact = LoadSprite(ArtPath + "Tripwire/WireIntact.png");
                WireCut = LoadSprite(ArtPath + "Tripwire/WireCut.png");
                Bolt = LoadSprite(ArtPath + "Tripwire/Bolt.png");
                var decals = AssetDatabase.LoadAllAssetsAtPath(ArtPath + "Painted/Embers.png").OfType<Sprite>();
                BootPrint = decals.Single(sprite => sprite.name == "BootPrint");
                Patch = Smear = decals.Single(sprite => sprite.name == "Patch");
                Rubble = AssetDatabase.LoadAllAssetsAtPath(ArtPath + "Painted/Relics.png")
                    .OfType<Sprite>().Single(sprite => sprite.name == "Relics3");
            }

            public Transform Root => root;
            public Material LitMaterial { get; }
            public Sprite Rubble { get; }
            public Sprite WallHole { get; }
            public Sprite WireIntact { get; }
            public Sprite WireCut { get; }
            public Sprite Bolt { get; }
            public Sprite BootPrint { get; }
            public Sprite Smear { get; }
            public Sprite Patch { get; }

            public Transform Child(string name, Vector2 position, Transform parent = null)
            {
                var child = new GameObject(name).transform;
                child.SetParent(parent != null ? parent : root, false);
                child.position = position;
                return child;
            }

            public GameObject Instantiate(GameObject prefab, Vector3 position, Transform parent = null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent != null ? parent : root);
                instance.transform.position = position;
                return instance;
            }

            public SpriteRenderer AddSprite(string name, Sprite sprite, Transform parent, Vector2 offset, float angle, float scale, Vector2? size = null)
            {
                var piece = new GameObject(name).transform;
                piece.SetParent(parent, false);
                piece.localPosition = offset;
                piece.localRotation = Quaternion.Euler(0f, 0f, angle);
                piece.localScale = Vector3.one * scale;
                var renderer = piece.gameObject.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sharedMaterial = LitMaterial;
                if (size.HasValue)
                {
                    renderer.drawMode = SpriteDrawMode.Sliced;
                    renderer.size = size.Value;
                }
                return renderer;
            }

            /// <summary>World-space station sign; the font material is unlit, so it reads in the dark.</summary>
            public void Label(string text, Vector2 position)
            {
                var label = Child($"Label {text.Split('\n')[0]}", position);
                var mesh = label.gameObject.AddComponent<TextMesh>();
                mesh.text = text;
                mesh.font = font;
                mesh.fontSize = 48;
                mesh.characterSize = 0.035f;
                mesh.anchor = TextAnchor.MiddleCenter;
                mesh.alignment = TextAlignment.Center;
                mesh.color = new Color32(232, 214, 170, 200);
                var meshRenderer = label.GetComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = font.material;
                meshRenderer.sortingOrder = 50;
            }

            private static Sprite LoadSprite(string path)
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && (importer.textureType != TextureImporterType.Sprite || importer.spritePixelsPerUnit != 128f))
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 128f;
                    importer.filterMode = FilterMode.Point;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.SaveAndReimport();
                }

                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
        }
    }
}
