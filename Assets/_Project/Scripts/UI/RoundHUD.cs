using HollowMall.Core;
using HollowMall.Modes;
using HollowMall.Networking;
using TMPro;
using UnityEngine;

namespace HollowMall.UI
{
    /// <summary>
    /// Round HUD: 3-2-1 during the countdown, the monster reveal, the playing timer
    /// and the win/lose banner. Works with UI and world-space TextMeshPro labels.
    /// </summary>
    public class RoundHUD : MonoBehaviour
    {
        [SerializeField] RoundManager round;

        [Header("Labels")]
        [Tooltip("Countdown numbers and the round timer.")]
        [SerializeField] TMP_Text countdownText;

        [Tooltip("Monster reveal line.")]
        [SerializeField] TMP_Text announcementText;

        [Tooltip("Win / lose banner.")]
        [SerializeField] TMP_Text bannerText;

        [Header("Tuning")]
        [Tooltip("Seconds the monster reveal stays on screen.")]
        [SerializeField] float monsterRevealSeconds = 5f;

        float _countdownRemaining;
        float _revealRemaining;

        void OnEnable()
        {
            SetText(countdownText, string.Empty);
            SetText(announcementText, string.Empty);
            SetText(bannerText, string.Empty);

            if (round == null) return;
            round.PhaseChanged += OnPhaseChanged;
            round.MonsterAnnounced += OnMonsterAnnounced;
            round.RoundEnded += OnRoundEnded;
        }

        void OnDisable()
        {
            if (round == null) return;
            round.PhaseChanged -= OnPhaseChanged;
            round.MonsterAnnounced -= OnMonsterAnnounced;
            round.RoundEnded -= OnRoundEnded;
        }

        void Update()
        {
            if (round == null) return;

            switch (round.Phase)
            {
                case RoundPhase.Countdown:
                    _countdownRemaining = Mathf.Max(0f, _countdownRemaining - Time.deltaTime);
                    int seconds = Mathf.CeilToInt(_countdownRemaining);
                    SetText(countdownText, seconds > 3 ? "GET READY" : seconds > 0 ? seconds.ToString() : "GO");
                    break;

                case RoundPhase.Playing:
                    SetText(countdownText, FormatTime(round.TimeRemaining));
                    break;
            }

            if (_revealRemaining <= 0f) return;

            _revealRemaining -= Time.deltaTime;
            if (_revealRemaining <= 0f) SetText(announcementText, string.Empty);
        }

        void OnPhaseChanged(RoundPhase phase)
        {
            switch (phase)
            {
                case RoundPhase.Countdown:
                    _countdownRemaining = round.Config != null ? round.Config.countdownSeconds : 5;
                    SetText(bannerText, string.Empty);
                    break;

                case RoundPhase.Playing:
                    SetText(countdownText, FormatTime(round.TimeRemaining));
                    break;

                case RoundPhase.RoundOver:
                case RoundPhase.Lobby:
                    SetText(countdownText, string.Empty);
                    break;
            }
        }

        void OnMonsterAnnounced(int monsterId)
        {
            SetText(announcementText, $"MONSTER: {ResolvePlayerName(monsterId)}");
            _revealRemaining = Mathf.Max(0f, monsterRevealSeconds);
        }

        void OnRoundEnded(RoundOutcome outcome)
        {
            if (outcome == RoundOutcome.Ongoing) return;

            bool monkeysWin = outcome == RoundOutcome.MonkeysWin;
            string banner = monkeysWin ? "MONKEYS WIN" : "MONSTER WINS";

            var local = NetworkSession.Instance != null ? NetworkSession.Instance.LocalPlayer : null;
            if (local != null && local.Role != PlayerRole.Spectator)
            {
                bool localWins = monkeysWin == (local.Role == PlayerRole.Monkey);
                banner += localWins ? "\nYOU WIN" : "\nYOU LOSE";
            }

            SetText(bannerText, banner);
            SetText(countdownText, string.Empty);
        }

        string ResolvePlayerName(int playerId)
        {
            if (round != null)
            {
                foreach (var player in round.Players)
                    if (player != null && player.Id == playerId) return player.Name;
            }
            return "UNKNOWN";
        }

        static string FormatTime(float seconds)
        {
            if (seconds <= 0f) return "0:00";

            int total = Mathf.CeilToInt(seconds);
            return $"{total / 60}:{total % 60:00}";
        }

        static void SetText(TMP_Text label, string value)
        {
            if (label != null) label.text = value;
        }
    }
}
