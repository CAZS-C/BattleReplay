using System;
using System.IO;

namespace BattleReplay.Core
{
    /// <summary>
    /// 回放控制器（B 模式）：播放/暂停/跳转。
    /// B 模式没有锚点，跳转 = 恢复初始快照 + 从 tick 0 快进到目标 tick（O(T)，方案 B 的固有代价）。
    /// 只依赖 IBattleSource，不依赖具体 BattleController，保持 Core 层不反向依赖 Battle 层。
    /// </summary>
    public class BattlePlayer
    {
        private readonly IBattleSource battle;
        private readonly SimulationDriver driver;
        private readonly ReplayInputProvider input;
        private readonly ReplayData data;

        public uint TotalTicks => data.TotalTicks;
        public uint CurrentTick => driver.CurrentTick;
        public bool IsPaused => driver.IsPaused;

        public BattlePlayer(IBattleSource battle, SimulationDriver driver, ReplayInputProvider input, ReplayData data)
        {
            this.battle = battle;
            this.driver = driver;
            this.input = input;
            this.data = data;
        }

        public void Play() => driver.IsPaused = false;
        public void Pause() => driver.IsPaused = true;
        public void TogglePause() => driver.IsPaused = !driver.IsPaused;

        public void Seek(uint targetTick)
        {
            if (data.TotalTicks == 0) return;
            if (targetTick > data.TotalTicks) targetTick = data.TotalTicks;

            // 恢复初始快照（单位状态 + RNG 状态），再从 0 快进
            using (var ms = new MemoryStream(data.InitialSnapshot))
            using (var br = new BinaryReader(ms))
            {
                battle.RestoreSnapshot(br);
            }

            input.Reset();
            driver.ResetClock(0);
            driver.FastForwardTo(targetTick);
        }

        public void Restart() => Seek(0);
    }
}
