using HollowMall.Core;
using HollowMall.Gore;
using HollowMall.Interaction;
using HollowMall.Networking;
using UnityEngine;

namespace HollowMall.Player
{
    /// <summary>
    /// Applies the local player's round role to the avatar: swaps the monkey/monster
    /// body roots, switches the hand grabber owner kinds and enables ripping only for
    /// the monster. Listens to <see cref="RoundManager.RolesChanged"/>.
    /// </summary>
    public class RoleController : MonoBehaviour
    {
        [SerializeField] RoundManager round;
        [SerializeField] NetworkSession session;

        [Header("Body roots")]
        [SerializeField] GameObject[] monkeyBodyRoots;
        [SerializeField] GameObject[] monsterBodyRoots;

        [Header("Hands")]
        [Tooltip("Hand grabbers whose owner kind follows the local role.")]
        [SerializeField] HandGrabber[] hands;

        [Header("Gore")]
        [SerializeField] RipController ripController;

        NetworkSession Session => session != null ? session : NetworkSession.Instance;

        void OnEnable()
        {
            if (round != null) round.RolesChanged += ApplyLocalRole;
            ApplyLocalRole();
        }

        void Start() => ApplyLocalRole();

        void OnDisable()
        {
            if (round != null) round.RolesChanged -= ApplyLocalRole;
        }

        /// <summary>Reads the role of <see cref="NetworkSession.LocalPlayer"/> and applies it.</summary>
        public void ApplyLocalRole()
        {
            var local = Session != null ? Session.LocalPlayer : null;
            ApplyRole(local != null ? local.Role : PlayerRole.Spectator);
        }

        /// <summary>Applies an explicit role (debug panel, role previews or <see cref="ApplyLocalRole"/>).</summary>
        public void ApplyRole(PlayerRole role)
        {
            bool isMonkey = role == PlayerRole.Monkey;
            bool isMonster = role == PlayerRole.Monster;

            SetRootsActive(monkeyBodyRoots, isMonkey);
            SetRootsActive(monsterBodyRoots, isMonster);

            ApplyHands(role);

            if (ripController != null) ripController.enabled = isMonster;
        }

        static void SetRootsActive(GameObject[] roots, bool active)
        {
            if (roots == null) return;
            foreach (var root in roots)
                if (root != null) root.SetActive(active);
        }

        void ApplyHands(PlayerRole role)
        {
            if (hands == null) return;

            bool canGrab = role == PlayerRole.Monkey || role == PlayerRole.Monster;
            GrabberKind kind = role == PlayerRole.Monster ? GrabberKind.MonsterHand : GrabberKind.MonkeyHand;

            foreach (var hand in hands)
            {
                if (hand == null) continue;
                hand.enabled = canGrab;
                if (canGrab) hand.SetOwnerKind(kind);
            }
        }
    }
}
