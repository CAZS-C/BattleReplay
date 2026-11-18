using System;
using UnityEngine;

namespace BattleReplay.Core
{
    /// <summary>三态：普通游玩（Unity 默认）/ 录制（固定步长）/ 回放（固定步长）。</summary>
    public enum SimulationMode { Normal, Record, Replay }

    /// <summary>
    /// 三态仿真时钟：录制/回放共用固定步长自控时钟。
    /// 回放有两条路径：命令路径（B/C：PollCommand + ManualTick）与帧路径（A：直接恢复快照）。
    /// </summary>
    public class SimulationDriver : MonoBehaviour
    {
        [SerializeField] private float fixedDt = 0.02f;
        [SerializeField] private float speed = 1f;
        [SerializeField] private SimulationMode mode = SimulationMode.Normal;

        private IBattleSource battleSource;
        private IInputProvider inputProvider;
        private IReplayFrameSource frameSource;
        private float accumulator;

        public uint CurrentTick { get; private set; }
        public float FixedDt => fixedDt;
        public float Speed { get => speed; set => speed = value; }
        public SimulationMode Mode { get => mode; set => mode = value; }
        public bool IsPaused { get; set; }

        /// <summary>回放结束 tick（仅 Replay 模式生效），到达后自动暂停。</summary>
        public uint ReplayEndTick { get; set; } = uint.MaxValue;

        /// <summary>每完成一个仿真 tick 回调（供录制器订阅）。</summary>
        public event Action<uint, Command?> TickProcessed;

        public void Init(IBattleSource battle, IInputProvider input, SimulationMode simMode = SimulationMode.Normal, IReplayFrameSource frame = null)
        {
            battleSource = battle;
            inputProvider = input;
            frameSource = frame;
            mode = simMode;
            accumulator = 0f;
            CurrentTick = 0;
            IsPaused = false;
            ReplayEndTick = uint.MaxValue;
        }

        /// <summary>重置仿真时钟（回放跳转用）。</summary>
        public void ResetClock(uint tick)
        {
            CurrentTick = tick;
            accumulator = 0f;
        }

        public void StepOnce()
        {
            // A 方案：先推进再取帧，避免 Seek 后重复显示当前帧
            if (frameSource != null)
            {
                CurrentTick++;
                frameSource.ApplyFrame(CurrentTick);
                TickProcessed?.Invoke(CurrentTick, null);
                return;
            }

            if (battleSource == null) return;
            Command? cmd = inputProvider != null ? inputProvider.PollCommand(CurrentTick) : (Command?)null;
            battleSource.ManualTick(fixedDt, cmd);
            TickProcessed?.Invoke(CurrentTick, cmd);
            CurrentTick++;
        }

        /// <summary>从当前 tick 快进到目标 tick（B/C 的 seek 用）。</summary>
        public void FastForwardTo(uint targetTick)
        {
            while (CurrentTick < targetTick) StepOnce();
        }

        void Update()
        {
            if (mode == SimulationMode.Normal || IsPaused) return;

            accumulator += Time.deltaTime * speed;
            while (accumulator >= fixedDt)
            {
                if (mode == SimulationMode.Replay && CurrentTick >= ReplayEndTick)
                {
                    IsPaused = true;
                    accumulator = 0f;
                    break;
                }
                StepOnce();
                accumulator -= fixedDt;
            }
        }
    }
}
