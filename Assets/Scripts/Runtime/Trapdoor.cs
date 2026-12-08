using System;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// A lid in the floor over a pit (rules in <see cref="TrapdoorLid"/>). The lid trigger sits on this
    /// GameObject; the hinge gap is a separate trigger strip, usually on a child. The delver drops when
    /// their centre is over a lid that is not jammed.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class Trapdoor : MonoBehaviour, IResettable
    {
        [SerializeField] private Collider2D lid;
        [SerializeField] private Collider2D hinge;
        [SerializeField] private SpriteRenderer lidRenderer;
        [Tooltip("Where the pole rests when it jams the hinge.")]
        [SerializeField] private Transform poleSocket;
        [SerializeField] private Transform pitLanding;
        [SerializeField] private TrapdoorProfile profile;

        private readonly TrapdoorLid rules = new TrapdoorLid();
        private DelverFall occupant;
        private Rigidbody2D occupantBody;
        private LidState shownState = (LidState)(-1);

        /// <summary>Raised when the lid becomes an open hole (pushed open or fallen through).</summary>
        public event Action<Trapdoor> Opened;

        public LidState State => rules.State;
        public bool IsJammed => rules.State == LidState.Jammed;
        public Collider2D Lid => lid;
        public Transform PoleSocket => poleSocket;
        public Transform PitLanding => pitLanding;
        public float DraftRadius => profile.DraftRadius;
        public Vector2 Centre => lid.bounds.center;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(TrapdoorProfile)}", this);
                enabled = false;
                return;
            }
            if (lid == null)
                lid = GetComponent<Collider2D>();

            if (pitLanding == null)
                Debug.LogError("Trapdoor has no pit landing: the delver cannot fall through it.", this);

            Refresh();
        }

        private void Update()
        {
            rules.Update(Time.timeAsDouble);
            Refresh();
        }

        private void FixedUpdate()
        {
            // Checked every physics step rather than in OnTriggerStay2D: a delver standing still sleeps
            // and stops reporting, but must still drop when the lid re-arms under them.
            if (occupant == null || pitLanding == null || !rules.DropsWeight || !occupant.CanFall || !lid.OverlapPoint(occupantBody.position))
                return;

            bool wasOpen = rules.IsOpenHole;
            rules.Fall();
            Refresh();
            if (!wasOpen)
                AnnounceOpened();

            occupant.Fall(pitLanding);
        }

        private void AnnounceOpened()
        {
            SoundEffects.PlayRandom(this, profile.OpenSounds, profile.MixerGroup);
            Opened?.Invoke(this);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!enabled)
                return;

            Rigidbody2D otherBody = other.attachedRigidbody;
            if (otherBody != null && otherBody.TryGetComponent(out DelverFall fall))
            {
                occupant = fall;
                occupantBody = otherBody;
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!enabled)
                return;

            // The body may carry several colliders: it has left only when none of them touches the lid.
            if (occupantBody != null && other.attachedRigidbody == occupantBody && !occupantBody.IsTouching(lid))
            {
                occupant = null;
                occupantBody = null;
            }
        }

        public void ResetToStart()
        {
            rules.Reset();
            Refresh();
        }

        public bool Owns(Collider2D collider)
        {
            return collider == lid || collider == hinge;
        }

        public bool IsHinge(Collider2D collider)
        {
            return hinge != null && collider == hinge;
        }

        public LidResponse Strike()
        {
            LidResponse response = rules.Strike(Time.timeAsDouble);
            Refresh();
            if (response == LidResponse.SwungOpen)
                AnnounceOpened();

            return response;
        }

        public LidResponse StrikeHinge()
        {
            LidResponse response = rules.StrikeHinge();
            Refresh();
            return response;
        }

        public LidResponse Unjam()
        {
            LidResponse response = rules.Unjam();
            Refresh();
            return response;
        }

        private void Refresh()
        {
            if (rules.State == shownState)
                return;

            shownState = rules.State;
            if (lidRenderer != null)
                lidRenderer.sprite = rules.IsOpenHole ? profile.OpenSprite : profile.ClosedSprite;
        }
    }
}
