using System;
using System.Collections.Generic;
using System.IO;

namespace BattleReplay.Core
{
    /// <summary>
    /// 三方案录制器：
    ///   A 每 tick 抓一份全量快照（帧 0 = 初始态）；
    ///   B 只记命令 + 初始快照；
    ///   C 记命令 + 每 N tick 抓一份锚点（锚点 0 = 初始态）。
    /// 帧/锚点按 CurrentTick 索引：A 的 frames[K] = CurrentTick=K 的状态；C 的 frames[k] = CurrentTick=k*N 的状态。
    /// </summary>
    public class BattleRecorder
    {
        private readonly List<Command> commands = new List<Command>();
        private readonly List<byte[]> frames = new List<byte[]>();
        private IBattleSource battle;
        private RecordMode mode;
        private int anchorInterval;
        private byte[] initialSnapshot;
        private ulong seed;
        private float fixedDt;
        private uint tickCount;
        private int frameSize;

        public bool IsRecording { get; private set; }
        public int CommandCount => commands.Count;
        public int FrameCount => frames.Count;
        public uint TotalTicks => tickCount;
        public RecordMode Mode => mode;

        public void Start(IBattleSource battle, ulong seed, float fixedDt, RecordMode mode, int anchorInterval = 120)
        {
            this.battle = battle;
            this.seed = seed;
            this.fixedDt = fixedDt;
            this.mode = mode;
            this.anchorInterval = Math.Max(1, anchorInterval);
            commands.Clear();
            frames.Clear();
            tickCount = 0;

            initialSnapshot = Capture(battle);
            frameSize = initialSnapshot.Length;

            // A 帧 0 / C 锚点 0 = 初始态（CurrentTick = 0）
            if (mode == RecordMode.A_SnapshotEveryFrame || mode == RecordMode.C_Hybrid)
                frames.Add(initialSnapshot);

            IsRecording = true;
        }

        /// <summary>每个 tick 处理完后调用（此时 CurrentTick = tick + 1）。</summary>
        public void OnTick(uint tick, Command? cmd)
        {
            if (!IsRecording) return;

            if (mode != RecordMode.A_SnapshotEveryFrame && cmd.HasValue)
                commands.Add(new Command(cmd.Value.Type, cmd.Value.Dir, tick));

            uint current = tick + 1;
            if (mode == RecordMode.A_SnapshotEveryFrame)
            {
                frames.Add(Capture(battle));
            }
            else if (mode == RecordMode.C_Hybrid && current % (uint)anchorInterval == 0)
            {
                frames.Add(Capture(battle));
            }

            tickCount = current;
        }

        public void StopAndSave(string path)
        {
            IsRecording = false;

            var data = new ReplayData
            {
                Mode = mode,
                Seed = seed,
                FixedDt = fixedDt,
                TotalTicks = tickCount,
                AnchorInterval = anchorInterval,
                FrameSize = frameSize,
                InitialSnapshot = initialSnapshot,
            };
            data.Commands.AddRange(commands);
            data.Frames.AddRange(frames);

            ReplayFile.Save(path, data);
        }

        private static byte[] Capture(IBattleSource battle)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                battle.CaptureSnapshot(bw);
                return ms.ToArray();
            }
        }
    }
}
