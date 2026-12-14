using System;
using System.IO;
using BattleReplay.Core;
using BattleReplay.UI;
using UnityEngine;

namespace BattleReplay.Battle
{
    /// <summary>
    /// 战斗管理器：持有纯逻辑 BattleController，管理「自由游玩 / 录制 / 回放」三种会话。
    /// F1 录制（按 HUD 选定的 A/B/C 模式）、F2 停止并回放、F3 重播、Space 暂停、Tab 切视角。
    /// </summary>
    public class BattleManager : MonoBehaviour
    {
        [SerializeField] private ulong seed = 20261008UL;
        [SerializeField] private Transform playerVisual;   // 玩家表现对象（胶囊）
        [SerializeField] private Transform enemyVisual;    // 敌人表现对象（胶囊）
        [SerializeField] private Camera cam;
        [SerializeField] private RecordMode recordMode = RecordMode.B_CommandOnly;

        private const int DefaultAnchorInterval = 120;

        private BattleController controller;
        private SimulationDriver driver;
        private KeyboardInputProvider keyboard;
        private BattleRecorder recorder;
        private BattlePlayer player;
        private string lastReplayPath;

        private ReplayCamera replayCamera;
        private int focusIndex = -1;   // -1 中点 / 0 玩家 / 1 敌人

        public BattlePlayer Player => player;
        public BattleRecorder Recorder => recorder;
        public RecordMode RecordMode => recordMode;

        /// <summary>回放/录制倍速（HUD 调节）。</summary>
        public float Speed
        {
            get => driver != null ? driver.Speed : 1f;
            set { if (driver != null) driver.Speed = value; }
        }

        /// <summary>当前相机焦点名称。</summary>
        public string FocusName
        {
            get
            {
                switch (focusIndex)
                {
                    case 0: return "玩家";
                    case 1: return "敌人";
                    default: return "中点";
                }
            }
        }

        void Awake()
        {
            // 表现对象引用（未在 Inspector 拖拽时按名字兜底查找）
            if (playerVisual == null) playerVisual = FindTransform("Player");
            if (enemyVisual == null) enemyVisual = FindTransform("Enemy");
            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }

            // 自由相机（右键旋转 / 滚轮缩放 / 焦点切换）
            replayCamera = cam.GetComponent<ReplayCamera>();
            if (replayCamera == null) replayCamera = cam.gameObject.AddComponent<ReplayCamera>();
            replayCamera.Init(cam);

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
            if (Input.GetKeyDown(KeyCode.Tab)) CycleFocus();
        }

        void LateUpdate()
        {
            if (controller == null) return;
            SyncVisual(playerVisual, controller.Player);
            SyncVisual(enemyVisual, controller.Enemy);

            if (replayCamera != null && playerVisual != null && enemyVisual != null)
            {
                Vector3 mid = (playerVisual.position + enemyVisual.position) * 0.5f;
                replayCamera.SetMidpoint(mid);
                replayCamera.SetFocus(focusIndex == 0 ? playerVisual : focusIndex == 1 ? enemyVisual : null);
                replayCamera.Tick();
            }
        }

        /// <summary>HUD 调用：在 A/B/C 之间循环切换录制模式。</summary>
        public void CycleRecordMode()
        {
            recordMode = (RecordMode)(((int)recordMode + 1) % 3);
            Debug.Log($"[录制] 模式切换为 {recordMode}");
        }

        /// <summary>HUD/Tab 调用：切换相机焦点（中点 → 玩家 → 敌人 → 中点）。</summary>
        public void CycleFocus()
        {
            focusIndex = focusIndex >= 1 ? -1 : focusIndex + 1;
        }

        private void OnTickProcessed(uint tick, Command? cmd) => recorder?.OnTick(tick, cmd);

        /// <summary>自由游玩：固定步长推进，但不录制。</summary>
        private void StartFreePlay()
        {
            controller = BattleController.CreateDefault(seed);
            keyboard = new KeyboardInputProvider();
            recorder = null;
            player = null;
            driver.Init(controller, keyboard, BattleReplay.Core.SimulationMode.Record);
            ResetSessionState();
        }

        /// <summary>F1：从初始态重新开一局，并按当前录制模式开始录制。</summary>
        private void StartRecording()
        {
            controller = BattleController.CreateDefault(seed);
            keyboard = new KeyboardInputProvider();
            recorder = new BattleRecorder();
            recorder.Start(controller, seed, driver.FixedDt, recordMode, DefaultAnchorInterval);
            player = null;
            driver.Init(controller, keyboard, BattleReplay.Core.SimulationMode.Record);
            ResetSessionState();
            Debug.Log($"[录制] 开始录制（模式 {recordMode}），F2 停止并保存");
        }

        /// <summary>F2：停止录制、写盘，并自动加载回放。</summary>
        private void StopRecordingAndReplay()
        {
            if (recorder == null || !recorder.IsRecording) return;

            string dir = Path.Combine(Application.dataPath, "../Replays");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"replay_{DateTime.Now:yyyyMMdd_HHmmss}.replay");

            recorder.StopAndSave(path);
            Debug.Log($"[录制] 已保存 {path}（模式 {recorder.Mode}，{recorder.CommandCount} 命令，{recorder.FrameCount} 帧，{recorder.TotalTicks} tick）");

            string savedPath = path;
            recorder = null;
            lastReplayPath = savedPath;

            LoadReplay(savedPath);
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

            ReplayInputProvider input = null;
            IReplayFrameSource frameSource = null;
            if (data.Mode == RecordMode.A_SnapshotEveryFrame)
                frameSource = new ReplayFrameSource(controller, data);
            else
                input = new ReplayInputProvider(data.Commands);

            driver.Init(controller, input, BattleReplay.Core.SimulationMode.Replay, frameSource);
            driver.ReplayEndTick = data.TotalTicks;

            player = new BattlePlayer(controller, driver, input, frameSource, data);
            player.Seek(0);
            player.Play();
            ResetSessionState();

            Debug.Log($"[回放] 加载 {path}（模式 {data.Mode}，{data.TotalTicks} tick，{data.Commands.Count} 命令，{data.Frames.Count} 帧）");
        }

        /// <summary>切换会话时把倍速与视角复位。</summary>
        private void ResetSessionState()
        {
            focusIndex = -1;
            if (driver != null) driver.Speed = 1f;
        }

        private static void SyncVisual(Transform visual, BattleUnit unit)
        {
            if (visual == null || unit == null) return;
            visual.position = unit.Position + Vector3.up * 1f;
            visual.rotation = Quaternion.Euler(0f, unit.Yaw, 0f);
        }

        private static Transform FindTransform(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }
    }
}
