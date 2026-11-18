using System.Collections.Generic;
using System.IO;

namespace BattleReplay.Core
{
    /// <summary>
    /// B 方案录制器：只记录命令流（外加初始快照与种子），停止时写 .replay。
    /// 命令先缓存在内存、停止时一次性写盘（B 模式命令量很小，够用；A/C 的流式写入在后续步骤处理）。
    /// </summary>
    public class BattleRecorder
    {
        private readonly List<Command> commands = new List<Command>();
        private byte[] initialSnapshot;
        private ulong seed;
        private float fixedDt;
        private uint tickCount;

        public bool IsRecording { get; private set; }
        public int CommandCount => commands.Count;
        public uint TotalTicks => tickCount;

        public void Start(IBattleSource battle, ulong seed, float fixedDt)
        {
            commands.Clear();
            this.seed = seed;
            this.fixedDt = fixedDt;
            tickCount = 0;

            // 抓取 tick 0 的初始快照（单位状态 + RNG 状态），保证回放从同一初始态开始
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                battle.CaptureSnapshot(bw);
                initialSnapshot = ms.ToArray();
            }

            IsRecording = true;
        }

        /// <summary>每个仿真 tick 调用一次，记录本 tick 的命令（若有）。</summary>
        public void OnTick(uint tick, Command? cmd)
        {
            if (!IsRecording) return;
            if (cmd.HasValue)
            {
                // 用录制器的 tick 盖章，不依赖输入源自己的 tick
                commands.Add(new Command(cmd.Value.Type, cmd.Value.Dir, tick));
            }
            tickCount = tick + 1;
        }

        public void StopAndSave(string path)
        {
            IsRecording = false;
            ReplayFile.Save(path, seed, fixedDt, tickCount, initialSnapshot, commands);
        }
    }
}
