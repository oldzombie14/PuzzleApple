# 小展出组句排查

展出范围从 Chapter I 的闭盒开局到 Chapter II 穿过充能门、登上星空平台。以下使用玩家词汇，`no move` 指否定符号加 `move`。

## 按展出规则复查

| 地点 | 触发条件 | 当前表现 | 说明 |
| --- | --- | --- | --- |
| Playground | 白色阶梯到达，放一盏高灯，回程门仍贴地 | 初始可动灯为零。此前把灯放到离地 3.58 米处，地面只升了 5 毫米就碰到门框。现在两条升地句都按可升净距离判定，门挡住时句子留在草稿。 | 门底初始离地 2 厘米。先用 `door move` 把门移高，地面才可能朝放置的灯或悬空门上升。地面仍会被途中的实体挡住。 |
| Chapter II 教学黑盒 | 关严门、熄掉原灯，把一个 `light` 拖到地面并等它亮起，再说 `light light` | 地面由 `ChapterLesson` 在进入时创建，可作为唯一光源使 `light light` 成立；回收后，等最后的地光完全淡灭，增亮句退回草稿。 | 放置光的地面组件向所属房间登记实时 `light` 属性。 |
| Chapter II 教学黑盒 | 原灯亮着，先说 `no move`，再说 `mirror light` | 冻结中镜像淡入，门的供能从 1 增到 2。拆掉镜像句，供能随镜像淡出回到 1。 | 镜像显隐按灯光时间更新，门扇运动仍遵循冻结规则。 |
| Chapter II 门外星空平台 | 平台未点亮，星群亮着，说 `light move` | 门开且能连到黑盒亮灯时，室内灯可移动，平台停在原位；只查星空区域时可移动目标为零。 | 星群照常上升，平台只有在自身发光时才会接受 `light move`。 |
| Chapter II 门外星空平台 | 门已关严，用 `light floor` 点亮平台。先说 `light move` 使它漂移，再说 `floor mirror light` | 展出版在登板时出现 TBC。关闭封页后，发光平台正在漂移时，上升句留在草稿。解除占用后需重新点击。 | 漂移和随星辰上升共用平台的位置输出。 |

对应实现见 [Playground 地面移动](../../Scripts/V5/Playground/WorldSentenceEffects.cs)、[灯化条件](../../Scripts/V5/IlluminationEffects.cs)、[教学黑盒镜像](../../Scripts/V5/ChapterLesson.cs) 和 [星空平台](../../Scripts/V5/StarLift.cs)。设计依据见 [V5 的灯化句式](../V5.md#灯化句式) 和 [Playground 与 Chapter II](../V5.md#playground-与-chapter-ii)。

## 仍待处理的情况

Playground 的升地一旦有足够空间且已开始，会同时抬高悬空的玩家。此前将门架高、把玩家固定在地面上方 2 米以排除重力，地面和玩家同步升高了 0.70 米。此次只改了动作开始所需的净空，悬空携带仍待处理。

## 一条待定的设计

教学黑盒关门、熄灯、清掉地面的光，只用 `light mirror` 点亮镜框。实测 `light move` 留在草稿，`mirror move` 成立。镜框已经具备可识别的 `light` 属性，本体也能沿墙移动。现有设计单独规定了镜子的移动，没有写明点亮镜框后是否也允许 `light move` 驱动它。见 [镜子性质登记](../../Scripts/V5/Effects/SentenceSceneBindings.cs)。

## 按房间核对的条件

Unity 运行时对下表列出的 13 个空间逐一查询 27 条合法句子的本地生效目标，并随开门、熄灯、点亮及跨区重复取样。另用 Play 用例检查具体物体的运动、反馈和命令完成。查询一个房间能否提供目标，与玩家在连通的几间房内实际说一句话，是两种不同的检查。

| 房间或路段 | 核对的主要条件和结果 |
| --- | --- |
| Chapter I 起始大方盒 | 区分闭盒与展开、开局词库与学会 `move` 后回访。地灯亮时可动，灭灯显路。初次显路前，隔壁星群不会被本房的关灯命令提前熄掉。 |
| 第一段通道、Room 1.5 暗房、移动星芒直通道 | 分别查询三处。覆盖把手门关闭与打开、暗房球灯亮灭、出口首次显现前后。星芒在可见的渐入和渐出阶段仍可识别，门完全关严后两侧隔离。 |
| 运动教学房、外侧轨道、车库、通往飘灯房的通道 | 分别查询四处。覆盖亮球与暗球、手动开门暂时接管铰链、点亮轨道平台后 `light move` 接管、拆除照亮后平台失去该运动来源，以及进度门感应与关闭。 |
| 飘灯房 | 暗方块继续示范漂移；三种 `light move …` 定向命令跳过暗方块。点亮、拆句、重新点亮和全局冻结分别检查。聚灯供能、充能门失力以及碰撞重生用例通过。 |
| 白色阶梯 | 取样阶梯本地目标，测试实际离开 Chapter I、室外落地与跨章清空组句区。 |
| Playground | 七种合法定向句按灯、地面和固定门框分别检查；可执行的到位后结束，固定门框只给弱反馈。检查了新增灯继承运动、拆句、令发光地面驱动天空，以及地面上升时玩家是否站在地上。升地条件见上表，悬空携带见上节。 |
| Chapter II 教学黑盒 | 检查首次领镜像例句、回镜去 Playground 后再进入、灯／门／地面供能、复制原灯、开门，以及关门后失去室内目标。手动地光和冻结中的镜像见上表。 |
| Chapter II 星空平台 | 展出路径验证穿门、落到平台和封页。关闭展出开关后另测平台受光、运动互斥、错板重生、正确上升与展廊回程。 |

## 合法句子清单

当前词库有 8 个词。对 1 至 4 词的 4,680 种排列与正式规则资产做了比对，然后只用以下 27 条进入房间检查。

| 类别 | 句子 |
| --- | --- |
| 世界和物体开关（6） | `on world`、`off world`、`on light`、`off light`、`on door`、`off door` |
| 开关运动（2） | `on move`、`no move` |
| 持续移动（3） | `light move`、`door move`、`floor move` |
| 定向移动（7） | `light move light`、`light move door`、`light move floor`、`door move light`、`door move floor`、`floor move light`、`floor move door` |
| 灯化（5） | `light world`、`light door`、`light floor`、`light light`、`light mirror` |
| 镜像（4） | `mirror mirror`、`mirror move`、`mirror light`、`floor mirror light` |

**检查工具有一处遗漏。** [工作台的句子表](../Workbench/design.json) 没有列出 `mirror light`、`light mirror`、`floor mirror light`。[Playground 语法检查](../../Scripts/V5/Editor/PlaygroundChecks.cs) 已将三句纳入合法句子。

**验证边界。** 本次覆盖了全部合法句子的解析与房间目标查询，实际点句号及观察物体按上表的条件抽查。句号交互用例停在拒绝反馈断言。飘灯房的落地与地板碰撞、室外抽屉造灯、运动状态恢复、灯化表面及展出路线均有独立用例。

## itch 网页版

移除地洞后，按 WebGL / GLES3 重新编译了三个改动过的 shader。WorldSurface、ImpactFloor、FloorPortal 的默认变体合计 12 个顶点和片元阶段均通过。以下整包与浏览器记录来自封页前移前的构建。

- **当前工程无法完成 WebGL 构建。** Unity 对玩家笔记的 [PlayerNotes.fontsettings](../../Fonts/V5/PlayerNotes.fontsettings) 报出 `Need to include font data on WebGL`。[V5Interface](../../Prefabs/V5/UI/V5Interface.prefab) 引用了它，字体资产只有系统字体名称，字形数据为空。需要给笔记提供可嵌入且覆盖所需文字的字体，再构建正式包。
- 对 6 个启用场景的依赖共检查了 56 个材质资产，着色器引用均可解析。[World Surface](../../Shaders/V5/WorldSurfaceEffects.hlsl) 在 GLES3 上编译成功，有一条循环内使用梯度且编译器尝试展开的警告。
- 只在独立验证工程中临时替换笔记字体。Windows Chrome、WebGL 2、RTX 5070 Ti 实际绘制了开局、Chapter II 教学黑盒的镜面、博物馆入口和 TBC。在浏览器中直接调用乘板成功后的正式转场，Unity Play 中另行验证了完整乘板流程。截图中没有粉色材质，检查到的 52 次着色程序链接未见失败。
- 浏览器启动时，URP 的 `CoreCopy`、`StencilDitherMaskSeed`、`HDRDebugView` 三个隐藏着色器报告不受支持。无头 Chrome 的首次点击测试还记录过鼠标锁定的 `WrongDocumentError`，先激活游戏页再操作的验证顺利走到封页。手机、Safari 和 itch 实际嵌入页面仍待验证。
