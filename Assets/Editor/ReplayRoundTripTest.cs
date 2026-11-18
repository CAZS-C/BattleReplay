using System.IO;
using BattleReplay.Battle;
using BattleReplay.Core;
using UnityEditor;
using UnityEngine;

namespace BattleReplay.Editor
{
    /// <summary>
    /// B 方案往返测试：脚本命令 → 存 .replay → 读回 → 回放，逐 tick 哈希比对。
    /// 这是「命令录制→文件→回放」链路的硬指标。
    /// </summary>
    public static class ReplayRoundTripTest
    {
        private const int Ticks = 600;
        private const ulong Seed = 123456789UL;
        private const float Dt = 0.02f;

        [MenuItem("BattleReplay/运行 B 方案回放往返测试")]
        public static void Run()
        {
            Command?[] commands = BuildScriptedCommands();

            // 1) 录制：跑一遍并收集逐 tick 哈希
            var recorder = new BattleRecorder();
            var battle = BattleController.CreateDefault(Seed);
            recorder.Start(battle, Seed, Dt);
            var recorded = new ulong[Ticks];
            for (int t = 0; t < Ticks; t++)
            {
                Command? cmd = t < commands.Length ? commands[t] : null;
                battle.ManualTick(Dt, cmd);
                recorder.OnTick((uint)t, cmd);
                recorded[t] = battle.GetStateHash();
            }

            // 2) 写文件
            string path = Path.Combine(Application.dataPath, "../Replays/test_roundtrip.replay");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            recorder.StopAndSave(path);

            // 3) 读回并回放
            ReplayData data = ReplayFile.Load(path);
            var battle2 = BattleController.CreateDefault(data.Seed);
            using (var ms = new MemoryStream(data.InitialSnapshot))
            using (var br = new BinaryReader(ms))
            {
                battle2.RestoreSnapshot(br);
            }

            var input = new ReplayInputProvider(data.Commands);
            var replayed = new ulong[Ticks];
            for (int t = 0; t < Ticks; t++)
            {
                Command? cmd = input.PollCommand((uint)t);
                battle2.ManualTick(Dt, cmd);
                replayed[t] = battle2.GetStateHash();
            }

            // 4) 比对
            int div = -1;
            for (int i = 0; i < Ticks; i++)
            {
                if (recorded[i] != replayed[i]) { div = i; break; }
            }

            long bytes = new FileInfo(path).Length;
            if (div < 0)
                Debug.Log($"[B 方案往返] 通过：{Ticks} tick 逐 tick 哈希完全一致（{data.Commands.Count} 条命令，{bytes} 字节）。");
            else
                Debug.LogWarning($"[B 方案往返] 分叉于 tick {div}：{recorded[div]} vs {replayed[div]}");
        }

        private static Command?[] BuildScriptedCommands()
        {
            var arr = new Command?[Ticks];
            // 0-49：向东移动
            for (int t = 0; t < 50; t++) arr[t] = new Command(CommandType.MoveStart, MoveDir.E, (uint)t);
            arr[50] = new Command(CommandType.MoveStop, MoveDir.None, 50);
            // 60-200：每隔 20 tick 普攻
            for (int t = 60; t < 200; t += 20) arr[t] = new Command(CommandType.Attack, MoveDir.None, (uint)t);
            // 技能
            arr[110] = new Command(CommandType.Skill, MoveDir.None, 110);
            arr[240] = new Command(CommandType.Skill, MoveDir.None, 240);
            // 250-299：向南移动
            for (int t = 250; t < 300; t++) arr[t] = new Command(CommandType.MoveStart, MoveDir.S, (uint)t);
            arr[300] = new Command(CommandType.MoveStop, MoveDir.None, 300);
            // 310-599：每隔 15 tick 普攻
            for (int t = 310; t < Ticks; t += 15) arr[t] = new Command(CommandType.Attack, MoveDir.None, (uint)t);
            return arr;
        }
    }
}
