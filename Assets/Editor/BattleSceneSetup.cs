using BattleReplay.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BattleReplay.Editor
{
    /// <summary>一键搭建战斗沙盘场景：新建场景（含相机+灯光）+ 挂 BattleBootstrap，保存到 BattleSandbox.unity。</summary>
    public static class BattleSceneSetup
    {
        [MenuItem("BattleReplay/搭建战斗场景")]
        public static void Setup()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var go = new GameObject("Battle");
            go.AddComponent<BattleBootstrap>();
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/BattleSandbox.unity");
            Debug.Log("已搭建战斗场景并保存到 Assets/Scenes/BattleSandbox.unity");
        }
    }
}
