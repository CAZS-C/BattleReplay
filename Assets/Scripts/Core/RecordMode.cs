namespace BattleReplay.Core
{
    /// <summary>三种录制方案：A 全帧快照 / B 纯命令 / C 命令+锚点。</summary>
    public enum RecordMode
    {
        A_SnapshotEveryFrame = 0,
        B_CommandOnly = 1,
        C_Hybrid = 2
    }
}
