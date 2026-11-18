using BattleReplay.Battle;
using BattleReplay.Core;
using UnityEngine;

namespace BattleReplay.UI
{
    /// <summary>
    /// IMGUI 回放 HUD：录制状态 / 时间轴 / 播放暂停 / 录制模式切换（A/B/C）。
    /// 步骤 5 体验功能时再换 uGUI。
    /// </summary>
    public class ReplayHud : MonoBehaviour
    {
        public BattleManager Manager;

        void OnGUI()
        {
            if (Manager == null) return;

            GUILayout.BeginArea(new Rect(10f, 10f, 520f, 170f), GUI.skin.box);

            if (Manager.Recorder != null && Manager.Recorder.IsRecording)
            {
                GUILayout.Label($"● 录制中 [{ModeLabel(Manager.RecordMode)}]   tick {Manager.Recorder.TotalTicks}");
            }
            else if (Manager.Player != null)
            {
                var p = Manager.Player;
                GUILayout.Label($"回放 [{ModeLabel(p.Mode)}]   {p.CurrentTick} / {p.TotalTicks} tick");

                float t = p.TotalTicks > 0 ? (float)p.CurrentTick / p.TotalTicks : 0f;
                float nt = GUILayout.HorizontalSlider(t, 0f, 1f);
                if (Mathf.Abs(nt - t) > 1e-4f)
                {
                    p.Seek((uint)Mathf.Round(nt * p.TotalTicks));
                }

                if (GUILayout.Button(p.IsPaused ? "继续 (Space)" : "暂停 (Space)"))
                {
                    p.TogglePause();
                }
            }
            else
            {
                if (GUILayout.Button($"录制模式：{ModeLabel(Manager.RecordMode)}（点击切换）"))
                {
                    Manager.CycleRecordMode();
                }
            }

            GUILayout.Label("F1 开始录制   F2 停止并回放   F3 重播   Space 暂停");
            GUILayout.EndArea();
        }

        private static string ModeLabel(RecordMode m)
        {
            switch (m)
            {
                case RecordMode.A_SnapshotEveryFrame: return "A 全帧快照";
                case RecordMode.C_Hybrid: return "C 命令+锚点";
                default: return "B 纯命令";
            }
        }
    }
}
