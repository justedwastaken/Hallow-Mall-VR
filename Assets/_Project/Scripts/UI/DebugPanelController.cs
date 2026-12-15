using HollowMall.Core;
using HollowMall.Gore;
using HollowMall.Networking;
using UnityEngine;

namespace HollowMall.UI
{
    /// <summary>
    /// Start-room debug panel (host only). Buttons:
    /// clear blood/bodies, force monster, force monkey, spawn a gore ragdoll.
    /// Wire each public method to a UI button OnClick.
    /// </summary>
    public class DebugPanelController : MonoBehaviour
    {
        [SerializeField] RoundManager round;
        [SerializeField] NetworkSession session;
        [SerializeField] BloodDecalManager blood;
        [SerializeField] GameObject goreRagdollPrefab;
        [SerializeField] Transform ragdollSpawnPoint;

        bool IsHost => session == null || session.IsHost;

        public void ClearBloodAndBodies()
        {
            if (!IsHost) return;
            if (blood != null) blood.ClearAll();
            else BloodDecalManager.Instance?.ClearAll();
            GoreProp.DestroyAll();
        }

        public void ForceMonster()
        {
            if (!IsHost || round == null || session == null || session.LocalPlayer == null) return;
            round.DebugAssignMonster(session.LocalPlayer.Id);
        }

        public void ForceMonkey()
        {
            if (!IsHost || round == null || session == null || session.LocalPlayer == null) return;
            round.DebugAssignMonkey(session.LocalPlayer.Id);
        }

        public void SpawnGoreRagdoll()
        {
            if (!IsHost || goreRagdollPrefab == null) return;
            Vector3 position = ragdollSpawnPoint != null ? ragdollSpawnPoint.position : transform.position + transform.forward;
            Quaternion rotation = ragdollSpawnPoint != null ? ragdollSpawnPoint.rotation : Quaternion.identity;
            Instantiate(goreRagdollPrefab, position, rotation);
        }

        public void ToggleMode()
        {
            if (!IsHost || round == null) return;
            round.SetMode(round.ModeType == GameModeType.Normal ? GameModeType.BeTheMonster : GameModeType.Normal);
        }
    }
}
