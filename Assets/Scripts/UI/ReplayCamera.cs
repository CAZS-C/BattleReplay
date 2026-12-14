using UnityEngine;

namespace BattleReplay.UI
{
    /// <summary>
    /// 回放/游玩通用自由相机：围绕焦点（中点或指定角色）做轨道旋转 + 滚轮缩放。
    /// 由 BattleManager 在 LateUpdate 末尾调用 Tick()，保证使用本帧同步后的表现位置。
    /// </summary>
    public class ReplayCamera : MonoBehaviour
    {
        [SerializeField] private float yaw = 0f;
        [SerializeField] private float pitch = 50f;
        [SerializeField] private float distance = 15f;
        [SerializeField] private float minDistance = 4f;
        [SerializeField] private float maxDistance = 40f;
        [SerializeField] private float rotateSpeed = 4f;
        [SerializeField] private float zoomSpeed = 30f;

        private Camera cam;
        private Transform focusTarget;
        private Vector3 midpoint;

        public void Init(Camera camera)
        {
            cam = camera;
            if (cam != null)
            {
                cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
        }

        /// <summary>设置轨道焦点；传 null 则围绕中点。</summary>
        public void SetFocus(Transform target) => focusTarget = target;

        /// <summary>更新中点（玩家/敌人表现位置的中点）。</summary>
        public void SetMidpoint(Vector3 mid) => midpoint = mid;

        /// <summary>重置到默认俯视角/距离。</summary>
        public void ResetView()
        {
            yaw = 0f;
            pitch = 50f;
            distance = 15f;
        }

        /// <summary>由 BattleManager 每帧末尾调用。</summary>
        public void Tick()
        {
            if (cam == null) return;

            Vector3 focus = focusTarget != null ? focusTarget.position : midpoint;

            // 右键拖动旋转（俯仰限制在 5°~85°，避免翻转）
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * rotateSpeed;
                pitch -= Input.GetAxis("Mouse Y") * rotateSpeed;
                pitch = Mathf.Clamp(pitch, 5f, 85f);
            }

            // 滚轮缩放
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.0001f)
            {
                distance = Mathf.Clamp(distance - scroll * zoomSpeed, minDistance, maxDistance);
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desired = focus + rot * new Vector3(0f, 0f, -distance);

            cam.transform.position = desired;
            cam.transform.rotation = Quaternion.LookRotation(focus - desired, Vector3.up);
        }
    }
}
