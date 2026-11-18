using System.Collections.Generic;

namespace BattleReplay.Core
{
    /// <summary>回放输入源：按仿真 tick 从 .replay 的命令流中取命令。</summary>
    public class ReplayInputProvider : IInputProvider
    {
        private readonly List<Command> commands;
        private int index;

        public ReplayInputProvider(List<Command> commands)
        {
            this.commands = commands;
        }

        public Command? PollCommand(uint tick)
        {
            // 跳过已过期的命令（容错：跳转后 tick 可能已越过若干命令）
            while (index < commands.Count && commands[index].Tick < tick) index++;
            if (index < commands.Count && commands[index].Tick == tick)
            {
                return commands[index++];
            }
            return null;
        }

        public void Reset() => index = 0;

        /// <summary>把游标定位到第一条 tick >= 指定 tick 的命令（C 方案从锚点开始喂命令）。</summary>
        public void ResetToTick(uint tick)
        {
            index = 0;
            while (index < commands.Count && commands[index].Tick < tick) index++;
        }

        public bool IsFinished => index >= commands.Count;
    }
}
