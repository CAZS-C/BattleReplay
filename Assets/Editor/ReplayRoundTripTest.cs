using System.Collections.Generic;
using System.IO;
using BattleReplay.Battle;
using BattleReplay.Core;
using UnityEditor;
using UnityEngine;

namespace BattleReplay.Editor
{
    /// <summary>
    /// 三方案往返测试：同一段脚本命令，分别用 A/B/C 录制 → 存 .replay → 读回 → 回放，
    /// 逐 tick 与参考哈希比对。A 直接恢复帧，B 从 0 重放命令，C 走锚点+快进。
    /// </summary>
    public static class ReplayRoundTripTest
    {
        private const int Ticks = 600;
        private const ulong Seed = 123456789UL;
        private const float Dt = 0.02f;
        private const int AnchorInterval = 120;

        [MenuItem("BattleReplay/运行三方案往返测试")]
        public static void Run()
        {
            Command?[] commands = BuildScriptedCommands();
            ulong[] reference = BuildReference(commands);

            var lines = new List<string>();
            foreach (var mode in new[]
            {
                RecordMode.A_SnapshotEveryFrame,
                RecordMode.B_CommandOnly,
                RecordMode.C_Hybrid
            })
            {
                lines.Add(CheckMode(mode, commands, reference));
            }

            Debug.Log("[三方案往返]\n" + string.Join("\n", lines));
        }

        private static ulong[] BuildReference(Command?[] commands)
        {
            var c = BattleController.CreateDefault(Seed);
            c.CombatLogEnabled = false;
            var hashes = new ulong[Ticks + 1];
            hashes[0] = c.GetStateHash();

            for (int t = 0; t < Ticks; t++)
            {
                Command? cmd = t < commands.Length ? commands[t] : null;
                c.ManualTick(Dt, cmd);
                hashes[t + 1] = c.GetStateHash();
            }
            return hashes;
        }

        private static string CheckMode(RecordMode mode, Command?[] commands, ulong[] reference)
        {
            // 1) 录制
            var recorder = new BattleRecorder();
            var battle = BattleController.CreateDefault(Seed);
            battle.CombatLogEnabled = false;
            recorder.Start(battle, Seed, Dt, mode, AnchorInterval);
            for (int t = 0; t < Ticks; t++)
            {
                Command? cmd = t < commands.Length ? commands[t] : null;
                battle.ManualTick(Dt, cmd);
                recorder.OnTick((uint)t, cmd);
            }

            string path = Path.Combine(Application.dataPath, $"../Replays/test_{mode}.replay");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            recorder.StopAndSave(path);
            long bytes = new FileInfo(path).Length;

            // 2) 读回并回放
            ReplayData data = ReplayFile.Load(path);
            var b2 = BattleController.CreateDefault(data.Seed);
            b2.CombatLogEnabled = false;
            int div = -1;

            if (mode == RecordMode.A_SnapshotEveryFrame)
            {
                var frames = new ReplayFrameSource(b2, data);
                for (int k = 0; k <= Ticks; k++)
                {
                    frames.ApplyFrame((uint)k);
                    if (b2.GetStateHash() != reference[k]) { div = k; break; }
                }
            }
            else if (mode == RecordMode.B_CommandOnly)
            {
                using (var ms = new MemoryStream(data.InitialSnapshot))
                using (var br = new BinaryReader(ms)) b2.RestoreSnapshot(br);

                var input = new ReplayInputProvider(data.Commands);
                if (b2.GetStateHash() != reference[0]) div = 0;

                for (int k = 1; k <= Ticks && div < 0; k++)
                {
                    Command? cmd = input.PollCommand((uint)(k - 1));
                    b2.ManualTick(Dt, cmd);
                    if (b2.GetStateHash() != reference[k]) div = k;
                }
            }
            else // C：每个 K 都走一次「锚点 + 快进」
            {
                var input = new ReplayInputProvider(data.Commands);
                for (int k = 0; k <= Ticks && div < 0; k++)
                {
                    uint anchorTick = (uint)((k / AnchorInterval) * AnchorInterval);
                    int anchorIndex = (int)(anchorTick / AnchorInterval);

                    using (var ms = new MemoryStream(data.Frames[anchorIndex]))
                    using (var br = new BinaryReader(ms)) b2.RestoreSnapshot(br);

                    input.ResetToTick(anchorTick);
                    for (uint t = anchorTick; t < (uint)k; t++)
                    {
                        Command? cmd = input.PollCommand(t);
                        b2.ManualTick(Dt, cmd);
                    }

                    if (b2.GetStateHash() != reference[k]) div = k;
                }
            }

            string status = div < 0 ? "通过" : $"分叉@{div}";
            return $"{mode,-22} {status,-12} size={bytes,7} B  commands={data.Commands.Count,4}  frames={data.Frames.Count,4}";
        }

        private static Command?[] BuildScriptedCommands()
        {
            var arr = new Command?[Ticks];
            for (int t = 0; t < 50; t++) arr[t] = new Command(CommandType.MoveStart, MoveDir.E, (uint)t);
            arr[50] = new Command(CommandType.MoveStop, MoveDir.None, 50);
            for (int t = 60; t < 200; t += 20) arr[t] = new Command(CommandType.Attack, MoveDir.None, (uint)t);
            arr[110] = new Command(CommandType.Skill, MoveDir.None, 110);
            arr[240] = new Command(CommandType.Skill, MoveDir.None, 240);
            for (int t = 250; t < 300; t++) arr[t] = new Command(CommandType.MoveStart, MoveDir.S, (uint)t);
            arr[300] = new Command(CommandType.MoveStop, MoveDir.None, 300);
            for (int t = 310; t < Ticks; t += 15) arr[t] = new Command(CommandType.Attack, MoveDir.None, (uint)t);
            return arr;
        }
    }
}
