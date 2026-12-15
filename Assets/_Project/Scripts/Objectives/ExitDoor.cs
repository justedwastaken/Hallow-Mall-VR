using HollowMall.Core;
using HollowMall.Interaction;
using HollowMall.Modes;
using HollowMall.Networking;
using UnityEngine;

namespace HollowMall.Objectives
{
    /// <summary>
    /// The locked mall exit. Watches the round phase, opens only once the active
    /// <see cref="NormalMode"/> has enough fuses and ends the round when a monkey
    /// walks through the open doorway.
    /// </summary>
    public class ExitDoor : MonoBehaviour
    {
        [SerializeField] RoundManager round;

        [Header("Opening")]
        [Tooltip("Panel that slides open. Leave empty to drive an Animator instead.")]
        [SerializeField] Transform doorPanel;

        [Tooltip("Local offset the panel moves to when the door is open.")]
        [SerializeField] Vector3 openLocalOffset = new(0f, 2.5f, 0f);

        [SerializeField] float slideSpeed = 2f;

        [Header("Animator")]
        [SerializeField] Animator animator;
        [SerializeField] string openTrigger = "Open";
        [SerializeField] string closeTrigger = "Close";

        [Header("Feedback")]
        [SerializeField] AudioSource unlockAudio;
        [SerializeField] AudioClip unlockClip;

        [Header("Local player fallback")]
        [Tooltip("Root used to recognise the local player when the session avatar is not registered.")]
        [SerializeField] Transform localPlayerRoot;

        Vector3 _closedLocalPosition;
        bool _open;
        bool _animatorOpen;
        bool _monkeysWon;

        void Awake()
        {
            if (doorPanel != null) _closedLocalPosition = doorPanel.localPosition;
        }

        void OnEnable()
        {
            if (round == null) return;
            round.PhaseChanged += OnPhaseChanged;
            round.RoundEnded += OnRoundEnded;
        }

        void OnDisable()
        {
            if (round == null) return;
            round.PhaseChanged -= OnPhaseChanged;
            round.RoundEnded -= OnRoundEnded;
        }

        void Update()
        {
            if (round == null) return;

            // Normal Mode ends the round as soon as the last fuse is collected,
            // so keep opening the door on a monkeys-win RoundOver as well.
            bool canOpen = round.Phase == RoundPhase.Playing ||
                           (round.Phase == RoundPhase.RoundOver && _monkeysWon);

            if (!_open && canOpen &&
                round.ActiveMode is NormalMode normal &&
                normal.FusesCollected >= normal.FusesRequired)
                Open();

            SlidePanel();
        }

        void OnRoundEnded(RoundOutcome outcome) => _monkeysWon = outcome == RoundOutcome.MonkeysWin;

        void SlidePanel()
        {
            if (doorPanel == null) return;
            Vector3 target = _closedLocalPosition + (_open ? openLocalOffset : Vector3.zero);
            doorPanel.localPosition = Vector3.MoveTowards(doorPanel.localPosition, target, slideSpeed * Time.deltaTime);
        }

        void OnPhaseChanged(RoundPhase phase)
        {
            if (phase == RoundPhase.Countdown) Close();
        }

        void Open()
        {
            if (_open) return;
            _open = true;

            if (animator != null && !_animatorOpen)
            {
                _animatorOpen = true;
                if (!string.IsNullOrEmpty(openTrigger)) animator.SetTrigger(openTrigger);
            }

            if (unlockAudio != null)
            {
                if (unlockClip != null) unlockAudio.PlayOneShot(unlockClip);
                else unlockAudio.Play();
            }
        }

        void Close()
        {
            _open = false;
            _monkeysWon = false;
            if (animator == null || !_animatorOpen) return;

            _animatorOpen = false;
            if (!string.IsNullOrEmpty(closeTrigger)) animator.SetTrigger(closeTrigger);
        }

        void OnTriggerEnter(Collider other) => TryEscape(other);

        // Stay covers a monkey already standing in the doorway when the door opens.
        void OnTriggerStay(Collider other) => TryEscape(other);

        void TryEscape(Collider other)
        {
            if (!_open || other == null || round == null) return;
            if (round.Phase != RoundPhase.Playing) return;
            if (!IsMonkey(other)) return;

            round.EndRound(RoundOutcome.MonkeysWin);
        }

        bool IsMonkey(Collider other)
        {
            // Hands know their owner kind, so a hand contact is the cheapest test.
            var hand = other.GetComponentInParent<HandGrabber>();
            if (hand != null) return hand.OwnerKind == GrabberKind.MonkeyHand;

            Transform root = other.transform.root;
            foreach (var player in round.Players)
            {
                if (player == null || player.Role != PlayerRole.Monkey || player.IsEliminated) continue;
                if (player.Avatar != null && player.Avatar.transform.root == root) return true;
            }

            return IsLocalMonkey(other);
        }

        bool IsLocalMonkey(Collider other)
        {
            if (localPlayerRoot == null || !other.transform.IsChildOf(localPlayerRoot)) return false;

            var local = NetworkSession.Instance != null ? NetworkSession.Instance.LocalPlayer : null;
            return local == null || local.Role == PlayerRole.Monkey;
        }
    }
}
