using System;
using System.IO;
using BattleReplay.Core;
using BattleReplay.UI;
using UnityEngine;

namespace BattleReplay.Battle
{
    /// <summary>
    /// 战斗管理器：持有纯逻辑 BattleController，管理「自由游玩 / 录制 / 回放」三种会话，
    /// 绑定场景表现对象并在 LateUpdate 同步。
    /// 快捷键：F1 开始录制、F2 停止并回放、F3 重播、Space 暂停。
    /// </summary>
    public class BattleManager : MonoBehaviour
    {
        [SerializeField] private ulong seed = 20261008UL;
        [SerializeField] private Transform playerVisual;   // 玩家表现对象（胶囊）
        [SerializeField] private Transform enemyVisual;    // 敌人表现对象（胶囊）
        [SerializeField] private Camera cam;

        private BattleController controller;
        private SimulationDriver driver;
        private KeyboardInputProvider keyboard;
        private BattleRecorder recorder;
        private BattlePlayer player;
        private ReplayInputProvider replayInput;
        private string lastReplayPath;

        public BattlePlayer Player => player;
        public BattleRecorder Recorder => recorder;

        void Awake()
        {
            // 表现对象引用（未在 Inspector 拖拽时按名字兜底查找）
            if (playerVisual == null) playerVisual = FindTransform("Player");
            if (enemyVisual == null) enemyVisual = FindTransform("Enemy");
            if (cam == null) cam = Camera.main;

            driver = GetComponent<SimulationDriver>();
            if (driver == null) driver = gameObject.AddComponent<SimulationDriver>();
            driver.TickProcessed += OnTickProcessed;

            StartFreePlay();

            var hud = gameObject.AddComponent<ReplayHud>();
            hud.Manager = this;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) StartRecording();
            if (Input.GetKeyDown(KeyCode.F2)) StopRecordingAndReplay();
            if (Input.GetKeyDown(KeyCode.F3)) ReloadLastReplay();
            if (Input.GetKeyDown(KeyCode.Space) && player != null) player.TogglePause();
        }

        void LateUpdate()
        {
            if (controller == null) return;
            SyncVisual(playerVisual, controller.Player);
            SyncVisual(enemyVisual, controller.Enemy);
            FollowCamera();
        }

        private void OnTickProcessed(uint tick, Command? cmd) => recorder?.OnTick(tick, cmd);

        /// <summary>自由游玩：固定步长推进，但不录制。</summary>
        private void StartFreePlay()
        {
            controller = BattleController.CreateDefault(seed);
            keyboard = new KeyboardInputProvider();
            recorder = null;
            player = null;
            replayInput = null;
            driver.Init(controller, keyboard, BattleReplay.Core.SimulationMode.Record);
        }

        /// <summary>F1：从初始态重新开一局并开始录制。</summary>
        private void StartRecording()
        {
            controller = BattleController.CreateDefault(seed);
            keyboard = new KeyboardInputProvider();
            recorder = new BattleRecorder();
            recorder.Start(controller, seed, driver.FixedDt);
            player = null;
            replayInput = null;
            driver.Init(controller, keyboard, BattleReplay.Core.SimulationMode.Record);
            Debug.Log("[录制] 开始录制，F2 停止并保存");
        }

        /// <summary>F2：停止录制、写盘，并自动加载回放。</summary>
        private void StopRecordingAndReplay()
        {
            if (recorder == null || !recorder.IsRecording) return;

            string dir = Path.Combine(Application.dataPath, "../Replays");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"replay_{DateTime.Now:yyyyMMdd_HHmmss}.replay");

            recorder.StopAndSave(path);
            Debug.Log($"[录制] 已保存 {path}（{recorder.CommandCount} 条命令，{recorder.TotalTicks} tick）");
            recorder = null;
            lastReplayPath = path;

            LoadReplay(path);
        }

        /// <summary>F3：重新加载最近一次回放。</summary>
        private void ReloadLastReplay()
        {
            if (string.IsNullOrEmpty(lastReplayPath) || !File.Exists(lastReplayPath))
            {
                Debug.LogWarning("[回放] 还没有可重播的文件，请先 F1 录制、F2 停止。");
                return;
            }
            LoadReplay(lastReplayPath);
        }

        private void LoadReplay(string path)
        {
            ReplayData data = ReplayFile.Load(path);

            controller = BattleController.CreateDefault(data.Seed);
            replayInput = new ReplayInputProvider(data.Commands);
            driver.Init(controller, replayInput, BattleReplay.Core.SimulationMode.Replay);
            driver.ReplayEndTick = data.TotalTicks;

            player = new BattlePlayer(controller, driver, replayInput, data);
            player.Seek(0);
            player.Play();

            Debug.Log($"[回放] 加载 {path}（{data.TotalTicks} tick，{data.Commands.Count} 条命令）");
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
