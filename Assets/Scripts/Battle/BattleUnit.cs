using BattleReplay.Core;
using UnityEngine;

namespace BattleReplay.Battle
{
    /// <summary>
    /// 战斗单位（纯逻辑，不含 MonoBehaviour/物理），确定性仿真的状态载体。
    /// 逻辑层与表现层分离：逻辑用纯浮点运算推进，表现层（GameObject/CharacterController）只做同步。
    /// </summary>
    public class BattleUnit
    {
        public int Id;
        public bool IsPlayer;

        // 状态（快照白名单覆盖 Position/Yaw/Health/SkillCooldownRemaining/Anim）
        public Vector3 Position;
        public float Yaw;
        public int MaxHealth;
        public int Health;
        public AnimState Anim;

        // 属性
        public float MoveSpeed;
        public float AttackRange;
        public int AttackDamage;
        public float AttackCooldown;      // 普攻冷却总时长
        public float SkillRange;
        public int SkillDamage;
        public float SkillCooldownTotal;  // 技能冷却总时长

        // 运行时冷却
        public float AttackCooldownRemaining;
        public float SkillCooldownRemaining;

        // 本 tick 意图（由命令/AI 设置，ResolveCombat 消费，每 tick 开头清空）
        public bool WantsAttack;
        public bool WantsSkill;

        // 当前移动方向（world，XZ 平面）
        public Vector3 CurrentMoveDir;

        public bool IsDead => Health <= 0;

        public void Move(float dt)
        {
            if (IsDead) { CurrentMoveDir = Vector3.zero; return; }
            if (CurrentMoveDir.sqrMagnitude > 0.0001f)
            {
                Position += CurrentMoveDir * (MoveSpeed * dt);
                Yaw = Mathf.Atan2(CurrentMoveDir.x, CurrentMoveDir.z) * Mathf.Rad2Deg;
                Anim = AnimState.Move;
            }
            else
            {
                Anim = AnimState.Idle;
            }
        }

        public void TickCooldowns(float dt)
        {
            if (AttackCooldownRemaining > 0f) AttackCooldownRemaining = Mathf.Max(0f, AttackCooldownRemaining - dt);
            if (SkillCooldownRemaining > 0f) SkillCooldownRemaining = Mathf.Max(0f, SkillCooldownRemaining - dt);
        }

        public void TakeDamage(int dmg)
        {
            if (IsDead) return;
            Health = Mathf.Max(0, Health - dmg);
            if (Health <= 0) Anim = AnimState.Dead;
        }
    }
}
