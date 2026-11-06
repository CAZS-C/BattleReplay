using System.IO;

namespace BattleReplay.Core
{
    /// <summary>
    /// 战斗系统对外暴露的适配接口（回放系统只依赖它，不碰具体战斗实现）。
    /// 解耦后：换战斗源（主力自研场景 / 3D Game Kit 对照组）无需重写回放。
    /// </summary>
    public interface IBattleSource
    {
        /// <summary>推进一步仿真（移动/AI/冷却/受击）。cmd 为本 tick 要执行的命令，无则 null。</summary>
        void ManualTick(float fixedDt, Command? cmd);

        /// <summary>把当前状态写入快照（方案 A/C 录制用）。</summary>
        void CaptureSnapshot(BinaryWriter w);

        /// <summary>从快照恢复状态（跳转/锚点用）。</summary>
        void RestoreSnapshot(BinaryReader r);

        /// <summary>状态哈希，用于逐 tick 检测漂移（float 字段先量化）。</summary>
        ulong GetStateHash();
    }
}
