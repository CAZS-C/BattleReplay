using System;
using System.IO;

namespace BattleReplay.Core
{
    /// <summary>
    /// 回放控制器（A/B/C 通用）：
    ///   A = 直接恢复目标 tick 的帧（O(1)）；
    ///   B = 恢复初始快照 + 从 0 快进（O(T)）；
    ///   C = 恢复最近锚点 + 快进剩余命令（O(N)）。
    /// 只依赖 IBattleSource，保持 Core 层不反向依赖 Battle 层。
    /// </summary>
    public class BattlePlayer
    {
        private readonly IBattleSource battle;
        private readonly SimulationDriver driver;
        private readonly ReplayInputProvider input;       // B/C
        private readonly IReplayFrameSource frameSource;  // A
        private readonly ReplayData data;

        public uint TotalTicks => data.TotalTicks;
        public uint CurrentTick => driver.CurrentTick;
        public bool IsPaused => driver.IsPaused;
        public RecordMode Mode => data.Mode;

        public BattlePlayer(IBattleSource battle, SimulationDriver driver, ReplayInputProvider input, IReplayFrameSource frameSource, ReplayData data)
        {
            this.battle = battle;
            this.driver = driver;
            this.input = input;
            this.frameSource = frameSource;
            this.data = data;
        }

        public void Play() => driver.IsPaused = false;
        public void Pause() => driver.IsPaused = true;
        public void TogglePause() => driver.IsPaused = !driver.IsPaused;

        public void Seek(uint targetTick)
        {
            if (data.TotalTicks == 0) return;
            if (targetTick > data.TotalTicks) targetTick = data.TotalTicks;

            switch (data.Mode)
            {
                case RecordMode.A_SnapshotEveryFrame:
                    frameSource.ApplyFrame(targetTick);
                    driver.ResetClock(targetTick);
                    break;

                case RecordMode.C_Hybrid:
                {
                    int interval = Math.Max(1, data.AnchorInterval);
                    uint anchorTick = (targetTick / (uint)interval) * (uint)interval;
                    int anchorIndex = (int)(anchorTick / (uint)interval);
                    RestoreFrame(anchorIndex);
                    input.ResetToTick(anchorTick);
                    driver.ResetClock(anchorTick);
                    driver.FastForwardTo(targetTick);
                    break;
                }

                default:
                    RestoreInitial();
                    input.Reset();
                    driver.ResetClock(0);
                    driver.FastForwardTo(targetTick);
                    break;
            }
        }

        public void Restart() => Seek(0);

        private void RestoreInitial()
        {
            using (var ms = new MemoryStream(data.InitialSnapshot))
            using (var br = new BinaryReader(ms))
            {
                battle.RestoreSnapshot(br);
            }
        }

        private void RestoreFrame(int index)
        {
            if (index < 0 || index >= data.Frames.Count) return;
            using (var ms = new MemoryStream(data.Frames[index]))
            using (var br = new BinaryReader(ms))
            {
                battle.RestoreSnapshot(br);
            }
        }
    }
}
