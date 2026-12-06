# Task 006-E1 · Herran 的采集路线

## 玩家路线

1. 在 Herran 的桌边对准师父，看到 **E Talk to Herran** 后按 E，选择 **Find Plants**。目标是各交 5 个 Luminseeds 和 Dreamshroom。关掉对白后，任务标题仍提示村外的大白蜡树，目标里保留相对 Herran 的西北方向。
2. 从桌子东侧与 Herran 交谈，沿桌边绕到北侧草地。找西北约 20 米外、树冠很宽的大白蜡树。先沿桌边草坡采集，再沿树干右手边（东侧）走。中距离找间歇闪光，走到近处看清名字再按一次 E。主路备有各 6 个，凑齐各 5 个即可原路折返。
3. 想多探索时，绕到树的西侧找额外的各 2 个。继续往码头方向走，路边还有两份可单独拾取的 Meat。Marro 每份收购 5 金，卖掉一份就能买一个 Bread。
4. 回到 Herran 的桌边，看到对话提示后按 E。回访会显示实际背包数量；选择 **Confirm delivery** 后各扣 5 个，原有授课和奖励继续执行。

![Herran 的桌子、大白蜡树、16 个材料点及两份可出售的肉](gathering-map.png)

桌中心约为 (101.72, 14.49, 135.69)，树根在 (88.34, 12.73, 150.01)。这棵树的模型树冠宽约 18 米。S11 的地图标记落在树东侧采点 (94, 13.01, 151)。隔离场景检查了 18 个拾取点的地形高度及角色大小的胶囊碰撞；主路采样最大坡度约 34°，角色上限为 45°。

**实走的起点**为桌东侧 (102.70, 14.59, 136.50)。首次测试从桌椅内缘朝第一株直走，被桌子挡住。最终复测从东侧交谈点绕到桌东北角，再逐株走到树东侧，沿来路返回同一桌边。返程时角色在 (102.80, 14.59, 136.86) 再次看到 Herran 的对话提示。走路使用玩家自身 CharacterController 连续移动，保留地形、坡度与碰撞。出生点到桌边使用了辅助定位。

**认树的方法。** 绕出桌角后朝草坡看，紫色梦菇后方、深色针叶树之间能看到树干分叉、树冠较宽的白蜡树。在桌东北角眼高位置朝树冠取 9 个样点，其中 3 条视线完全无遮挡，其余经过近处树叶。从第一片草地继续走到 (99, 143) 时，9 条中有 8 条无遮挡。照片使用隔离 Play Mode 的临时相机朝向，在草地向西北取景。[路线地标实景](ash-grove.png)

## 拾取与交互

- 当前屏幕只给出一项 E 操作。移动或转动视角可以改变选中目标。系统在按下那一帧重新确认屏幕上刚显示的目标仍然有效。走过、站住和按住 E 都不会连续收取。
- 首次成功获得时，显示图标、名称和用途约 3 秒，玩家可以继续移动。该记录跟随本局钱包所在的 UIController。未收到物品时不会消耗首次介绍。后续植物反馈显示获得数量和当前持有量。
- 钱袋进入钱包，故事页写入原有日志。包满时提示后保留原物；部分装下时仅扣除实际入包数量。丢弃的物品仍有原有保护时间，之后需要再按 E。
- 村长、Herran、Kaelen、Marro 的气泡跟随实际 NPC，在可交谈的距离内出现。近距离的 E 提示与地图点、宝箱、船边和拾取使用同一个选择结果。

## 改动位置

| 范围 | 文件及用途 |
|---|---|
| 路线与配置 | [Level1 场景](../../Assets/Scenes/Level1.unity)、[S11](../../Assets/Prefabs/Quest/S11.asset)、[Herran 对白](../../Assets/Prefabs/Dialogue/L1_Master1Boxing)、[Meat](../../Assets/EnemyDrop/meat.prefab)。配置植物、路边商品、四位 NPC 锚点、任务提示与售价说明。 |
| E 的选择和执行 | [WorldInteraction](../../Assets/Script/Interaction/WorldInteraction.cs)、[PlayerInteraction](../../Assets/Script/Interaction/PlayerInteraction.cs)、[InteractionZone](../../Assets/Script/Interaction/InteractionZone.cs)、[TimelineTrigger](../../Assets/Script/TimelineTools/TimelineTrigger.cs)、[TimelineCondition](../../Assets/Script/TimelineTools/TimelineCondition.cs)、[地图入口](../../Assets/Script/MapController)、[DockingPoint](../../Assets/Script/BoatSystem/DockingPoint.cs)。各对象报告能否执行及提示，由一个入口分派按键。 |
| 拾取与日志 | [WorldPickup](../../Assets/Script/BagSystem/WorldPickup.cs)、[Item](../../Assets/Script/BagSystem/Item.cs)、[故事页](../../Assets/Script/StorySystem)。Item 与五个原有故事页组件共用近距离选择和闪光。原故事页脚本 GUID 保留。 |
| 首次介绍与反馈 | [UIManager](../../Assets/Script/UIManager.cs)、[UIController](../../Assets/Script/UIController.cs)、[InventoryController](../../Assets/Script/BagSystem/InventoryController.cs)。复用已有图标、数量、钱包、商店与用途信息，首次介绍不暂停游戏。 |

## 隔离 Play Mode 验收

| 用例 | 实际入口、数据与结果 |
|---|---|
| 徒步完成 S11 | Home 的 PLAY → Level1。桌边按 E，通过实际对白按钮接取 **Find Plants**。连续行走约 28 米，10 次独立 E 分别将两类库存从 0 增至 5。每类第 5 次显示当次的 **5/5**。步行约 27.5 米回访，两条目标均显示 5/5；确认后库存 **0/0**，S11 完成，拳法解锁。 |
| 同键竞争与长按 | 在师父身旁放入两株测试蘑菇，记录到 NPC 和蘑菇同时可用。当时显示 **E Talk to Herran**，按下后只开对白，蘑菇数保持 0。独立双蘑菇重叠测试中，按住约 1.2 秒只捡一株；松开再按才从 1 变 2。 |
| 首次介绍、包满和余量 | 准备满包与数量为 4 的测试蘑菇，第一次按 E 后入包 0、地面留 4。腾出同类栈 2 个容量，再按后该栈补到 99、地面留 2，同时出现真正的物品图标、Herran 用途卡和部分入包提示。卡片期间能移动、输入未阻断，到时卡片消失。数量提示单独刷新，以避免密集采集时还显示早先的进度。 |
| 普通收入 | 从桌边沿草坡连续走到第一份路边 Meat，约 35 米。按 E 后库存 0 → 1；随后辅助定位到 Marro，通过原 Trade 选项和商店按钮卖肉，钱包 **0 → 5**；买 Bread 后钱包 **5 → 0**、Bread **0 → 1**。树西侧两个额外采点和肉区到码头之间未全程步行。 |
| 钱袋、古剑和日志 | 用已有钱袋预制体准备 6 金，站在提示范围内等待，余额仍为 0；按 E 后余额 6，钱袋消失。辅助定位到场景古剑后通过 Virelith 提示收入背包。Level1 原故事页按 E 后写入日志。 |
| 共用入口 | Level1 原地图点按 E 写入发现集。原 Treasure 的运行位置悬空，验收临时稳定玩家射线，连续 8 帧命中同一原箱后按 E，箱子打开，提示消失。Level3 原故事页 5 和 Cave 地图点经辅助定位验证。Level2 直启时开场会拉回玩家。先把原对象移近做了组件验证；最终在隔离局临时停止开场导演，把玩家定位到原摆放位置，分别用 E 取得故事页 3、激活 Enemy 地图点。 |

E 使用虚拟键盘送入 Unity Input System 的真实游戏帧，NPC 对白和商店使用原按钮回调。主线采集没有直接增发材料、修改任务状态或调用交付结算。满包、重叠和钱袋用例的临时数据只存在于隔离运行中。路线地标实景使用辅助镜头，闪光的亮灭另在实际运行帧采样。[逐步输入、钱包、库存与视线记录](play-mode.json)

Editor 和 Windows Player 的游戏脚本均通过 Unity 6000.1.7f1 编译，分别有 35、36 条警告。没有构建独立可执行文件。13 组验收数据断言通过；28 项工程文件与隔离测试版 SHA-256 一致，改动通过 git diff --check。隔离编辑器已退回干净的 Home，结束时 Console 查询为 0 条 Error。主编辑器未参与场景保存，Home 磁盘文件与任务开始时的 SHA-256 一致。
