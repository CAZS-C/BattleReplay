namespace BattleReplay.Core
{
    /// <summary>移动方向：8 方向枚举（键盘 WASD 离散方向，精确、无浮点）。</summary>
    public enum MoveDir : byte
    {
        None = 0,
        N, NE, E, SE, S, SW, W, NW
    }

    /// <summary>命令类型：事件式命令（按下/松开 + 瞬时技能）。</summary>
    public enum CommandType : byte
    {
        MoveStart,  // 按下移动（dir 有效）
        MoveStop,   // 松开移动
        Attack,     // 普攻（瞬时按下）
        Skill       // 技能（瞬时按下）
    }

    /// <summary>
    /// 输入命令：录制层记录的原始玩家操作，是确定性回放的唯一依据。
    /// 连续移动用「按下/松开事件」表示，锚点附带当前按键状态集以支持跳转。
    /// </summary>
    public readonly struct Command
    {
        public readonly CommandType Type;
        public readonly MoveDir Dir;   // 仅 MoveStart 有效
        public readonly uint Tick;     // 发生于第几个仿真 tick（步骤 2 的录制器负责盖章，步骤 1 暂填 0）

        public Command(CommandType type, MoveDir dir, uint tick)
        {
            Type = type;
            Dir = dir;
            Tick = tick;
        }
    }
}
