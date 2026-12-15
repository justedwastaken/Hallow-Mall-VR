using System;
using System.Collections.Generic;
using System.Reflection;
using HollowMall.Core;
using HollowMall.Gore;
using HollowMall.Interaction;
using HollowMall.Modes;
using HollowMall.Networking;
using HollowMall.Player;
using UnityEngine;

namespace HollowMall.EditorTools
{
    /// <summary>
    /// Headless logic checks - no headset, no play mode needed.
    /// Run: Unity.exe -batchmode -projectPath . -executeMethod HollowMall.EditorTools.SelfTest.Run -logFile -
    /// Exits non-zero on failure so CI can gate on it.
    /// </summary>
    public static class SelfTest
    {
        static readonly List<string> Failures = new();

        public static void Run()
        {
            Failures.Clear();
            try
            {
                TestMonsterSelector();
                TestGrabPolicy();
                TestRoundFlow();
                TestInjuryStates();
                TestBloodDecalCap();
            }
            catch (Exception e)
            {
                Failures.Add("EXCEPTION: " + e);
            }

            if (Failures.Count == 0)
            {
                Debug.Log("SELFTEST PASSED");
                return;
            }

            foreach (var failure in Failures) Debug.LogError("[SelfTest] " + failure);
            Debug.LogError($"SELFTEST FAILED ({Failures.Count})");
            throw new Exception($"SelfTest failed with {Failures.Count} failure(s)");
        }

        // ------------------------------------------------------------------

        static void TestMonsterSelector()
        {
            // Deterministic for the same seed.
            var a = new MonsterSelector(1234);
            var b = new MonsterSelector(1234);
            a.Refill(new[] { 0, 1, 2, 3, 4, 5, 6 });
            b.Refill(new[] { 0, 1, 2, 3, 4, 5, 6 });
            for (int i = 0; i < 7; i++)
                Check("selector deterministic", a.PickNext() == b.PickNext());

            // Shuffle bag: everyone once per bag, no repeats inside a bag.
            var bag = new MonsterSelector(99);
            bag.Refill(new[] { 10, 11, 12, 13 });
            var firstBag = new HashSet<int>();
            for (int i = 0; i < 4; i++) Check("no repeat in bag", firstBag.Add(bag.PickNext()));
            Check("bag exhausts", bag.IsEmpty && bag.PickNext() == -1);

            bag.Refill(new[] { 10, 11, 12, 13 });
            var secondBag = new HashSet<int>();
            for (int i = 0; i < 4; i++) secondBag.Add(bag.PickNext());
            Check("second bag covers everyone", secondBag.SetEquals(new[] { 10, 11, 12, 13 }));

            // Remove (player left).
            var leave = new MonsterSelector(5);
            leave.Refill(new[] { 0, 1 });
            leave.Remove(1);
            Check("removed player not picked", leave.PickNext() == 0);
        }

        static void TestGrabPolicy()
        {
            Check("monster grabs monkey body", GrabPolicy.CanGrab(GrabberKind.MonsterHand, GrabbableKind.MonkeyBody));
            Check("monster grabs monkey limb", GrabPolicy.CanGrab(GrabberKind.MonsterHand, GrabbableKind.MonkeyLimb));
            Check("monster grabs props", GrabPolicy.CanGrab(GrabberKind.MonsterHand, GrabbableKind.WorldProp));
            Check("monkey grabs props", GrabPolicy.CanGrab(GrabberKind.MonkeyHand, GrabbableKind.WorldProp));
            Check("monkey CANNOT grab monkey", !GrabPolicy.CanGrab(GrabberKind.MonkeyHand, GrabbableKind.MonkeyBody));
            Check("monkey CANNOT grab monkey limb", !GrabPolicy.CanGrab(GrabberKind.MonkeyHand, GrabbableKind.MonkeyLimb));
            Check("monkey CANNOT grab monster", !GrabPolicy.CanGrab(GrabberKind.MonkeyHand, GrabbableKind.MonsterBody));
            Check("monster is not grabbable at all", !GrabPolicy.CanGrab(GrabberKind.MonsterHand, GrabbableKind.MonsterBody));
        }

        static void TestRoundFlow()
        {
            var root = new GameObject("SelfTest_Round");
            try
            {
                var session = root.AddComponent<NetworkSession>();
                session.SetHost(true);
                session.AddPlayer("A");
                session.AddPlayer("B");
                session.AddPlayer("C");

                var round = root.AddComponent<RoundManager>();
                var normal = root.AddComponent<NormalMode>();
                var monsterMode = root.AddComponent<BeTheMonsterMode>();

                var config = ScriptableObject.CreateInstance<RoundConfig>();
                config.seed = 42;
                config.roundSeconds = 30f;
                config.countdownSeconds = 0;
                config.fusesRequired = 2;

                SetField(round, "config", config);
                SetField(round, "session", session);
                SetField(round, "modes", new GameModeBase[] { normal, monsterMode });

                RoundOutcome lastOutcome = RoundOutcome.Ongoing;
                round.RoundEnded += outcome => lastOutcome = outcome;

                var monstersSeen = new HashSet<int>();
                for (int roundIndex = 0; roundIndex < 3; roundIndex++)
                {
                    round.ReturnToLobby();
                    round.StartRound();
                    Check("round enters countdown", round.Phase == RoundPhase.Countdown);
                    round.Tick(0.1f);
                    Check("round enters playing", round.Phase == RoundPhase.Playing);
                    Check("monster assigned", round.MonsterPlayerId >= 0);
                    monstersSeen.Add(round.MonsterPlayerId);

                    int monsterCount = 0;
                    foreach (var p in round.Players) if (p.Role == PlayerRole.Monster) monsterCount++;
                    Check("exactly one monster", monsterCount == 1);

                    round.EndRound(RoundOutcome.MonkeysWin);
                    Check("round ends", round.Phase == RoundPhase.RoundOver && lastOutcome == RoundOutcome.MonkeysWin);
                }
                Check("all players were monster once across 3 rounds", monstersSeen.Count == 3);

                // Normal mode fuses unlock the exit.
                round.ReturnToLobby();
                round.StartRound();
                round.Tick(0.1f);
                var active = round.ActiveMode as NormalMode;
                Check("normal mode active", active != null);
                active.CollectFuse();
                Check("exit locked after 1 fuse", !active.ExitUnlocked);
                active.CollectFuse();
                Check("exit unlocked after 2 fuses", active.ExitUnlocked);

                // Be the Monster: all monkeys eliminated -> monster wins.
                round.ReturnToLobby();
                round.SetMode(GameModeType.BeTheMonster);
                round.StartRound();
                round.Tick(0.1f);
                foreach (var p in round.Players)
                    if (p.Role == PlayerRole.Monkey) p.IsEliminated = true;
                round.Tick(0.1f);
                Check("monster wins when all monkeys eliminated", round.Phase == RoundPhase.RoundOver && lastOutcome == RoundOutcome.MonsterWins);

                UnityEngine.Object.DestroyImmediate(config);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void TestInjuryStates()
        {
            var go = new GameObject("SelfTest_Injury");
            try
            {
                var injury = go.AddComponent<InjuryController>();
                Check("starts healthy", injury.State == InjuryState.Healthy);
                injury.ApplyLimbLoss(LimbId.LeftArm);
                Check("one arm = wounded", injury.State == InjuryState.Wounded);
                injury.ApplyLimbLoss(LimbId.LeftLeg);
                Check("leg loss = crippled", injury.State == InjuryState.Crippled);
                injury.ApplyLimbLoss(LimbId.Head);
                Check("head loss = dead", injury.State == InjuryState.Dead);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }

            var go2 = new GameObject("SelfTest_Injury2");
            try
            {
                var injury = go2.AddComponent<InjuryController>();
                injury.ApplyLimbLoss(LimbId.Head);
                Check("head first = dead", injury.State == InjuryState.Dead);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go2);
            }
        }

        static void TestBloodDecalCap()
        {
            var decalGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var decal = decalGo.AddComponent<BloodDecal>();

            var managerGo = new GameObject("SelfTest_Blood");
            try
            {
                var manager = managerGo.AddComponent<BloodDecalManager>();
                SetField(manager, "decalPrefab", decal);
                SetField(manager, "maxDecals", 5);

                for (int i = 0; i < 10; i++)
                    manager.Spawn(Vector3.zero, Vector3.up, Vector3.forward * (i % 2 == 0 ? 3f : 0f), 0.2f, trail: i % 2 == 0);

                Check("decal cap respected", manager.ActiveCount == 5);

                manager.ClearAll();
                Check("decals cleared", manager.ActiveCount == 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(managerGo);
                UnityEngine.Object.DestroyImmediate(decalGo);
            }
        }

        // ------------------------------------------------------------------

        static void Check(string name, bool condition)
        {
            if (!condition) Failures.Add(name);
        }

        static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null)
            {
                Failures.Add($"SetField: '{name}' not found on {target.GetType().Name}");
                return;
            }
            field.SetValue(target, value);
        }
    }
}
