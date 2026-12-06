# Task 006-C · Level1 拾取与背包验收

## 玩家操作

| 操作 | 游戏内结果 |
|---|---|
| 接近地面物品 | 屏幕显示附近物品的名称和 `Move closer to pick up`。靠近范围按玩家到物品碰撞体的距离计算，最大 4 个世界单位。碰到物品后自动拾取。 |
| 查看取得数量 | 提示显示实际入包数。背包只能装下一部分时，地面保留余量并显示数量。保护期内进入的玩家可站在原地等候拾取。 |
| Tab → 单击格子 | 右栏显示该格数量、图标、描述和用途。再次单击仍然是查看操作。植物详情指出 Herran 需要两种各 5 个。古剑显示为 Virelith，供 Kaelen 查验并保留，库存键仍是 `Sword`。 |
| Use | 仅对已配置有效效果的物品启用。Bread 最多恢复 50 HP，Rice 最多恢复 100 HP。按实际恢复量反馈，满血保留物品。材料的详情直接说明交付对象。 |
| Drop | 每次丢一件。优先检查玩家前方，其次检查其余三个方向。在可站立且无遮挡的位置生成带原图标和标签的拾取物，成功后才从格子扣一件。玩家可留在原地，想取回时走到物品上。 |
| Tab、红色 X、Esc | Tab 切换背包，红色 X 关闭背包。Esc 关闭最上层菜单。例如在背包上打开日志，第一次 Esc 返回背包，第二次恢复游戏，再按一次才打开暂停。 |

## 实现与改动文件

| 文件 | 本轮职责 |
|---|---|
| [Item.cs](../../Assets/Script/BagSystem/Item.cs) | 追踪当前玩家的实际接触，在保护期后继续尝试。按入包返回值计算取得量与余量，满包停留期间抑制重复通知。丢弃前检测地面、坡度、净空和可达距离。 |
| [InventoryController.cs](../../Assets/Script/BagSystem/InventoryController.cs)、[ItemSlot.cs](../../Assets/Script/BagSystem/ItemSlot.cs) | 区分选择与执行。优先补同键同标签的堆，再开空格。每次扣除后同步数量、图标和满栈标志。B2 仍通过已有的跨格计数与整笔扣除入口交付。 |
| [InventoryCanvas.prefab](../../Assets/Prefabs/InventoryCanvas.prefab) | 复用原格子、图标和详情面板，绑定 Use、Drop、红 X 与反馈文字。沿用现有 prefab GUID，Level1 与 Level2 的实例继承按钮。 |
| [ItemSO.cs](../../Assets/Script/BagSystem/ItemSO.cs)、[HealthBarUI.cs](../../Assets/Script/HealthBarUI.cs) | 读取资源内的效果数值，恢复品调用现有 `PlayerHealthSystem.AddHealth`。背包暂停时间期间，生命事件也会立即更新血条。 |
| [meat.prefab](../../Assets/EnemyDrop/meat.prefab)、[money_bag.prefab](../../Assets/EnemyDrop/money_bag.prefab) | 更正两项掉落物的描述。Level1 的 Meat 没有已配置的治疗效果；Money 装在背包，商店使用独立的钱包余额。 |
| [UIManager.cs](../../Assets/Script/UIManager.cs)、[UIController.cs](../../Assets/Script/UIController.cs) | 拾取反馈复用场景通知字体，独立于 NPC 提示。背包、日志、商店和暂停按打开顺序管理；覆盖在下方的面板暂停绘制和鼠标射线。 |
| [StoryManager.cs](../../Assets/Script/StorySystem/StoryManager.cs)、[InputManager.cs](../../Assets/Script/PlayerController/InputManager.cs) | 日志与暂停入口通知同一菜单控制器。Esc 只被处理一次。 |
| [PlayerController.cs](../../Assets/Script/PlayerController/PlayerController.cs)、[CameraController.cs](../../Assets/Script/PlayerController/CameraController.cs)、[BowManager.cs](../../Assets/Script/WeaponSystem/BowManager.cs) | 打开菜单和关菜单当帧拦截角色输入及武器攻击。拉弓中打开菜单会撤下临时箭并恢复原移动速度。 |
| [TimelineTrigger.cs](../../Assets/Script/TimelineTools/TimelineTrigger.cs)、[LocationTrigger.cs](../../Assets/Script/MapController/LocationTrigger.cs)、[PlayerInteraction.cs](../../Assets/Script/Interaction/PlayerInteraction.cs) | 菜单内的 E 键不触发关内 NPC、地点激活或宝箱交互。 |

## 验收方式

在 Unity 6000.1.7f1 的隔离工程使用 Unity MCP 运行 Play Mode。通过 Home 已绑定的 PLAY 开局。两位师父沿用 Level1 的原始触发区、对话选项和交付处理器。测试准备中的物品或血量调整只发生在隔离副本的运行内存。

| 玩家流程 | Play Mode 观察 |
|---|---|
| 接近并拾取第一件材料 | 从 `Luminseeds3` 附近开始，实际调用玩家 CharacterController 移动约 1.76 米。从 (41.02, 10.05, 175.47) 走到 (41.02, 10.08, 177.23) 后发生接触，提示从靠近拾取变为 `Picked up Luminseeds x1.`，库存从 0 到 1。 |
| 提前收集再接任务 | 首株植物和古剑在接取前已入包。与 Herran 回访时显示 Luminseeds 1/5，缺 4 个；Dreamshrooms 0/5，缺 5 个。 |
| 两项真实交付 | 辅助定位到其余原场景拾取物和 NPC 触发区。通过现有交付选项依次完成 S11、S12，5 株种子与 5 株蘑菇全部扣除。背包余 `Sword ×1`，拳和剑学习标志、当前玩家武器资格与相应 HUD 均已开启。 |
| 开包、检查、关闭 | 点击格子的射线命中格子处理器，Use、Drop 的射线分别命中自己的按钮。查看任务物品时 Use 禁用，Drop 可用，点击禁用 Use 保留数量。红 X 的实际屏幕射线命中 CloseButton 并关闭背包。 |
| 重叠菜单 | Input System 虚拟键盘输入 Tab → U → Esc，日志收起、背包仍打开、时间为 0。再按 Esc 仅关包，时间为 1，光标隐藏。再按 Esc 打开暂停。 |
| 背包与攻击 | 边界准备通过现有拉弓方法进入瞄准。开包后临时箭清除，移动速度 5 → 1.5 → 5，武器输入被阻断。 |
| 同一进程再开新局 | 通过暂停菜单 Home 和主菜单 PLAY。新 Level1 的背包为空，S11、S12 恢复 NotStarted，拳、剑资格及其 HUD 重置，HP 回到 100。 |

**输入覆盖。** 两段拾取使用角色控制器在地面上的实际移动。`Luminseeds1` 从南侧直行受坡面阻挡，改从西侧向东走约 1.76 米后成功入包。其余收集使用辅助定位后由真实物理碰撞入包。对话在物理触发区内调用其 E 处理方法，随后执行已绑定按钮。Tab、U、Esc 使用 Unity Input System 的虚拟设备。按钮覆盖包括指针事件与屏幕射线。自动化没有操作桌面实体键鼠，也没有从出生点徒步走完整条采集路线。

## 边界用例

| 用例与运行时准备 | 实际结果 |
|---|---|
| 将一株场景植物复制为 3 件、2 秒保护期，让它与静止玩家接触 | 0.32 秒时已经接触，袋中 0、地面 3。约 2.05 秒时一次取得 3 件，显示 `Picked up Luminseeds x3.`。 |
| 选空格、尝试 Drop | Drop 禁用，无地面生成，已有 3 件材料保持。 |
| 用现有 AddItem 补至 99，点击 Drop | 原格 99 → 98，满栈标志消除。1 件落在玩家前方约 1.48 米。玩家原地等候时它仍在地面，接触后原格恢复 99 和满栈标志。再加入 4 件得到 99 + 4 两格。 |
| 将玩家暂移到高空，再点 Drop | 显示需要平坦地面。操作前后库存均为 99。 |
| 填满 42 格，在玩家处放入 3 件测试物 | 满包时取得 0，地面 3。留在原接触处，打开包丢掉一件腾出容量，关包后只取得 1，地面余 2。反馈同时显示实际取得与剩余。 |
| 准备两份 Bread，生命调整为 88/100，在暂停的背包内连续使用 | 第一次恢复 12，库存 2 → 1，血条 0.88 → 1.00。第二次显示 `Health is already full.`，数量仍为 1。 |
| 加入现有蓝宝石 prefab 实例，拾取后再丢一件 | 原物、蓝宝石格与丢出的实体均为 `gem03`，掉落物有触发碰撞体。 |

## 编译与工程状态

使用工程 Bee 响应文件和 Unity 自带 Roslyn 编译 Editor、Windows Player 的 `Assembly-CSharp`，分别为 0 错误、35 和 36 条警告。此次没有生成独立 Player 包。18 个改动文件的 `git diff --check` 通过。四个场景文件与任务开始时的 SHA-256 一致。主编辑器没有参与验收，也未保存 Home。

交付与新局流程共记录 45 个步骤，背包边界共 32 个。随后将拾取文字底色改为独立深色底板，使用同步后的最终版本再跑 19 个步骤，覆盖靠近、成功、部分拾取长句、开包隐藏和关包恢复。主工程与隔离副本的 18 个文件哈希逐项一致。最终退出 Play Mode 前 Console 错误为 0，隔离副本回到干净的 Home。

## 桌面复核

在取得鼠标焦点的 Game View 或独立 Player 里，装备一种武器，按 Tab，点击格子及按钮，随后按 Esc。确认关包后鼠标实际回锁、相机重新跟随、点击可正常攻击，开包期间的点击不出招。隔离测试验证了面板状态、光标显隐、实际拉弓撤销与射线目标；硬件鼠标按下/抬起和操作系统锁定需要在有焦点的窗口复核。山顶画面底部的传送点文字在辅助跨地图定位后仍可见，正常徒步是否复现尚未确认。

## 玩家视角截图与记录

| 接近与拾取 | 背包详情 |
|---|---|
| [山顶古剑 · 接触前](near-virelith.png) | [Luminseeds · Herran 交付说明](inventory-herran.png) |
| [山顶古剑 · 实际取得 1 把](picked-virelith.png) | [Virelith · Kaelen 查验后保留](inventory-virelith.png) |

[部分容纳时的原始画面 · 入包 1 件、地面保留 2 件](partial-pickup.png)

分步快照、边界准备、测试版本的文件摘要及隔离编辑器结束状态见[运行记录](play-mode.json)。
