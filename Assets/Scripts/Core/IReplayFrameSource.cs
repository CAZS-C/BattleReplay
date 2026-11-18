namespace BattleReplay.Core
{
    /// <summary>A 方案的帧来源：把指定 tick 的快照恢复到战斗（不跑逻辑）。</summary>
    public interface IReplayFrameSource
    {
        void ApplyFrame(uint tick);
    }
}
