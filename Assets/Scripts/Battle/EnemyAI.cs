using BattleReplay.Core;
using UnityEngine;

namespace BattleReplay.Battle
{
    /// <summary>
    /// 敌人 AI（确定性）：追踪 + 近战。
    /// 决策只设意图（移动方向 + WantsAttack），伤害/冷却/随机统一在 BattleController.ResolveCombat 结算，
    /// 保证 RNG 消费顺序固定。
    /// </summary>
    public class EnemyAI
    {
        public void Decide(BattleUnit enemy, BattleUnit player)
        {
            enemy.WantsAttack = false;
            if (enemy.IsDead || player.IsDead)
            {
                enemy.CurrentMoveDir = Vector3.zero;
                return;
            }

            Vector3 toPlayer = player.Position - enemy.Position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (dist > enemy.AttackRange)
            {
                enemy.CurrentMoveDir = toPlayer.normalized; // 追踪
            }
            else
            {
                enemy.CurrentMoveDir = Vector3.zero;
                enemy.WantsAttack = true;                   // 在范围内：请求近战
            }
        }
    }
}
