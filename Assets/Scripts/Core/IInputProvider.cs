namespace BattleReplay.Core
{
    /// <summary>
    /// 命令来源：录制时=键盘→命令；回放时=按 tick 读 .replay。
    /// 回放系统通过它把「谁提供输入」与「战斗逻辑」解耦。
    /// </summary>
    public interface IInputProvider
    {
        Command? PollCommand();
    }
}
