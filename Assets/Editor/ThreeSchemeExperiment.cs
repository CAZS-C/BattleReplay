using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using BattleReplay.Battle;
using BattleReplay.Core;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace BattleReplay.Editor
{
    /// <summary>
    /// 三方案对比实验（3000 tick / 60 秒）：
    ///   1) A/B/C 各录同一场战斗，比较文件大小；
    ///   2) 逐 tick 哈希验证回放精度；
    ///   3) 跳到 25/50/100% 时实际重建的 tick 数与耗时；
    ///   4) C 方案锚点间隔 N 扫描（30/60/120/300/600）。
    /// 结果打印到 Console，并写入 Replays/experiments/*.csv。
    /// </summary>
    public static class ThreeSchemeExperiment
    {
        private const int Ticks = 3000;
        private const ulong Seed = 123456789UL;
        private const float Dt = 0.02f;
        private const int DefaultAnchor = 120;

        [MenuItem("BattleReplay/运行三方案对比实验")]
        public static void Run()
        {
            Command?[] commands = BuildCommands(Ticks);
            ulong[] reference = BuildReference(commands);

            var csv = new StringBuilder();
            csv.AppendLine("mode,bytes,commands,frames,divergence,seekTicks25,seekTicks50,seekTicks100,seekMsAvg");

            Debug.Log("=== 三方案对比（3000 tick / 60 秒）===");
            foreach (var mode in new[]
            {
                RecordMode.A_SnapshotEveryFrame,
                RecordMode.B_CommandOnly,
                RecordMode.C_Hybrid
            })
            {
                Result r = Measure(mode, DefaultAnchor, commands, reference, verify: true);
                csv.AppendLine($"{ModeName(mode)},{r.Bytes},{r.Commands},{r.Frames},{r.Divergence},{r.SeekTicks25},{r.SeekTicks50},{r.SeekTicks100},{r.SeekMsAvg:F3}");
                Debug.Log($"{ModeName(mode),-2} size={r.Bytes,8} B  commands={r.Commands,4}  frames={r.Frames,4}  divergence={r.Divergence}  seekTicks(25/50/100%)={r.SeekTicks25}/{r.SeekTicks50}/{r.SeekTicks100}  seek={r.SeekMsAvg:F3} ms");
            }

            var sweep = new StringBuilder();
            sweep.AppendLine("anchorN,bytes,frames,worstCaseReconstructionTicks");

            Debug.Log("=== C 锚点间隔扫描（重建成本取 tick 2999）===");
            foreach (int n in new[] { 30, 60, 120, 300, 600 })
            {
                Result r = Measure(RecordMode.C_Hybrid, n, commands, reference, verify: false);
                sweep.AppendLine($"{n},{r.Bytes},{r.Frames},{r.SeekTicksWorst}");
                Debug.Log($"N={n,-3} size={r.Bytes,8} B  frames={r.Frames,4}  worstReconstructionTicks={r.SeekTicksWorst}");
            }

            string dir = Path.Combine(Application.dataPath, "../Replays/experiments");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "three_scheme.csv"), csv.ToString(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, "anchor_sweep.csv"), sweep.ToString(), Encoding.UTF8);
            Debug.Log($"[实验] CSV 已写入 {dir}");
        }

        private class Result
        {
            public long Bytes;
            public int Commands;
            public int Frames;
            public int Divergence = -1;
            public uint SeekTicks25, SeekTicks50, SeekTicks100;
            public uint SeekTicksWorst;
            public double SeekMsAvg;
        }

        private static Result Measure(RecordMode mode, int anchorN, Command?[] commands, ulong[] reference, bool verify)
        {
            // 1) 录制
            var recorder = new BattleRecorder();
            var battle = BattleController.CreateDefault(Seed);
            battle.CombatLogEnabled = false;
            recorder.Start(battle, Seed, Dt, mode, anchorN);
            for (int t = 0; t < Ticks; t++)
            {
                Command? cmd = t < commands.Length ? commands[t] : null;
                battle.ManualTick(Dt, cmd);
                recorder.OnTick((uint)t, cmd);
            }

            string path = Path.Combine(Application.dataPath, $"../Replays/experiments/{ModeName(mode)}_N{anchorN}.replay");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            recorder.StopAndSave(path);

            var result = new Result
            {
                Bytes = new FileInfo(path).Length,
                Commands = recorder.CommandCount,
                Frames = recorder.FrameCount,
            };

            ReplayData data = ReplayFile.Load(path);

            // 2) 精度
            if (verify) result.Divergence = Verify(mode, data, reference);

            // 3) 跳转成本
            var seekBattle = BattleController.CreateDefault(data.Seed);
            uint[] targets = { Ticks / 4, Ticks / 2, Ticks };
            var recon = new uint[3];
            double totalMs = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                double sum = 0;
                for (int rep = 0; rep < 5; rep++)
                {
                    var sw = Stopwatch.StartNew();
                    recon[i] = SeekAndCount(mode, data, seekBattle, (uint)targets[i]);
                    sw.Stop();
                    sum += sw.Elapsed.TotalMilliseconds;
                }
                totalMs += sum / 5.0;
            }

            result.SeekTicks25 = recon[0];
            result.SeekTicks50 = recon[1];
            result.SeekTicks100 = recon[2];
            // 最坏情况：tick 2999（通常不是锚点），能反映锚点间隔 N 的重建成本
            result.SeekTicksWorst = SeekAndCount(mode, data, seekBattle, (uint)(Ticks - 1));
            result.SeekMsAvg = totalMs / 3.0;
            return result;
        }

        private static int Verify(RecordMode mode, ReplayData data, ulong[] reference)
        {
            var b = BattleController.CreateDefault(data.Seed);
            b.CombatLogEnabled = false;

            if (mode == RecordMode.A_SnapshotEveryFrame)
            {
                var frames = new ReplayFrameSource(b, data);
                for (int k = 0; k <= Ticks; k++)
                {
                    frames.ApplyFrame((uint)k);
                    if (b.GetStateHash() != reference[k]) return k;
                }
                return -1;
            }

            if (mode == RecordMode.B_CommandOnly)
            {
                using (var ms = new MemoryStream(data.InitialSnapshot))
                using (var br = new BinaryReader(ms)) b.RestoreSnapshot(br);

                var input = new ReplayInputProvider(data.Commands);
                if (b.GetStateHash() != reference[0]) return 0;
                for (int k = 1; k <= Ticks; k++)
                {
                    Command? cmd = input.PollCommand((uint)(k - 1));
                    b.ManualTick(Dt, cmd);
                    if (b.GetStateHash() != reference[k]) return k;
                }
                return -1;
            }

            // C：每个 K 都走「锚点 + 快进」，同时验证锚点 seek 的正确性
            int interval = Math.Max(1, data.AnchorInterval);
            var inputC = new ReplayInputProvider(data.Commands);
            for (int k = 0; k <= Ticks; k++)
            {
                uint anchorTick = (uint)((k / interval) * interval);
                int anchorIndex = (int)(anchorTick / interval);

                using (var ms = new MemoryStream(data.Frames[anchorIndex]))
                using (var br = new BinaryReader(ms)) b.RestoreSnapshot(br);

                inputC.ResetToTick(anchorTick);
                for (uint t = anchorTick; t < (uint)k; t++)
                {
                    Command? cmd = inputC.PollCommand(t);
                    b.ManualTick(Dt, cmd);
                }

                if (b.GetStateHash() != reference[k]) return k;
            }
            return -1;
        }

        /// <summary>执行一次 seek，返回实际重建的 tick 数。</summary>
        private static uint SeekAndCount(RecordMode mode, ReplayData data, BattleController battle, uint target)
        {
            battle.CombatLogEnabled = false;

            if (mode == RecordMode.A_SnapshotEveryFrame)
            {
                var frames = new ReplayFrameSource(battle, data);
                frames.ApplyFrame(target);
                return 0;
            }

            if (mode == RecordMode.C_Hybrid)
            {
                int interval = Math.Max(1, data.AnchorInterval);
                uint anchorTick = (target / (uint)interval) * (uint)interval;
                int anchorIndex = (int)(anchorTick / (uint)interval);

                using (var ms = new MemoryStream(data.Frames[anchorIndex]))
                using (var br = new BinaryReader(ms)) battle.RestoreSnapshot(br);

                var input = new ReplayInputProvider(data.Commands);
                input.ResetToTick(anchorTick);

                uint recon = 0;
                for (uint t = anchorTick; t < target; t++)
                {
                    Command? cmd = input.PollCommand(t);
                    battle.ManualTick(Dt, cmd);
                    recon++;
                }
                return recon;
            }

            // B：从 0 重放
            using (var ms = new MemoryStream(data.InitialSnapshot))
            using (var br = new BinaryReader(ms)) battle.RestoreSnapshot(br);

            var inputB = new ReplayInputProvider(data.Commands);
            inputB.Reset();

            uint reconB = 0;
            for (uint t = 0; t < target; t++)
            {
                Command? cmd = inputB.PollCommand(t);
                battle.ManualTick(Dt, cmd);
                reconB++;
            }
            return reconB;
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

        private static Command?[] BuildCommands(int ticks)
        {
            var arr = new Command?[ticks];
            for (int t = 0; t < ticks; t++)
            {
                Command? cmd = null;

                // 每 300 tick 换方向移动 150 tick，其余时间停下
                if (t % 300 == 0)
                {
                    int phase = (t / 300) % 4;
                    MoveDir dir = phase == 0 ? MoveDir.N : phase == 1 ? MoveDir.E : phase == 2 ? MoveDir.S : MoveDir.W;
                    cmd = new Command(CommandType.MoveStart, dir, (uint)t);
                }
                else if (t % 300 == 150)
                {
                    cmd = new Command(CommandType.MoveStop, MoveDir.None, (uint)t);
                }
                // 每 600 tick 一个技能（避开移动/停止的 tick）
                else if (t % 600 == 200)
                {
                    cmd = new Command(CommandType.Skill, MoveDir.None, (uint)t);
                }
                // 每 40 tick 一次普攻
                else if (t % 40 == 10)
                {
                    cmd = new Command(CommandType.Attack, MoveDir.None, (uint)t);
                }

                arr[t] = cmd;
            }
            return arr;
        }

        private static string ModeName(RecordMode m)
        {
            switch (m)
            {
                case RecordMode.A_SnapshotEveryFrame: return "A";
                case RecordMode.C_Hybrid: return "C";
                default: return "B";
            }
        }
    }
}
