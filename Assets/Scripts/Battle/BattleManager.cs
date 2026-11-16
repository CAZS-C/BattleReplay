using BattleReplay.Core;
using UnityEngine;

namespace BattleReplay.Battle
{
    /// <summary>
    /// 战斗管理器（挂在场景里的空物体上）：持有纯逻辑 BattleController，
    /// 绑定场景里的 Player/Enemy 表现对象，并在 LateUpdate 把逻辑位置同步到表现层。
    /// 逻辑层仍为纯 C#（确定性不受影响），表现对象来自真实场景而非运行时创建。
    /// </summary>
    public class BattleManager : MonoBehaviour
    {
        [SerializeField] private ulong seed = 20261008UL;
        [SerializeField] private Transform playerVisual;   // 玩家表现对象（胶囊）
        [SerializeField] private Transform enemyVisual;    // 敌人表现对象（胶囊）
        [SerializeField] private Camera cam;

        private BattleController controller;

        void Awake()
        {
            // 表现对象引用（未在 Inspector 拖拽时按名字兜底查找）
            if (playerVisual == null) playerVisual = FindTransform("Player");
            if (enemyVisual == null) enemyVisual = FindTransform("Enemy");
            if (cam == null) cam = Camera.main;

            controller = BattleController.CreateDefault(seed);
            var input = new KeyboardInputProvider();

            var driver = gameObject.AddComponent<SimulationDriver>();
            driver.Init(controller, input, BattleReplay.Core.SimulationMode.Record);
        }

        void LateUpdate()
        {
            if (controller == null) return;
            SyncVisual(playerVisual, controller.Player);
            SyncVisual(enemyVisual, controller.Enemy);
            FollowCamera();
        }

        private static void SyncVisual(Transform visual, BattleUnit unit)
        {
            if (visual == null || unit == null) return;
            visual.position = unit.Position + Vector3.up * 1f;
            visual.rotation = Quaternion.Euler(0f, unit.Yaw, 0f);
        }

        private void FollowCamera()
        {
            if (cam == null || playerVisual == null || enemyVisual == null) return;
            Vector3 mid = (playerVisual.position + enemyVisual.position) * 0.5f;
            cam.transform.position = mid + new Vector3(0f, 12f, -9f);
            cam.transform.LookAt(mid);
        }

        private static Transform FindTransform(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }
    }
}
