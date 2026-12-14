# BattleReplay

> 基于 Unity 的命令模式战斗回放系统 —— 本科毕业设计

## 项目简介

在 Unity 中实现一套「录制战斗操作 → 存档为 `.replay` → 加载回放」的战斗回放系统，并通过实验对比三种录制方案的**存储开销**、**回放精度**与**跳转成本**。

- 引擎：Unity 2022.3.62f2c1（URP 14.0.12）
- 语言：C#
- 核心：命令模式 + 确定性仿真 + 自控固定步长时钟（50Hz）
- 战斗载体：1v1 最小运动学战斗场景（CharacterController + 普攻/技能 + 距离判定）

## 核心架构

回放系统与战斗系统解耦，中间隔两个接口：

```csharp
public interface IInputProvider {
    Command? PollCommand(uint tick);   // 录制 = 键盘；回放 = .replay
}

public interface IBattleSource {
    void ManualTick(float fixedDt, Command? cmd);
    void CaptureSnapshot(BinaryWriter w);
    void RestoreSnapshot(BinaryReader r);
    ulong GetStateHash();
}
```

- `BattleController` 实现 `IBattleSource`，战斗逻辑为纯 C#（位置 / 血量 / 冷却 / RNG）。
- `SimulationDriver` 提供三态时钟：普通游玩 / 录制 / 回放，固定步长 0.02s。
- `Xorshift64` 是唯一随机源，其 `ulong` 状态可写入锚点。
- 快照白名单：`position / yaw / health(int) / skillCooldown / animState`。

## 三种录制方案

| | A 全帧快照 | B 纯命令 | C 命令 + 锚点 |
|---|---|---|---|
| 录制内容 | 每 tick 全量快照 | 命令 + 种子 | 命令 + 每 N tick 锚点 |
| 回放方式 | 直接恢复快照（不跑逻辑） | 从 0 重放命令 | 恢复锚点 + 快进 |
| 跳转复杂度 | **O(1)** | **O(T)** | **O(N)** |
| 存储 | 最大 | 最小 | 中 |
| 依赖确定性 | 否 | 是 | 是 |

### 实测数据（3000 tick / 60 秒，1v1）

| 方案 | 文件大小 | 命令数 | 帧/锚点 | 精度 | 重建 tick (25/50/100%) |
|---|---|---|---|---|---|
| A 全帧快照 | 312,324 B | 0 | 3001 | 无分叉 | 0 / 0 / 0 |
| B 纯命令 | 790 B | 95 | 0 | 无分叉 | 750 / 1500 / 3000 |
| C 命令+锚点 | 3,494 B | 95 | 26 | 无分叉 | 30 / 60 / 0 |

### C 方案锚点间隔权衡

| N | 文件大小 | 锚点数 | 最坏重建 tick |
|---|---|---|---|
| 30 | 11,293 B | 101 | 29 |
| 60 | 6,093 B | 51 | 59 |
| **120** | **3,494 B** | **26** | **119** |
| 300 | 1,934 B | 11 | 299 |
| 600 | 1,414 B | 6 | 599 |

结论：**N=120（2.4 秒）** 在存储与跳转成本之间取得平衡。

## 当前进度

- [x] **里程碑 1**：确定性仿真地基（固定步长 / xorshift64 / 距离判定 / 整数结算）
- [x] **里程碑 2**：B 方案录制 + 回放闭环（`.replay` 读写 / 暂停 / 时间轴）
- [x] **里程碑 3**：A / C 方案 + 三方案对比实验
- [x] 三方案往返测试：600 tick 逐 tick 哈希全部一致
- [x] 体验功能：倍速 / 自由相机 / 切角色
- [ ] 可选：导出片段 / GameEvent 规则打分
- [ ] 对照组：3D Game Kit（Built-in，独立项目）

## 操作说明

| 按键 | 功能 |
|---|---|
| WASD | 移动 |
| J | 普攻 |
| K | 技能 |
| F1 | 开始录制（按 HUD 选定的 A/B/C 模式） |
| F2 | 停止录制并自动回放 |
| F3 | 重播最近一次 |
| Space | 暂停 / 继续 |
| Tab | 切换视角（中点 → 玩家 → 敌人） |
| 右键拖动 | 旋转相机 |
| 滚轮 | 缩放 |

HUD 左上角可切换录制模式、调节倍速（0.5x / 1x / 2x / 4x）、切换视角、拖动时间轴、暂停播放。

## 目录结构

```
Assets/
├─ Scripts/
│  ├─ Core/     Command / UnitSnapshot / IInputProvider / IBattleSource / Xorshift64
│  │            SimulationDriver / BattleRecorder / ReplayFile / ReplayInputProvider
│  │            BattlePlayer / ReplayFrameSource / RecordMode
│  ├─ Battle/   BattleUnit / EnemyAI / BattleController / KeyboardInputProvider / BattleManager
│  └─ UI/       ReplayHud（IMGUI 时间轴）
├─ Editor/      DeterminismTest / ReplayRoundTripTest / ThreeSchemeExperiment / BattleSceneSetup
├─ Scenes/      BattleSandbox.unity
└─ Plan/        毕业设计方案总结.md / 实现方案.md
```

## 运行方式

1. 用 Unity 2022.3 打开本项目；
2. 打开 `Assets/Scenes/BattleSandbox.unity`，点 Play；
3. 试玩：WASD 移动，J 普攻，K 技能；
4. 录制：F1 → 打一会儿 → F2（自动回放）；
5. 测试菜单：
   - `BattleReplay/运行三方案往返测试`
   - `BattleReplay/运行三方案对比实验`
   - `BattleReplay/运行确定性验证`

> 实验 CSV 输出到 `Replays/experiments/`（该目录已加入 `.gitignore`）。

## 文档

- `Assets/Plan/毕业设计方案总结.md`：课题、技术选型、论文结构
- `Assets/Plan/实现方案.md`：类/接口级实现方案

## 说明

本项目为本科毕业设计作品，核心回放系统与战斗场景均为自主实现（仅使用 Unity 官方引擎与 MCP 编辑器辅助工具）。
