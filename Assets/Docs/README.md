# PuzzleApple 项目文档

**V5 是唯一正式开发版本。** Unity 编辑和构建都从 `Assets/Scenes/V5/ChapterI.unity` 进入。Chapter I 的连通房间可在同一场景直接编辑。白色阶梯通往独立场景 Playground，穿过画框进入 Chapter II 教学方盒，教学期间异步预读展廊及两间侧室，当前小展出在玩家穿过充能门、登上星空平台时显示 TBC。继续游戏计划时，先看[当前进度与验收边界](V5.md#进度与验收边界)。

如果拉取章节改名时 Unity 正开着原来的场景，先另存需要保留的本地编辑，再从 Project 窗口重新打开 `ChapterI.unity`。`Passage journey` 下应能看到 `Chapter I - Connected rooms`，这是第一章悬停识词和收集依赖的房间布局。

| 要做的事 | 阅读入口 |
| --- | --- |
| 开发、修复或验收玩法 | [V5 主档](V5.md) |
| 继续句子系统重构 | [现有结构](V5.md#句子系统结构) · [六步计划](C2C/句子系统架构.md#对当前实现的修改建议分步) · [已确认的行为与边界](C2C/句子系统架构-QA.md) |
| 核对正式句号或命令范围 | [句号生效设计](V5.md#句号生效设计) · [进度锁与薄膜门](C2C/生效范围-进度锁与薄膜门.md) |
| 用户要求看最新清单 | [协作清单](Collaboration/清单.md)，从顶部最新版本定位条目 |
| 修改开发工作台 | [工作台说明](Workbench/README.md)，平台改动另开会话 |
| 继续 Blender 人体模型工作 | [模型交接](TMP/TMP-Blender维特鲁威人交接.md) |

**归档默认不读。** 历史文档、旧设计工具和验收记录位于 `Assets/Docs/Archive/`。V1–V4 工程资产及一次性导入工具位于 Unity 导入范围外的 `Archive/Unity/Assets/`。仅在用户明确要求参考相应版本或轮次时查阅。
