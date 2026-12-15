using HollowMall.Core;
using HollowMall.Gore;
using HollowMall.Networking;
using HollowMall.Player;
using UnityEngine;

namespace HollowMall.UI
{
    /// <summary>
    /// Dev-only IMGUI overlay: round phase, timer, roles, injury state.
    /// Auto-spawns in every scene so it needs no wiring. Remove before shipping.
    /// </summary>
    public class DebugHUD : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (FindAnyObjectByType<DebugHUD>() != null) return;
            var go = new GameObject("DebugHUD");
            go.AddComponent<DebugHUD>();
            DontDestroyOnLoad(go);
        }

        RoundManager _round;
        NetworkSession _session;
        InjuryController _injury;
        GUIStyle _style;

        void Update()
        {
            if (_round == null) _round = FindAnyObjectByType<RoundManager>();
            if (_session == null) _session = FindAnyObjectByType<NetworkSession>();
            if (_injury == null)
            {
                var local = _session != null ? _session.LocalPlayer : null;
                if (local != null && local.Avatar != null)
                    _injury = local.Avatar.GetComponentInChildren<InjuryController>();
            }
        }

        void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };

            GUILayout.BeginArea(new Rect(12, 12, 460, 260));
            GUILayout.Label("HOLLOW MALL - debug", _style);

            if (_round != null)
            {
                GUILayout.Label($"Phase: {_round.Phase}   Mode: {_round.ModeType}", _style);
                if (_round.Phase == RoundPhase.Playing)
                    GUILayout.Label($"Time: {_round.TimeRemaining:0}s", _style);
                GUILayout.Label($"Monster: player {_round.MonsterPlayerId}   Seed: {_round.Seed}", _style);
                if (_round.ActiveMode is Modes.NormalMode normal)
                    GUILayout.Label($"Fuses: {normal.FusesCollected}/{normal.FusesRequired}", _style);
            }
            else
            {
                GUILayout.Label("No RoundManager in scene", _style);
            }

            if (_session != null && _session.LocalPlayer != null)
                GUILayout.Label($"Me: {_session.LocalPlayer.Name} - {_session.LocalPlayer.Role}", _style);

            if (_injury != null)
                GUILayout.Label($"Injury: {_injury.State}", _style);

            GUILayout.EndArea();
        }
    }
}
