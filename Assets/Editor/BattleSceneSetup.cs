using BattleReplay.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BattleReplay.Editor
{
    /// <summary>
    /// 一键搭建战斗沙盘场景：创建真实场景对象（Ground/Player/Enemy + 相机/灯光 + BattleManager），
    /// 保存到 BattleSandbox.unity。对象在编辑态即可见、可调，符合标准 Unity 工作流。
    /// </summary>
    public static class BattleSceneSetup
    {
        [MenuItem("BattleReplay/搭建战斗场景")]
        public static void Setup()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // 地面
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(4f, 1f, 4f);

            // 玩家（胶囊 + CharacterController）
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.transform.position = new Vector3(0f, 1f, 0f);
            player.AddComponent<CharacterController>();
            SetColor(player, new Color(0.2f, 0.5f, 1f), "PlayerMat");

            // 敌人（胶囊 + CharacterController）
            var enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            enemy.name = "Enemy";
            enemy.transform.position = new Vector3(3f, 1f, 0f);
            enemy.AddComponent<CharacterController>();
            SetColor(enemy, new Color(1f, 0.3f, 0.3f), "EnemyMat");

            // 战斗管理器（回填表现对象引用，便于在 Inspector 里查看/修改）
            var mgr = new GameObject("BattleManager");
            var bm = mgr.AddComponent<BattleManager>();
            var so = new SerializedObject(bm);
            so.FindProperty("playerVisual").objectReferenceValue = player.transform;
            so.FindProperty("enemyVisual").objectReferenceValue = enemy.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, "Assets/Scenes/BattleSandbox.unity");
            Debug.Log("已搭建战斗场景并保存到 Assets/Scenes/BattleSandbox.unity");
        }

        /// <summary>给渲染器设置颜色（URP Lit 的 _BaseColor），材质存为 Assets/Materials/ 下的资产。</summary>
        private static void SetColor(GameObject go, Color color, string matName)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) return;

            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");

            string path = $"Assets/Materials/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(s);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            r.sharedMaterial = mat;
        }
    }
}
