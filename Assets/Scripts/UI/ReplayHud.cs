using BattleReplay.Battle;
using UnityEngine;

namespace BattleReplay.UI
{
    /// <summary>
    /// IMGUI 回放 HUD：显示录制状态 / 时间轴 / 播放暂停。
    /// 步骤 2 先用 IMGUI 快速跑通闭环，步骤 5 体验功能时再换 uGUI。
    /// </summary>
    public class ReplayHud : MonoBehaviour
    {
        public BattleManager Manager;

        void OnGUI()
        {
            if (Manager == null) return;

            GUILayout.BeginArea(new Rect(10f, 10f, 480f, 150f), GUI.skin.box);

            if (Manager.Recorder != null && Manager.Recorder.IsRecording)
            {
                GUILayout.Label($"● 录制中   tick {Manager.Recorder.TotalTicks}");
            }
            else if (Manager.Player != null)
            {
                var p = Manager.Player;
                GUILayout.Label($"回放   {p.CurrentTick} / {p.TotalTicks} tick");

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
                GUILayout.Label("自由游玩（未录制）");
            }

            GUILayout.Label("F1 开始录制   F2 停止并回放   F3 重播   Space 暂停");
            GUILayout.EndArea();
        }
    }
}
