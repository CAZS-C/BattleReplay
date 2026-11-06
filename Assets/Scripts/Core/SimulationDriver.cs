using UnityEngine;

namespace BattleReplay.Core
{
    /// <summary>三态：普通游玩（Unity 默认）/ 录制（固定步长）/ 回放（固定步长）。</summary>
    public enum SimulationMode { Normal, Record, Replay }

    /// <summary>
    /// 三态仿真时钟：录制/回放共用固定步长自控时钟，普通游玩交给 Unity 默认逐帧。
    /// 每帧把「真实经过时间 × 倍速」累积，按 fixedDt 逐段推进，每步先取命令再推进一步仿真。
    /// 界面上的虚拟时间只是仿真时间的镜像。
    /// </summary>
    public class SimulationDriver : MonoBehaviour
    {
        [SerializeField] private float fixedDt = 0.02f;
        [SerializeField] private float speed = 1f;
        [SerializeField] private SimulationMode mode = SimulationMode.Normal;

        private IBattleSource battleSource;
        private IInputProvider inputProvider;
        private float accumulator;

        public uint CurrentTick { get; private set; }
        public float FixedDt => fixedDt;
        public float Speed { get => speed; set => speed = value; }
        public SimulationMode Mode { get => mode; set => mode = value; }

        public void Init(IBattleSource battle, IInputProvider input, SimulationMode simMode = SimulationMode.Normal)
        {
            battleSource = battle;
            inputProvider = input;
            mode = simMode;
            accumulator = 0f;
            CurrentTick = 0;
        }

        void Update()
        {
            if (mode == SimulationMode.Normal) return; // 普通游玩交给 Unity 默认帧循环

            accumulator += Time.deltaTime * speed;
            while (accumulator >= fixedDt)
            {
                Command? cmd = inputProvider != null ? inputProvider.PollCommand() : (Command?)null;
                if (battleSource != null) battleSource.ManualTick(fixedDt, cmd);
                accumulator -= fixedDt;
                CurrentTick++;
            }
        }
    }
}
