# 蟹化进化 2 · Unity 试玩工程

**版本 1.0.5 · Unity 2022.3.22f1 · Windows 单人试玩**

玩家以软体幼体进入由捕食者和猎物共同活动的生态区，靠进食与战斗获得进化机会。前三分钟聚焦潮线分支、路线试炼和搁浅鱼群的后果；第五分钟进入 Boss 战。本工程是作品集中的玩法验证版本，尚未达到公测所需的内容与测试量。

## 开始试玩

**直接运行：** 下载 [Windows 试玩包](https://github.com/shengjie2022/everything-is-crab/releases/download/v1.0.5-demo/CrabEvolution2-Windows-1.0.5.zip)，完整解压后运行 `CrabEvolution2.exe`。

**在 Unity 中运行：** 使用 Unity Hub 打开本目录，在编辑器中打开 `Assets/Scenes/CrabEvolution.unity`，点击 Play。推荐使用工程记录的 2022.3.22f1 版本。

| 操作 | 按键 |
| --- | --- |
| 移动 / 瞄准 | WASD / 鼠标 |
| 攻击 | J 或鼠标左键 |
| 冲刺 | Shift 或鼠标右键 |
| 使用当前流派技 | Q（解锁后） |
| 切换已解锁流派技 | E |
| 查看谱系 / 暂停 | Tab / Esc |

靠近食物会自动进食；经验满时从三张进化牌中选一张。肉块能回血，同时提高气味并吸引掠食者；果实能降低气味。

## 这一版的关键决策

1. **约第 22 秒：潮鳍或礁钳。** 两条水域适应路线互斥。潮鳍适合进入深水，礁钳擅长浅水钳击和牵回猎物。
2. **选完后：亲手完成路线试炼。** 潮鳍需要追入深水捕获标记鱼；礁钳需要在浅水牵回标记鱼两次。40 秒内完成可获得 24 经验和 2 点变异物质。
3. **第 65 秒：搁浅鱼群。** 玩家若仍在海岸，可选择吞食，立即获得经验与变异物质，但气味上升并引来电鳐；也可放生，换取回血、气味下降和稍后返回海岸的回报。身处其他生态区时触发当地事件。
4. **第 300 秒：潮汐巨兽。** 击败巨兽，或再存活 75 秒，即可通关。巨兽的潮息与突进会提前给出范围提示。

![潮线试炼](Docs/coast-trial-1.0.3.png)

## 系统范围

| 系统 | 当前实现 |
| --- | --- |
| 生态 | 四片生态区、12 种具名普通生物；采食、食腐、追猎与逃离行为 |
| 进化 | 46 个节点（含初始形态）、三选一、前置条件、变异物质重掷、食性亲和影响候选权重 |
| 构筑 | 毒蚀、反伤、流血、墨雾、吞噬五种战斗方向，均有对应的主动技能 |
| 表现 | 随进化变化的角色轮廓、程序生成的场景与角色图像、五帧动作和基础合成音效 |
| 流程 | 潮线互斥分支与试炼、生态事件、Boss 战、结算与运行记录 |

![搁浅鱼群的选择](Docs/coast-decision-1.0.3.png)

1.0.4 为角色和敌人的程序绘制贴图增加画布留白，再按实际可见范围裁切，保留四像素透明边距；动画帧仍以原来的身体中心为轴。修订后的[角色图集](Docs/sprite-edge-preview-1.0.4.png)、[动作对照](Docs/sprite-edge-motion-1.0.4.png)和[游戏场景](Docs/sprite-edge-world-1.0.4.png)可供检查。

1.0.5 将全部游戏界面改为 Unity uGUI 的 2D Canvas：文本、图片、按钮与谱系页裁切均由 Canvas 组件绘制，按钮通过 EventSystem 响应。游戏场景继续由正交相机和 SpriteRenderer 绘制；工程的默认编辑模式设为 2D。现有场景在 Play 时创建 Canvas，执行 `Tools → Crab Evolution → Refresh Scene` 会把相机、Canvas 和 EventSystem 写入场景层级。[标题](Docs/canvas-title-1.0.5.png)、[局内](Docs/canvas-world-1.0.5.png)、[潮线选择](Docs/canvas-coast-1.0.5.png)、[生态抉择](Docs/canvas-decision-1.0.5.png)与[谱系页](Docs/canvas-tree-1.0.5.png)均有实机截图。

## 工程入口与构建

- 场景：`Assets/Scenes/CrabEvolution.unity`
- 主循环与交互：`Assets/Scripts/CrabGame.cs`
- 生态、进化与数值数据：`Assets/Scripts/CrabData.cs`
- 编辑器构建入口：`Assets/Editor/CrabBuilder.cs`，菜单 `Tools → Crab Evolution → Build Windows Demo`
- 设计与验收：[《前三分钟决策闭环》](<Docs/《蟹化进化2》前三分钟决策闭环 v2.2.md>)；其他迭代记录见 [`Docs/`](Docs/)

本地 `Builds/` 不纳入 Git。发布页的 Windows 包使用已验证的 Unity Player，并替换为 1.0.5 源码编译的游戏程序集；制作该包时，本机的 Unity 批处理授权不可用。有正常编辑器授权的机器可以从上述菜单完整重新构建。

## 验证状态与已知限制

自动检查覆盖路线试炼、深浅水行为、搁浅鱼群的两种后果、精准招架、各动作帧透明边界，以及 Canvas 初始化、开始按钮和谱系页；关键画面做过截图检查。它们不能代替真人完整通关、手感评估、难度曲线和不同配置的兼容性测试。

当前图像与音频为试玩素材，仍需专业美术与声音打磨。早期 JavaScript 原型中的昼夜、挑战、图鉴、成就和沙盒系统尚未迁入 Unity。界面与玩法方向参考《Everything is Crab》，图形与逻辑由本工程独立实现，未使用参考游戏素材。
