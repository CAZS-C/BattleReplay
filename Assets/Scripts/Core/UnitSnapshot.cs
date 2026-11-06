using UnityEngine;

namespace BattleReplay.Core
{
    /// <summary>动画状态枚举（快照字段，粗粒度）。</summary>
    public enum AnimState : byte { Idle = 0, Move, Attack, Skill, Dead }

    /// <summary>
    /// 快照字段白名单（每单位）：A/C 方案「全量状态」收敛到的明确有限字段集合。
    /// 血量用 int（整数结算零浮点漂移）；yaw 平面移动只存 1 自由度。
    /// </summary>
    public struct UnitSnapshot
    {
        public Vector3 Position;
        public float Yaw;
        public int Health;
        public float SkillCooldownRemaining;
        public AnimState Anim;
    }
}
