using BattleReplay.Battle;
using BattleReplay.Core;
using UnityEditor;
using UnityEngine;

namespace BattleReplay.Editor
{
    /// <summary>确定性验证：同一命令序列跑两遍，逐 tick 比对状态哈希，定位首次分叉。</summary>
    public static class DeterminismTest
    {
        private const int Ticks = 600;
        private const ulong Seed = 123456789UL;

        [MenuItem("BattleReplay/运行确定性验证")]
        public static void Run()
        {
            Command?[] commands = BuildScriptedCommands();
            ulong[] a = RunOnce(commands);
            ulong[] b = RunOnce(commands);

            int divergence = -1;
            for (int i = 0; i < Ticks; i++)
            {
                if (a[i] != b[i]) { divergence = i; break; }
            }

            if (divergence < 0)
                Debug.Log($"[确定性验证] 通过：{Ticks} tick 两次运行状态哈希完全一致（seed={Seed}）。");
            else
                Debug.LogWarning($"[确定性验证] 分叉于 tick {divergence}：哈希 {a[divergence]} vs {b[divergence]}");
        }

        private static ulong[] RunOnce(Command?[] commands)
        {
            var c = BattleController.CreateDefault(Seed);
            var hashes = new ulong[Ticks];
            for (int t = 0; t < Ticks; t++)
            {
                Command? cmd = t < commands.Length ? commands[t] : null;
                c.ManualTick(0.02f, cmd);
                hashes[t] = c.GetStateHash();
            }
            return hashes;
        }

        private static Command?[] BuildScriptedCommands()
        {
            var arr = new Command?[Ticks];
            // 0-49：向东移动（靠近敌人）
            for (int t = 0; t < 50; t++) arr[t] = new Command(CommandType.MoveStart, MoveDir.E, (uint)t);
            arr[50] = new Command(CommandType.MoveStop, MoveDir.None, 50);
            // 60-200：每隔 20 tick 普攻
            for (int t = 60; t < 200; t += 20) arr[t] = new Command(CommandType.Attack, MoveDir.None, (uint)t);
            // 技能两次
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
