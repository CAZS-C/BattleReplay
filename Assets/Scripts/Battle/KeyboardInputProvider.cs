using BattleReplay.Core;
using UnityEngine;

namespace BattleReplay.Battle
{
    /// <summary>
    /// 键盘输入 → 命令（IInputProvider 的录制实现）。
    /// 移动用边沿检测（按下/松开事件），普攻/技能用按键按下事件，并带「本帧去重」，
    /// 避免 GetKeyDown 整帧为真而 PollCommand 每 tick 调用一次导致一帧重复触发。
    /// </summary>
    public class KeyboardInputProvider : IInputProvider
    {
        private readonly KeyCode attackKey = KeyCode.J;
        private readonly KeyCode skillKey = KeyCode.K;

        private MoveDir currentDir = MoveDir.None;

        // 本帧去重标记：保证一次按键只产出一条命令
        private int lastAttackFrame = -1;
        private int lastSkillFrame = -1;

        public Command? PollCommand(uint tick)
        {
            MoveDir dir = ReadMoveDir();
            if (dir != currentDir)
            {
                currentDir = dir;
                return dir == MoveDir.None
                    ? new Command(CommandType.MoveStop, MoveDir.None, tick)
                    : new Command(CommandType.MoveStart, dir, tick);
            }

            int frame = Time.frameCount;
            if (Input.GetKeyDown(attackKey) && lastAttackFrame != frame)
            {
                lastAttackFrame = frame;
                Debug.Log("[输入] 普攻 (J)");
                return new Command(CommandType.Attack, MoveDir.None, tick);
            }
            if (Input.GetKeyDown(skillKey) && lastSkillFrame != frame)
            {
                lastSkillFrame = frame;
                Debug.Log("[输入] 技能 (K)");
                return new Command(CommandType.Skill, MoveDir.None, tick);
            }
            return null;
        }

        private static MoveDir ReadMoveDir()
        {
            bool up = Input.GetKey(KeyCode.W);
            bool down = Input.GetKey(KeyCode.S);
            bool left = Input.GetKey(KeyCode.A);
            bool right = Input.GetKey(KeyCode.D);
            int x = (right ? 1 : 0) - (left ? 1 : 0);
            int z = (up ? 1 : 0) - (down ? 1 : 0);

            if (x == 0 && z == 0) return MoveDir.None;
            if (x > 0 && z > 0) return MoveDir.NE;
            if (x > 0 && z == 0) return MoveDir.E;
            if (x > 0 && z < 0) return MoveDir.SE;
            if (x == 0 && z > 0) return MoveDir.N;
            if (x == 0 && z < 0) return MoveDir.S;
            if (x < 0 && z > 0) return MoveDir.NW;
            if (x < 0 && z == 0) return MoveDir.W;
            return MoveDir.SW;
        }
    }
}
