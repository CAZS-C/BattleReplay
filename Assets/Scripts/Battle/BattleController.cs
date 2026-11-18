using System.Collections.Generic;
using System.IO;
using BattleReplay.Core;
using UnityEngine;

namespace BattleReplay.Battle
{
    /// <summary>
    /// 战斗控制器（纯逻辑，实现 IBattleSource）：拥有玩家 + 敌人 + 敌人 AI + 统一 RNG。
    /// 每个仿真 tick 按固定顺序推进：命令 → AI → 移动 → 结算 → 冷却，这是确定性的来源。
    /// </summary>
    public class BattleController : IBattleSource
    {
        public BattleUnit Player { get; }
        public BattleUnit Enemy { get; }

        // 注意：Xorshift64 是 struct，必须用「字段」而非「属性」访问，否则 Range() 会修改副本导致 RNG 不推进。
        private Xorshift64 rng;

        private readonly List<BattleUnit> units = new List<BattleUnit>(2);
        private readonly EnemyAI enemyAI = new EnemyAI();

        /// <summary>批量/实验回放时关闭战斗日志，避免刷屏与拖慢。</summary>
        public bool CombatLogEnabled = true;

        private void LogCombat(string msg)
        {
            if (CombatLogEnabled) Debug.Log(msg);
        }

        private BattleController(BattleUnit player, BattleUnit enemy, ulong seed)
        {
            Player = player;
            Enemy = enemy;
            units.Add(player);
            units.Add(enemy);
            rng = new Xorshift64(seed);
        }

        /// <summary>创建默认 1v1 配置（确定性测试与场景共用）。</summary>
        public static BattleController CreateDefault(ulong seed)
        {
            var player = new BattleUnit
            {
                Id = 0, IsPlayer = true,
                Position = new Vector3(0f, 0f, 0f), Yaw = 0f,
                MaxHealth = 100, Health = 100, MoveSpeed = 5f,
                AttackRange = 2.5f, AttackDamage = 15, AttackCooldown = 0.6f,
                SkillRange = 3.5f, SkillDamage = 35, SkillCooldownTotal = 3f,
            };
            var enemy = new BattleUnit
            {
                Id = 1, IsPlayer = false,
                Position = new Vector3(3f, 0f, 0f), Yaw = 180f,
                MaxHealth = 120, Health = 120, MoveSpeed = 3.5f,
                AttackRange = 2.0f, AttackDamage = 12, AttackCooldown = 0.8f,
            };
            return new BattleController(player, enemy, seed);
        }

        public void ManualTick(float fixedDt, Command? cmd)
        {
            // 1. 清空本 tick 意图
            Player.WantsAttack = Player.WantsSkill = false;
            Enemy.WantsAttack = Enemy.WantsSkill = false;

            // 2. 玩家命令 → 意图
            if (cmd.HasValue) ApplyCommand(cmd.Value);

            // 3. 敌人 AI 决策（设移动方向 + WantsAttack）
            enemyAI.Decide(Enemy, Player);

            // 4. 移动（更新位置/朝向/Idle/Move 动画）
            Player.Move(fixedDt);
            Enemy.Move(fixedDt);

            // 5. 攻击/技能结算（距离判定，消费 RNG，顺序固定：敌人 → 玩家普攻 → 玩家技能）
            ResolveCombat();

            // 6. 冷却推进
            Player.TickCooldowns(fixedDt);
            Enemy.TickCooldowns(fixedDt);
        }

        private void ApplyCommand(Command cmd)
        {
            switch (cmd.Type)
            {
                case CommandType.MoveStart:
                    Player.CurrentMoveDir = DirToVector(cmd.Dir);
                    break;
                case CommandType.MoveStop:
                    Player.CurrentMoveDir = Vector3.zero;
                    break;
                case CommandType.Attack:
                    Player.WantsAttack = true;
                    break;
                case CommandType.Skill:
                    Player.WantsSkill = true;
                    break;
            }
        }

        private void ResolveCombat()
        {
            // 敌人近战（先，固定顺序）
            if (Enemy.WantsAttack && !Enemy.IsDead && !Player.IsDead && Enemy.AttackCooldownRemaining <= 0f)
            {
                if (DistanceXZ(Enemy, Player) <= Enemy.AttackRange)
                {
                    int dmg = Enemy.AttackDamage + rng.Range(-3, 4);
                    Player.TakeDamage(dmg);
                    // 攻击间隔带抖动（消费 RNG）
                    Enemy.AttackCooldownRemaining = Enemy.AttackCooldown * (1f + rng.Range(-20, 21) / 100f);
                    Enemy.Anim = AnimState.Attack;
                    LogCombat($"[战斗] 敌人普攻命中 玩家 -{dmg}（玩家剩余 {Player.Health}）");
                }
            }

            // 玩家普攻
            if (Player.WantsAttack && !Player.IsDead && !Enemy.IsDead)
            {
                if (Player.AttackCooldownRemaining > 0f)
                {
                    LogCombat($"[战斗] 玩家普攻：冷却中（剩余 {Player.AttackCooldownRemaining:F2}s）");
                }
                else
                {
                    float dist = DistanceXZ(Player, Enemy);
                    if (dist <= Player.AttackRange)
                    {
                        int dmg = Player.AttackDamage + rng.Range(-3, 4);
                        Enemy.TakeDamage(dmg);
                        Player.AttackCooldownRemaining = Player.AttackCooldown;
                        Player.Anim = AnimState.Attack;
                        LogCombat($"[战斗] 玩家普攻命中 敌人 -{dmg}（敌人剩余 {Enemy.Health}）");
                    }
                    else
                    {
                        LogCombat($"[战斗] 玩家普攻未命中：距离 {dist:F2} > {Player.AttackRange}");
                    }
                }
            }

            // 玩家技能
            if (Player.WantsSkill && !Player.IsDead && !Enemy.IsDead)
            {
                if (Player.SkillCooldownRemaining > 0f)
                {
                    LogCombat($"[战斗] 玩家技能：冷却中（剩余 {Player.SkillCooldownRemaining:F2}s）");
                }
                else
                {
                    float dist = DistanceXZ(Player, Enemy);
                    if (dist <= Player.SkillRange)
                    {
                        int dmg = Player.SkillDamage + rng.Range(-4, 5);
                        Enemy.TakeDamage(dmg);
                        Player.SkillCooldownRemaining = Player.SkillCooldownTotal;
                        Player.Anim = AnimState.Skill;
                        LogCombat($"[战斗] 玩家技能命中 敌人 -{dmg}（敌人剩余 {Enemy.Health}）");
                    }
                    else
                    {
                        LogCombat($"[战斗] 玩家技能未命中：距离 {dist:F2} > {Player.SkillRange}");
                    }
                }
            }
        }

        private static float DistanceXZ(BattleUnit a, BattleUnit b)
        {
            float dx = a.Position.x - b.Position.x;
            float dz = a.Position.z - b.Position.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Vector3 DirToVector(MoveDir d)
        {
            switch (d)
            {
                case MoveDir.N: return new Vector3(0, 0, 1);
                case MoveDir.NE: return new Vector3(1, 0, 1).normalized;
                case MoveDir.E: return new Vector3(1, 0, 0);
                case MoveDir.SE: return new Vector3(1, 0, -1).normalized;
                case MoveDir.S: return new Vector3(0, 0, -1);
                case MoveDir.SW: return new Vector3(-1, 0, -1).normalized;
                case MoveDir.W: return new Vector3(-1, 0, 0);
                case MoveDir.NW: return new Vector3(-1, 0, 1).normalized;
                default: return Vector3.zero;
            }
        }

        // ---- IBattleSource ----

        public void CaptureSnapshot(BinaryWriter w)
        {
            w.Write(units.Count);
            foreach (var u in units) WriteUnit(w, u);
            w.Write(rng.State);
        }

        public void RestoreSnapshot(BinaryReader r)
        {
            int count = r.ReadInt32();
            for (int i = 0; i < count && i < units.Count; i++)
            {
                ReadUnit(r, units[i]);
            }
            rng = new Xorshift64(r.ReadUInt64());
        }

        public ulong GetStateHash()
        {
            ulong hash = 1469598103934665603UL; // FNV-1a offset basis
            foreach (var u in units)
            {
                hash = HashInt(hash, u.Id);
                hash = HashInt(hash, u.IsPlayer ? 1 : 0);
                hash = HashInt(hash, Quantize(u.Position.x, 100));
                hash = HashInt(hash, Quantize(u.Position.y, 100));
                hash = HashInt(hash, Quantize(u.Position.z, 100));
                hash = HashInt(hash, Quantize(u.Yaw, 10));
                hash = HashInt(hash, u.Health);
                hash = HashInt(hash, Quantize(u.AttackCooldownRemaining, 1000));
                hash = HashInt(hash, Quantize(u.SkillCooldownRemaining, 1000));
                hash = HashInt(hash, (int)u.Anim);
            }
            return HashULong(hash, rng.State);
        }

        private static void WriteUnit(BinaryWriter w, BattleUnit u)
        {
            w.Write(u.Id);
            w.Write(u.IsPlayer);
            w.Write(u.Position.x); w.Write(u.Position.y); w.Write(u.Position.z);
            w.Write(u.Yaw);
            w.Write(u.Health);
            w.Write(u.AttackCooldownRemaining);
            w.Write(u.SkillCooldownRemaining);
            w.Write((byte)u.Anim);
            w.Write(u.CurrentMoveDir.x); w.Write(u.CurrentMoveDir.y); w.Write(u.CurrentMoveDir.z);
        }

        private static void ReadUnit(BinaryReader r, BattleUnit u)
        {
            u.Id = r.ReadInt32();
            u.IsPlayer = r.ReadBoolean();
            u.Position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            u.Yaw = r.ReadSingle();
            u.Health = r.ReadInt32();
            u.AttackCooldownRemaining = r.ReadSingle();
            u.SkillCooldownRemaining = r.ReadSingle();
            u.Anim = (AnimState)r.ReadByte();
            u.CurrentMoveDir = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }

        // 量化：把 float 按 scale 放大取整，避免逐位哈希把无害抖动误判为分叉。
        private static int Quantize(float v, int scale) => (int)Mathf.Round(v * scale);

        private static ulong HashInt(ulong hash, int v)
        {
            hash ^= (uint)v;
            hash *= 1099511628211UL;
            return hash;
        }

        private static ulong HashULong(ulong hash, ulong v)
        {
            hash ^= v;
            hash *= 1099511628211UL;
            return hash;
        }
    }
}
