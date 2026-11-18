using System.IO;

namespace BattleReplay.Core
{
    /// <summary>A 方案回放：按 tick 直接恢复对应快照帧。</summary>
    public class ReplayFrameSource : IReplayFrameSource
    {
        private readonly IBattleSource battle;
        private readonly ReplayData data;

        public ReplayFrameSource(IBattleSource battle, ReplayData data)
        {
            this.battle = battle;
            this.data = data;
        }

        public void ApplyFrame(uint tick)
        {
            if (tick >= (uint)data.Frames.Count) return;

            using (var ms = new MemoryStream(data.Frames[(int)tick]))
            using (var br = new BinaryReader(ms))
            {
                battle.RestoreSnapshot(br);
            }
        }
    }
}
