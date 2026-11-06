using System.Collections.Generic;
using BattleReplay.Core;
using UnityEngine;

namespace BattleReplay.Battle
{
    /// <summary>
    /// 场景引导：运行时搭建最小 1v1 战斗场景（地面 + 玩家/敌人胶囊 + 相机），
    /// 创建 BattleController + 键盘输入 + 仿真时钟，并在 LateUpdate 做逻辑→表现同步。
    /// 步骤 1 用；后续替换为真实场景/资源。
    /// </summary>
    public class BattleBootstrap : MonoBehaviour
    {
        [SerializeField] private ulong seed = 20261008UL;

        private BattleController controller;

        private class Visual
        {
            public BattleUnit unit;
            public Transform transform;
        }
        private readonly List<Visual> visuals = new List<Visual>();

        private Camera cam;

        void Awake()
        {
            // 纯逻辑层
            controller = BattleController.CreateDefault(seed);
            var input = new KeyboardInputProvider();

            // 仿真时钟（步骤 1 用固定步长推进；录制器在步骤 2 接入）
            var driver = gameObject.AddComponent<SimulationDriver>();
            driver.Init(controller, input, BattleReplay.Core.SimulationMode.Record);

            // 表现层
            BuildGround();
            BuildUnitVisual(controller.Player, new Color(0.2f, 0.5f, 1f));
            BuildUnitVisual(controller.Enemy, new Color(1f, 0.3f, 0.3f));
            EnsureCamera();
        }

        void LateUpdate()
        {
            // 逻辑 → 表现同步（纯位置直接赋，CharacterController 仅作胶囊碰撞体占位）
            foreach (var v in visuals)
            {
                v.transform.position = v.unit.Position + Vector3.up * 1f;
                v.transform.rotation = Quaternion.Euler(0f, v.unit.Yaw, 0f);
            }
            FollowCamera();
        }

        private void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(4f, 1f, 4f);
        }

        private void BuildUnitVisual(BattleUnit unit, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = unit.IsPlayer ? "Player" : "Enemy";
            go.AddComponent<CharacterController>();
            SetColor(go, color);
            visuals.Add(new Visual { unit = unit, transform = go.transform });
        }

        private void EnsureCamera()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
        }

        private void FollowCamera()
        {
            if (cam == null || visuals.Count < 2) return;
            Vector3 mid = (visuals[0].transform.position + visuals[1].transform.position) * 0.5f;
            cam.transform.position = mid + new Vector3(0f, 12f, -9f);
            cam.transform.LookAt(mid);
        }

        private static void SetColor(GameObject go, Color color)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) return;
            var m = new Material(s);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            r.sharedMaterial = m;
        }
    }
}
