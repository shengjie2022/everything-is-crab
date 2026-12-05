# 蟹化进化 2

一款从软体幼体开始的生态进化动作游戏。玩家在四片生态区捕食、躲避天敌、选择进化，并在第五分钟迎战潮汐巨兽。这是用于作品集展示的 **Unity 试玩版 1.0.5**，目前仍处于玩法验证阶段。

**平台：** Windows　 **引擎：** Unity 2022.3.22f1　 **模式：** 单人

[下载 Windows 试玩包](https://github.com/shengjie2022/everything-is-crab/releases/download/v1.0.5-demo/CrabEvolution2-Windows-1.0.5.zip) · [下载 Unity 工程包](https://github.com/shengjie2022/everything-is-crab/releases/download/v1.0.5-demo/CrabEvolution2-Unity-Project-1.0.5.zip) · [查看 1.0.5 版本页](https://github.com/shengjie2022/everything-is-crab/releases/tag/v1.0.5-demo)

![潮线分支后的试炼](CrabEvolutionUnity/Docs/coast-trial-1.0.3.png)

## 一局游戏

开局没有甲壳，也没有固定的进化路线。捕食所得的经验会带来三选一进化；吃下的猎物种类还会影响后续候选牌。肉能补充生命，但气味会扩大掠食者的索敌范围。

约第 22 秒，玩家必须在 **潮鳍** 与 **礁钳** 之间选择：前者擅长深水潜游，后者能在浅水牵制猎物。选择之后要完成对应的追猎或牵回试炼。第 65 秒的搁浅鱼群则要求玩家在即时收益与后续生态后果之间取舍。第 300 秒出现潮汐巨兽；击败它，或在它出现后再存活 75 秒，即可结束这一局。

![搁浅鱼群事件](CrabEvolutionUnity/Docs/coast-decision-1.0.3.png)

1.0.4 修正了角色、敌人附肢越出贴图范围时出现的平直截边。新贴图保留透明边距，并让各动作帧以同一身体中心对齐。可查看[角色与生物预览](CrabEvolutionUnity/Docs/sprite-edge-preview-1.0.4.png)和[逐帧对照](CrabEvolutionUnity/Docs/sprite-edge-motion-1.0.4.png)。

1.0.5 将标题、局内信息、进化选择、生态抉择、谱系和结算迁到 Unity 的 **uGUI 2D Canvas**。世界始终使用正交相机与 SpriteRenderer 绘制；工程默认编辑模式也已设为 2D。可查看 [Canvas 标题画面](CrabEvolutionUnity/Docs/canvas-title-1.0.5.png)、[局内 HUD](CrabEvolutionUnity/Docs/canvas-world-1.0.5.png)和[潮线选择](CrabEvolutionUnity/Docs/canvas-coast-1.0.5.png)。

## 操作

| 操作 | 按键 |
| --- | --- |
| 移动、瞄准 | WASD、鼠标 |
| 普通攻击 | J 或鼠标左键 |
| 冲刺 | Shift 或鼠标右键 |
| 使用 / 切换已解锁的流派技 | Q / E |
| 查看谱系、暂停 | Tab / Esc |

靠近果实或肉块会自动进食。经验满时，从三张进化牌中选一张。

## 试玩版包含什么

- 四片生态区、12 种具名普通生物和潮汐巨兽。生物会采食、争夺肉块、捕猎与逃离威胁。
- 46 个进化节点（含初始形态），以及毒蚀、反伤、流血、墨雾、吞噬五种战斗构筑。进化会改变角色轮廓和能力。
- 潮鳍与礁钳的互斥选择、各自的操作试炼、按生态区触发的事件，以及带范围预警的 Boss 战。
- 程序生成的场景与角色图像、五帧动作，以及基础音效。

## 查看工程与策划

当前 Unity 工程位于 [`CrabEvolutionUnity/`](CrabEvolutionUnity/)，打开方式、构建说明与已知限制见[工程 README](CrabEvolutionUnity/README.md)。核心设计与验收规则见[《前三分钟决策闭环》](<CrabEvolutionUnity/Docs/《蟹化进化2》前三分钟决策闭环 v2.2.md>)。

仓库根目录的 `index.html`、`src/` 和 `styles/` 是较早的 Electron 原型；**本页的试玩入口与玩法说明以 Unity 1.0.5 为准**。

## 当前状态

已完成自动流程检查与关键界面截图检查，尚未完成真人连续试玩和系统的数值平衡测试。地图、角色与音频仍是试玩素材；旧版原型中的昼夜、图鉴、成就等系统尚未迁入 Unity。因此本版本适合查看核心循环和设计取舍，暂不作为公测版本。

玩法方向参考了《Everything is Crab》的生态进化循环；本工程独立实现，未使用参考游戏的素材。代码许可见 [LICENSE](LICENSE)。
