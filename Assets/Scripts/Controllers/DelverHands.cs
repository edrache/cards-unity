using UnityEngine;
using UnityEngine.InputSystem;

namespace OsrDungeon
{
    [RequireComponent(typeof(Rigidbody2D), typeof(DelverAim))]
    public sealed class DelverHands : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private Transform lantern;
        [SerializeField] private Transform lanternHand;
        [SerializeField] private Transform dungeon;
        [SerializeField] private GameObject loosePole;
        [SerializeField] private GameObject carriedPole;
        [SerializeField] private Transform farAlcove;
        [SerializeField] private PressurePlateTrap trap;
        [SerializeField] private ExpeditionHud hud;
        [SerializeField] private PoleContactFeedback poleFeedback;
        [Tooltip("Trapdoors that swallow a lantern set down on their lid when they open.")]
        [SerializeField] private Trapdoor[] trapdoors = new Trapdoor[0];
        [SerializeField] private PointerReticle reticle;
        [SerializeField, Min(0.1f)] private float pickupRange = 0.85f;
        [SerializeField, Min(0.1f)] private float oneHandedPoleRange = 1.45f;
        [Tooltip("Two-handed reach used when no pressure plate trap is assigned.")]
        [SerializeField, Min(0.1f)] private float twoHandedPoleRange = 2.5f;

        private readonly Collider2D[] poleTouches = new Collider2D[8];
        private DelverAim aim;
        private DelverFall fall;
        private Trapdoor jammedIn;
        private SpriteRenderer poleOnFloor;
        private InputAction lanternAction;
        private InputAction probeAction;
        private Rigidbody2D body;
        private Vector3 lanternGrip;
        private string lanternBinding;
        private string probeBinding;
        private string interactBinding;
        private string pointerInteract;
        private string pointerLantern;
        private string pointerProbe;
        private string feedback;
        private double feedbackUntil;

        public bool HoldsLantern { get; private set; } = true;
        public bool HoldsPole { get; private set; }
        // Trap and far alcove are optional: generated dungeons do not contain them yet.
        private float PoleRange => HoldsLantern ? oneHandedPoleRange : TwoHandedRange;
        private float TwoHandedRange => trap != null ? trap.TwoHandedRange : twoHandedPoleRange;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            TryGetComponent(out fall);
            aim = GetComponent<DelverAim>();
            poleOnFloor = loosePole.GetComponent<SpriteRenderer>();
            lanternGrip = lantern.localPosition;
            lanternAction = actions.FindAction("Player/Lantern", throwIfNotFound: true).Clone();
            probeAction = actions.FindAction("Player/Probe", throwIfNotFound: true).Clone();
            lanternBinding = ReadBindings(lanternAction);
            probeBinding = ReadBindings(probeAction);
            InputAction interact = actions.FindAction("Player/Interact", throwIfNotFound: true);
            interactBinding = ReadBindings(interact);
            pointerInteract = ReadBindings(interact, "Keyboard&Mouse");
            pointerLantern = ReadBindings(lanternAction, "Keyboard&Mouse");
            pointerProbe = ReadBindings(probeAction, "Keyboard&Mouse");
        }

        private void OnEnable()
        {
            lanternAction.Enable();
            probeAction.Enable();
            foreach (Trapdoor trapdoor in trapdoors)
            {
                if (trapdoor != null)
                    trapdoor.Opened += DropLanternIntoPit;
            }
        }

        private void OnDisable()
        {
            lanternAction.Disable();
            probeAction.Disable();
            foreach (Trapdoor trapdoor in trapdoors)
            {
                if (trapdoor != null)
                    trapdoor.Opened -= DropLanternIntoPit;
            }
            if (poleFeedback != null)
                poleFeedback.HidePreview();
        }

        private void OnDestroy()
        {
            lanternAction.Dispose();
            probeAction.Dispose();
        }

        private void Update()
        {
            // Mid-fall or mid-climb the hands are busy holding on.
            if (fall != null && fall.IsBusy)
                return;

            if (lanternAction.WasPressedThisFrame())
                ToggleLantern();

            // The pointer may reach as far as the pole does.
            if (HoldsPole)
                aim.RequestRange(PoleRange);

            if (probeAction.WasPressedThisFrame()
                && !(probeAction.activeControl?.device is Mouse && !aim.Captured))
            {
                if (trap != null && (probeAction.activeControl?.device is Gamepad || !aim.HasPointer))
                    UsePole(trap.transform.position);
                else
                    UsePoleAtPointer();
            }

            string hint = Time.timeAsDouble < feedbackUntil ? feedback : GetHint();
            hud.Show(HoldsLantern, HoldsPole, hint);
            if (aim.HasPointer)
                OfferPointerHints();
        }

        /// <summary>Tells the reticle what the hands can do with the item under the pointer.</summary>
        private void OfferPointerHints()
        {
            Vector2 pointer = aim.PointerWorld;
            if (!HoldsPole && loosePole.activeInHierarchy && poleOnFloor.bounds.Contains(new Vector3(pointer.x, pointer.y, poleOnFloor.bounds.center.z)))
            {
                bool reach = CanPickUpPole();
                reticle.Offer(reach ? $"{pointerInteract}  Pick up the pole" : "Ten-foot pole\nToo far to reach",
                    reach, PointerReticle.PriorityTarget);
            }
            else if (!HoldsLantern && ((Vector2)lantern.position - pointer).sqrMagnitude < 0.3f * 0.3f)
            {
                bool reach = aim.CanReach(lantern.position, pickupRange);
                reticle.Offer(reach ? $"{pointerLantern}  Pick up the lantern" : "Lantern\nToo far to reach",
                    reach, PointerReticle.PriorityTarget);
            }

            if (HoldsPole)
                reticle.Offer($"{pointerProbe}  Probe with the pole", true, PointerReticle.PriorityAmbient);
        }

        public bool TryPickUpPole(bool requireAim)
        {
            if (HoldsPole || !CanPickUpPole())
                return false;

            if (requireAim && !poleOnFloor.bounds.Contains((Vector3)aim.PointerWorld))
                return false;

            aim.Reach(0.13f);
            HoldsPole = true;
            loosePole.SetActive(false);
            carriedPole.SetActive(true);
            ShowFeedback("Pole equipped in right hand.");
            if (jammedIn != null)
            {
                // Pulling the pole out of the hinge re-arms the lid, even under the delver's feet.
                jammedIn.Unjam();
                jammedIn = null;
                ShowFeedback("The lid swings free again.");
            }

            return true;
        }

        private void ToggleLantern()
        {
            if (HoldsLantern)
            {
                lantern.SetParent(dungeon, true);
                lantern.position = body.position;
                HoldsLantern = false;
                feedbackUntil = 0;
            }
            else if (aim.CanReach(lantern.position, pickupRange))
            {
                lantern.SetParent(lanternHand, false);
                lantern.localPosition = lanternGrip;
                lantern.localRotation = Quaternion.identity;
                aim.Reach(0f);
                HoldsLantern = true;
                feedbackUntil = 0;
            }
            else
            {
                ShowFeedback("Return to the lantern to pick it up.");
            }
        }

        public void PreviewPole(bool visible)
        {
            if (visible && HoldsPole && aim.HasPointer)
                poleFeedback.Preview(aim.GetPoleContact(aim.PointerWorld, PoleRange));
            else
                poleFeedback.HidePreview();
        }

        public void UsePoleAtPointer()
        {
            UsePole(aim.PointerWorld);
        }

        private void UsePole(Vector2 requestedPoint)
        {
            if (!HoldsPole)
                return;

            DelverAim.PoleContact hit = aim.GetPoleContact(requestedPoint, PoleRange);
            if (!hit.HitSolid && TryStrikeTrapdoor(hit))
                return;

            if (trap == null)
            {
                aim.Reach(HoldsLantern ? 0.16f : 0.29f, !HoldsLantern);
                poleFeedback.Strike(hit, hit.HitSolid ? PoleTone.Wall : PoleTone.Floor);
                return;
            }

            bool wedged = !hit.HitSolid && trap.Target.OverlapPoint(hit.Point) && trap.Wedge();
            aim.Reach(HoldsLantern ? 0.16f : 0.29f, !HoldsLantern);
            poleFeedback.Strike(hit, wedged ? PoleTone.Jammed : hit.HitSolid ? PoleTone.Wall : PoleTone.Floor);
            if (wedged)
                ShowFeedback("The pole wedged the plate. The passage is clear.");
            else if (HoldsLantern && !hit.HitSolid && trap.State == PressurePlateTrap.TrapState.Armed
                && trap.Target.OverlapPoint(requestedPoint) && !trap.Target.OverlapPoint(hit.Point))
                ShowFeedback("Too far for one hand. Set down the lantern or move closer.");
        }

        /// <summary>A lantern set down on a lid falls with it and keeps burning at the bottom.</summary>
        private void DropLanternIntoPit(Trapdoor trapdoor)
        {
            if (!HoldsLantern && trapdoor.PitLanding != null && trapdoor.Lid.OverlapPoint(lantern.position))
                lantern.position = trapdoor.PitLanding.position;
        }

        /// <summary>Resolves a strike on a trapdoor: the hinge gap jams it, the lid sounds hollow or swings open.</summary>
        private bool TryStrikeTrapdoor(DelverAim.PoleContact hit)
        {
            int count = Physics2D.OverlapPoint(hit.Point, new ContactFilter2D { useTriggers = true }, poleTouches);
            Trapdoor struck = null;
            bool atHinge = false;
            for (int i = 0; i < count && !atHinge; i++)
            {
                Trapdoor trapdoor = poleTouches[i].GetComponentInParent<Trapdoor>();
                if (trapdoor == null || !trapdoor.Owns(poleTouches[i]))
                    continue;

                struck = trapdoor;
                atHinge = trapdoor.IsHinge(poleTouches[i]);
            }

            if (struck == null)
                return false;

            aim.Reach(HoldsLantern ? 0.16f : 0.29f, !HoldsLantern);
            if (atHinge && struck.StrikeHinge() == LidResponse.Jammed)
            {
                poleFeedback.Strike(hit, PoleTone.Jammed);
                JamPole(struck);
                return true;
            }

            LidResponse response = atHinge ? LidResponse.None : struck.Strike(!HoldsLantern);
            bool hollow = response == LidResponse.Hollow || response == LidResponse.SwungOpen;
            poleFeedback.Strike(hit, hollow ? PoleTone.Hollow : PoleTone.Floor);
            return true;
        }

        /// <summary>The pole stays wedged in the hinge; it is picked up again like a pole lying on the floor.</summary>
        private void JamPole(Trapdoor trapdoor)
        {
            HoldsPole = false;
            carriedPole.SetActive(false);
            Transform socket = trapdoor.PoleSocket != null ? trapdoor.PoleSocket : trapdoor.transform;
            loosePole.transform.SetPositionAndRotation(socket.position, socket.rotation);
            loosePole.SetActive(true);
            jammedIn = trapdoor;
            ShowFeedback("The pole jams the lid shut.");
        }

        private string GetHint()
        {
            if (farAlcove != null && CanReach(farAlcove.position))
                return "You reached the far alcove.";

            if (!HoldsPole && CanPickUpPole())
                return $"{interactBinding}   Pick up the pole";

            if (trap == null)
                return !HoldsLantern && aim.CanReach(lantern.position, pickupRange) ? $"{lanternBinding}   Pick up the lantern" : string.Empty;

            if (trap.State == PressurePlateTrap.TrapState.Sprung && trap.IsWithinProbeRange(body.position))
                return "The plate dropped a grate. Take the passage to the south.";

            if (HoldsPole && trap.State == PressurePlateTrap.TrapState.Armed
                && trap.IsWithinProbeRange(body.position) && aim.CanReach(trap.transform.position, trap.TwoHandedRange))
            {
                if (HoldsLantern && !aim.CanReach(trap.Target.ClosestPoint(body.position), oneHandedPoleRange))
                    return $"Aim at the plate. {lanternBinding} for a longer reach";

                return $"Aim at the plate and use LMB / {probeBinding}";
            }

            if (!HoldsLantern && aim.CanReach(lantern.position, pickupRange))
                return $"{lanternBinding}   Pick up the lantern";

            return string.Empty;
        }

        private void ShowFeedback(string message)
        {
            feedback = message;
            feedbackUntil = Time.timeAsDouble + 2.2;
        }

        private bool CanReach(Vector2 position)
        {
            return (position - body.position).sqrMagnitude <= pickupRange * pickupRange;
        }

        private bool CanPickUpPole()
        {
            return aim.CanReach(loosePole.transform.position, pickupRange);
        }

        private static string ReadBindings(InputAction action, string group = null)
        {
            string display = group == null
                ? action.GetBindingDisplayString(InputBinding.DisplayStringOptions.DontIncludeInteractions)
                : action.GetBindingDisplayString(InputBinding.MaskByGroup(group), InputBinding.DisplayStringOptions.DontIncludeInteractions);
            return display
                .Replace("Left Button", "LMB")
                .Replace("Right Button", "RMB")
                .Replace(" | ", " / ");
        }
    }
}
