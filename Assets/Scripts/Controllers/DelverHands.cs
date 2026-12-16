using System.Collections;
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
        [Tooltip("Tripwires the pole can cut.")]
        [SerializeField] private Tripwire[] tripwires = new Tripwire[0];
        [SerializeField] private PointerReticle reticle;
        [Tooltip("Fire the lantern lights: thrown or set down on oil. Optional.")]
        [SerializeField] private FireField fire;
        [SerializeField] private DelverProfile profile;

        private readonly Collider2D[] poleTouches = new Collider2D[8];
        private DelverAim aim;
        private Delver3D traveller;
        private DelverFall fall;
        private DelverHold hold;
        private DelverTeleport teleport;
        private Trapdoor jammedIn;
        private SpriteRenderer poleOnFloor, poleInHand, poleShade;
        private Transform lampArt;
        private Vector3 lampOffset;
        private InputAction lanternAction;
        private InputAction probeAction;
        private InputAction throwAction;
        private InputDevice probeDevice;
        private bool mouseThrow;
        private Rigidbody2D body;
        private Vector3 lanternGrip;
        private string lanternBinding;
        private string probeBinding;
        private string interactBinding;
        private string pointerInteract;
        private string pointerLantern;
        private string pointerProbe;
        private string pointerThrow;
        private string keyProbe;
        private string feedback;
        private double feedbackUntil;
        private string urgentHint = string.Empty;
        private Coroutine flight;

        internal Transform LoosePole => loosePole.transform;
        internal event System.Action PolePickedUp;
        internal event System.Action<Vector3> PoleProbed;

        public bool HoldsLantern { get; private set; } = true;
        public bool HoldsPole { get; private set; }
        public bool LanternInFlight { get; private set; }
        public float FlightProgress { get; private set; }
        public float FlightHeight => LanternInFlight ? Mathf.Sin(Mathf.PI * FlightProgress) * profile.ThrowArcHeight : 0f;
        /// <summary>The pole is out of the hands: on the floor or jammed in a hinge.</summary>
        public bool PoleLying => !HoldsPole && loosePole != null && loosePole.activeSelf;
        public Vector2 LoosePolePosition => loosePole.transform.position;
        public Vector2 LanternPosition => lantern.position;
        // Trap and far alcove are optional: generated dungeons do not contain them yet.
        // Elements disable themselves when their profile is missing; treat them as absent.
        private bool PlateActive => trap != null && trap.isActiveAndEnabled;
        private static bool IsActive(Behaviour element) => element != null && element.isActiveAndEnabled;
        internal float PoleLength => poleOnFloor.size.x;
        internal float PickupGripLimit => DelverRig.PickupLimit(PoleLength, traveller.Proportions.bodyScale);
        internal float PoleRange => aim.Uses3DView ? DelverRig.MaxExtension(PoleLength) + traveller.ArmReach
            : PlateActive ? trap.ProbeRange : profile.PoleRange;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
                return;
            }
            body = GetComponent<Rigidbody2D>();
            TryGetComponent(out fall);
            TryGetComponent(out hold);
            TryGetComponent(out teleport);
            aim = GetComponent<DelverAim>();
            TryGetComponent(out traveller);
            poleOnFloor = loosePole.GetComponent<SpriteRenderer>();
            poleInHand = carriedPole.GetComponent<SpriteRenderer>();
            lanternGrip = lantern.localPosition;
            if (profile.Limbs?.shadow != null)
            {
                lampArt = lantern.GetComponentInChildren<SpriteRenderer>().transform;
                lampOffset = lampArt.localPosition;
                var glow = DelverLimbs.Make(lampArt, poleInHand.sharedMaterial, "Flame glow", profile.Limbs.shadow, -1);
                glow.size = Vector2.one * .91f;
                glow.color = new Color(1f, .45f, .22f, .65f);
                poleShade = DelverLimbs.Make(carriedPole.transform, poleInHand.sharedMaterial, "Shaft shade", poleInHand.sprite, 1);
                poleShade.color = new Color(.13f, .032f, .084f, .68f);
            }
            lanternAction = actions.FindAction("Player/Lantern", throwIfNotFound: true).Clone();
            probeAction = actions.FindAction("Player/Probe", throwIfNotFound: true).Clone();
            throwAction = actions.FindAction("Player/Throw", throwIfNotFound: true).Clone();
            // A quick click can release activeControl before Update checks the UI.
            probeAction.performed += context => probeDevice = context.control.device;
            throwAction.performed += context => mouseThrow = context.control.device is Mouse;
            lanternBinding = ReadBindings(lanternAction);
            probeBinding = ReadBindings(probeAction);
            InputAction interact = actions.FindAction("Player/Interact", throwIfNotFound: true);
            interactBinding = ReadBindings(interact);
            pointerInteract = ReadBindings(interact, "Keyboard&Mouse");
            pointerLantern = ReadBindings(lanternAction, "Keyboard&Mouse");
            pointerProbe = ReadBindings(probeAction, "Keyboard&Mouse");
            pointerThrow = ReadBindings(throwAction, "Keyboard&Mouse");
            keyProbe = ReadKeyboardBinding(probeAction);
        }

        private void OnEnable()
        {
            lanternAction.Enable();
            probeAction.Enable();
            throwAction.Enable();
            foreach (Trapdoor trapdoor in trapdoors)
            {
                if (trapdoor != null)
                    trapdoor.Opened += DropLanternIntoPit;
            }
        }

        private void OnDisable()
        {
            // Awake stopped early for a missing profile: nothing was set up to undo.
            if (profile == null)
                return;

            lanternAction.Disable();
            probeAction.Disable();
            throwAction.Disable();
            if (LanternInFlight)
            {
                // The flight coroutine stops with the component: land the lantern where it is.
                StopAllCoroutines();
                LanternInFlight = false;
            }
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
            // Null when Awake stopped early for a missing profile.
            lanternAction?.Dispose();
            probeAction?.Dispose();
            throwAction?.Dispose();
        }

        private void Update()
        {
            // Mid-fall or mid-climb the hands are busy holding on.
            if (fall != null && fall.IsBusy)
                return;

            // Knocked down, stepping over a wire or mid-teleport: no hands, but the HUD still tells what happened.
            if ((hold != null && hold.IsBusy) || (teleport != null && teleport.IsBusy))
            {
                hud.Show(HoldsLantern, HoldsPole, urgentHint.Length > 0 ? urgentHint
                    : Time.timeAsDouble < feedbackUntil ? feedback : string.Empty);
                poleFeedback.HidePreview();
                return;
            }

            // Read before the lantern can leave the hand this frame: the same right click must not throw and probe.
            bool lanternHeldAtStart = HoldsLantern;
            if (lanternAction.WasPressedThisFrame())
                ToggleLantern();

            if (throwAction.WasPressedThisFrame() && (!mouseThrow || aim.PointerInWorld))
                ThrowLantern(mouseThrow);

            // A lantern on the floor is an open flame: oil that reaches it catches.
            if (fire != null && !HoldsLantern && !LanternInFlight)
                fire.TryIgnite(lantern.position);

            // While the lantern is held the right mouse button throws it; the pole is probed with the key.
            bool mouseProbe = probeDevice is Mouse;
            if (probeAction.WasPressedThisFrame()
                && !(mouseProbe && (!aim.PointerInWorld || lanternHeldAtStart || HoldsLantern)))
            {
                if (PlateActive && (probeDevice is Gamepad || !aim.HasPointer))
                    UsePole(aim.GetPoleContact(trap.transform.position, PoleRange));
                else
                    UsePoleAtPointer();
            }

            string hint = urgentHint.Length > 0 ? urgentHint : Time.timeAsDouble < feedbackUntil ? feedback : GetHint();
            hud.Show(HoldsLantern, HoldsPole, hint);
            if (aim.HasPointer)
                OfferPointerHints();
        }

        /// <summary>Tells the reticle what the hands can do with the item under the pointer.</summary>
        private void OfferPointerHints()
        {
            Vector2 pointer = aim.PointerWorld;
            if (!HoldsPole && loosePole.activeInHierarchy && OverPole(pointer))
            {
                bool reach = CanPickUpPole();
                if (reach || !aim.Uses3DView || aim.HasClearPath(loosePole.transform.position))
                    reticle.Offer(reach ? $"{pointerInteract}  Pick up the pole" : "Ten-foot pole\nToo far to reach",
                        reach, PointerReticle.PriorityTarget);
            }
            else if (!HoldsLantern && !LanternInFlight && ((Vector2)lantern.position - pointer).sqrMagnitude < 0.3f * 0.3f)
            {
                bool reach = aim.CanReach(lantern.position, profile.PickupRange);
                if (reach || !aim.Uses3DView || aim.HasClearPath(lantern.position))
                    reticle.Offer(reach ? $"{pointerLantern}  Pick up the {hud.LightNoun}" : $"{hud.LightName}\nToo far to reach",
                        reach, PointerReticle.PriorityTarget);
            }

            foreach (Tripwire tripwire in tripwires)
            {
                if (IsActive(tripwire) && tripwire.CanStepOver(body) && tripwire.IsStruckAt(pointer))
                    reticle.Offer($"{pointerInteract}  Step over the wire", true, PointerReticle.PriorityTarget);
            }

            if (aim.PressingPole)
                reticle.Offer("Pressing", true, PointerReticle.PriorityAmbient);
            else if (HoldsLantern && !HoldsPole)
                reticle.Offer($"{pointerThrow}  Throw the {hud.LightNoun}", true, PointerReticle.PriorityAmbient);
        }

        public bool TryPickUpPole(bool requireAim)
        {
            if (HoldsPole || !CanPickUpPole())
                return false;

            if (requireAim && !OverPole(aim.PointerWorld))
                return false;

            aim.Reach(0.13f);
            HoldsPole = true;
            loosePole.SetActive(false);
            carriedPole.SetActive(true);
            PolePickedUp?.Invoke();
            ShowFeedback(aim.HasPointer ? $"LMB / {(HoldsLantern ? keyProbe : pointerProbe)}  Tap · Hold LMB to press"
                : aim.Uses3DView ? "Pole held in both hands." : "Pole equipped in right hand.");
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
            if (LanternInFlight)
                return;

            if (HoldsLantern)
            {
                lantern.SetParent(dungeon, true);
                lantern.position = body.position;
                HoldsLantern = false;
                feedbackUntil = 0;
                SoundEffects.PlayRandom(this, profile.LanternSetDownSounds, profile.MixerGroup);
                if (fire != null)
                    fire.TryIgnite(lantern.position);
            }
            else if (aim.CanReach(lantern.position, profile.PickupRange))
            {
                lantern.SetParent(lanternHand, false);
                lantern.localPosition = lanternGrip;
                lantern.localRotation = Quaternion.identity;
                aim.Reach(0f);
                HoldsLantern = true;
                feedbackUntil = 0;
                SoundEffects.PlayRandom(this, profile.LanternPickUpSounds, profile.MixerGroup);
            }
            else
            {
                ShowFeedback($"Return to the {hud.LightNoun} to pick it up.");
            }
        }

        /// <summary>
        /// Throws the held lantern at the pointer (or straight ahead on a gamepad), up to the throw range. A wall
        /// stops it on the near side. It lands as if set down there, and lights any oil it lands on.
        /// </summary>
        private void ThrowLantern(bool atPointer)
        {
            if (!HoldsLantern || LanternInFlight)
                return;

            Vector2 from = body.position;
            Vector2 target = atPointer && aim.HasPointer ? aim.PointerWorld : from + aim.Facing * profile.ThrowRange;
            DelverAim.PoleContact hit = aim.GetPoleContact(target, profile.ThrowRange);
            Vector2 landing = hit.Point;
            if (hit.HitSolid)
            {
                Vector2 direction = hit.Point - from;
                float distance = direction.magnitude;
                landing = distance > 0.2f ? from + direction / distance * (distance - 0.2f) : from;
            }

            Vector3 start = lantern.position;
            lantern.SetParent(dungeon, true);
            lantern.position = start;
            HoldsLantern = false;
            LanternInFlight = true;
            feedbackUntil = 0;
            flight = StartCoroutine(FlyLantern(start, landing));
        }

        private IEnumerator FlyLantern(Vector3 start, Vector2 landing)
        {
            float duration = profile.ThrowFlightTime;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                FlightProgress = t / duration;
                Vector2 ground = Vector2.Lerp(start, landing, FlightProgress);
                lantern.position = new Vector3(ground.x, ground.y + FlightHeight, start.z);
                yield return null;
            }

            lantern.position = new Vector3(landing.x, landing.y, start.z);
            LanternInFlight = false;
            SoundEffects.PlayRandom(this, profile.LanternThrowSounds, profile.MixerGroup);
            if (fire != null)
                fire.TryIgnite(landing);
        }

        /// <summary>Puts the pole back in the right hand from wherever it lies (a reset or teleport, not a pick-up).</summary>
        public bool RecallPole()
        {
            if (HoldsPole)
                return false;

            if (jammedIn != null)
            {
                jammedIn.Unjam();
                jammedIn = null;
            }

            HoldsPole = true;
            loosePole.SetActive(false);
            carriedPole.SetActive(true);
            return true;
        }

        /// <summary>Puts the lantern back in the left hand from wherever it is, even mid-flight. Its light is not refilled.</summary>
        public bool RecallLantern()
        {
            if (HoldsLantern)
                return false;

            if (LanternInFlight)
            {
                if (flight != null)
                    StopCoroutine(flight);
                flight = null;
                LanternInFlight = false;
            }

            lantern.SetParent(lanternHand, false);
            lantern.localPosition = lanternGrip;
            lantern.localRotation = Quaternion.identity;
            HoldsLantern = true;
            feedbackUntil = 0;
            return true;
        }

        /// <summary>A hint that beats every other one while set (being on fire); empty clears it.</summary>
        public void SetUrgentHint(string hint)
        {
            urgentHint = hint ?? string.Empty;
        }

        private void LateUpdate()
        {
            if (lampArt != null)
                lampArt.localPosition = HoldsLantern ? lampOffset : Vector3.zero;
        }

        // Called after the wrist has finished its swing and reach. Only the displayed shaft changes.
        internal void AlignPole(float prone)
        {
            Vector2 origin = carriedPole.transform.parent.position;
            Vector2 tip = aim.HasPointer ? aim.Contact.Point
                : aim.GetPoleContact(body.position + aim.Facing * 1.35f, PoleRange).Point;
            Vector2 axis = tip - origin;
            Vector2 resting = Quaternion.Euler(0, 0, -52f) * aim.Facing;
            axis = Vector2.Lerp(axis, resting * .86f, prone);
            float length = axis.magnitude;
            Vector2 direction = length > .001f ? axis / length : aim.Facing;
            const float handle = .14f;
            poleInHand.size = new Vector2(length + handle, .14f);
            carriedPole.transform.SetPositionAndRotation(origin + direction * ((length - handle) * .5f),
                Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, direction)));
            if (poleShade != null)
            {
                poleShade.size = poleInHand.size;
                poleShade.transform.position = carriedPole.transform.position +
                    (carriedPole.transform.position - lantern.position).normalized * .045f - (Vector3)aim.Facing * .045f;
            }
        }

        public void PreviewPole(bool visible)
        {
            if (visible && HoldsPole && aim.HasPointer)
                poleFeedback.Preview(aim.Contact, aim.PressingPole);
            else
                poleFeedback.HidePreview();
        }

        public void UsePoleAtPointer(bool press = false)
        {
            if (aim.Uses3DView && aim.HasPointer)
            {
                aim.RequestTap(press);
                return;
            }
            UsePole(aim.Contact);
            if (press)
                aim.BeginPolePress();
        }

        internal void UsePole(DelverAim.PoleContact hit)
        {
            if (!HoldsPole)
                return;

            PoleProbed?.Invoke(hit.Position);
            aim.Reach(0.29f);
            if (!hit.HitSolid && TryCutTripwire(hit))
                return;

            if (!hit.HitSolid && TryStrikeTrapdoor(hit))
                return;

            bool wedged = !hit.HitSolid && PlateActive && trap.Target.OverlapPoint(hit.Point) && trap.Wedge();
            poleFeedback.Strike(hit, wedged ? PoleTone.Jammed : hit.HitSolid ? PoleTone.Wall : PoleTone.Floor);
            if (wedged)
                ShowFeedback("The pole wedged the plate. The passage is clear.");
        }

        /// <summary>A strike on an armed wire snaps it; the bolts fly along their lanes after a short delay.</summary>
        private bool TryCutTripwire(DelverAim.PoleContact hit)
        {
            foreach (Tripwire tripwire in tripwires)
            {
                if (!IsActive(tripwire) || !tripwire.IsStruckAt(hit.Point))
                    continue;

                bool cut = tripwire.Cut();
                poleFeedback.Strike(hit, cut ? PoleTone.Jammed : PoleTone.Floor);
                if (cut)
                    ShowFeedback("The wire snaps.");
                return true;
            }

            return false;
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
                if (!IsActive(trapdoor) || !trapdoor.Owns(poleTouches[i]))
                    continue;

                struck = trapdoor;
                atHinge = trapdoor.IsHinge(poleTouches[i]);
            }

            if (struck == null)
                return false;

            if (atHinge && struck.StrikeHinge() == LidResponse.Jammed)
            {
                poleFeedback.Strike(hit, PoleTone.Jammed);
                JamPole(struck);
                return true;
            }

            LidResponse response = atHinge ? LidResponse.None : struck.Strike();
            bool hollow = response == LidResponse.Hollow || response == LidResponse.SwungOpen;
            poleFeedback.Strike(hit, hollow ? PoleTone.Hollow : PoleTone.Floor);
            return true;
        }

        /// <summary>The pole stays wedged in the hinge; it is picked up again like a pole lying on the floor.</summary>
        private void JamPole(Trapdoor trapdoor)
        {
            aim.EndPolePress();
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

            // Same priority as PrototypePlayer: stepping over a wire comes before picking up the pole.
            foreach (Tripwire tripwire in tripwires)
            {
                if (IsActive(tripwire) && tripwire.CanStepOver(body))
                    return $"{interactBinding}   Step over the wire";
            }

            if (!HoldsPole && CanPickUpPole())
                return $"{interactBinding}   Pick up the pole";

            if (!PlateActive)
                return !HoldsLantern && aim.CanReach(lantern.position, profile.PickupRange) ? $"{lanternBinding}   Pick up the {hud.LightNoun}" : string.Empty;

            if (trap.State == PressurePlateTrap.TrapState.Sprung && trap.IsWithinProbeRange(body.position))
                return "The plate dropped a grate. Take the passage to the south.";

            if (HoldsPole && trap.State == PressurePlateTrap.TrapState.Armed
                && aim.CanReach(trap.transform.position, PoleRange))
                return $"Aim at the plate and use LMB / {probeBinding}";

            if (!HoldsLantern && aim.CanReach(lantern.position, profile.PickupRange))
                return $"{lanternBinding}   Pick up the {hud.LightNoun}";

            return string.Empty;
        }

        /// <summary>Shows a short message in the hint panel, for events the hands did not cause.</summary>
        public void Notify(string message)
        {
            ShowFeedback(message);
        }

        private void ShowFeedback(string message)
        {
            feedback = message;
            feedbackUntil = Time.timeAsDouble + 2.2;
        }

        private bool CanReach(Vector2 position)
        {
            return (position - body.position).sqrMagnitude <= profile.PickupRange * profile.PickupRange;
        }

        private bool OverPole(Vector2 pointer)
        {
            if (!aim.Uses3DView)
                return poleOnFloor.bounds.Contains(new Vector3(pointer.x, pointer.y, poleOnFloor.bounds.center.z));
            Vector2 local = loosePole.transform.InverseTransformPoint(pointer);
            return Mathf.Abs(local.x) <= poleOnFloor.size.x * .5f && Mathf.Abs(local.y) <= poleOnFloor.size.y * .5f;
        }

        private bool CanPickUpPole()
        {
            Vector2 point = loosePole.transform.position;
            if (aim.Uses3DView)
            {
                // Both hands need room on the shaft, even at the ends.
                Vector2 axis = loosePole.transform.right;
                float limit = PickupGripLimit;
                point += axis * Mathf.Clamp(Vector2.Dot(body.position - point, axis), -limit, limit);
            }
            return aim.CanReach(point, profile.PickupRange);
        }

        /// <summary>The keyboard binding alone (the mouse one is taken by the throw while the lantern is held).</summary>
        private static string ReadKeyboardBinding(InputAction action)
        {
            foreach (InputBinding binding in action.bindings)
            {
                if (binding.effectivePath.StartsWith("<Keyboard>"))
                    return InputControlPath.ToHumanReadableString(binding.effectivePath, InputControlPath.HumanReadableStringOptions.OmitDevice);
            }

            return ReadBindings(action, "Keyboard&Mouse");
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
