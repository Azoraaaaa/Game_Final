# Task 006-B2 · Level1 交付、授课和村长汇报

## 玩家操作

在师父的进行中回访里看当前持有量。材料齐备时选择 **Confirm delivery** 或 **Later**。确认时会重新核对任务状态、注册资源、当前背包、获奖玩家、武器、HUD、授课 Director、轨道绑定、对话及镜头。两位师父可以任意顺序接取和完成。

| 任务 | 成功时的数据变化 | 后续回访 |
|---|---|---|
| S11 · Herran | 跨格扣除 Luminseeds ×5 和 Dreamshroom ×5，S11 完成，学会拳。多于需求的部分保留。 | 已交付提示。 |
| S12 · Kaelen | 确认背包中有 Sword，保留古剑，S12 完成，学会剑。 | 已带回 Virelith 的提示。 |
| M01 · 村长 | 仅一项训练完成时指出另一位师父。两项任务完成且两种技能已学时出现 **Report training**。玩家汇报后 M01 完成。 | 指引前往码头寻找 Marro。 |

学习结果由当前局的 GameManager 持有。师父的确认按钮负责结算，原有 Signal 只按已学状态同步 HUD。授课期间继续使用场景已配置的对白和 Cinemachine 镜头，原轨道绑定和两个 Timeline 资源均保留。独立回访及授课期间，点击 UI 不会发起新的武器攻击。Director 停止或其宿主停用时，授课对白关闭，Cinemachine 释放镜头，玩家恢复原有控制。

## 新局与关卡

| 入口 | 拳与剑 | 弓、投掷、魔法 |
|---|---|---|
| Home → PLAY 或直接启动 Level1 | 两项均未学，初始不装备武器。分别完成 S11、S12 后可以用小键盘 1、2 实际切换。 | 依 Level1 原配置，三者均可用，小键盘 3、4、5 可选择。 |
| 普通进入 Level2、Level3 | 按本局学习记录应用到该关玩家及 HUD。返回 Home 保管旧局；再次 PLAY 才重置。 | 保留各场景原配置。Level2 三者可用，Level3 弓与魔法可用，投掷关闭。 |
| 编辑器直接启动 Level2 或 Level3 | 为方便单关调试，首次创建 GameManager 时开放拳、剑。该入口不会替玩家完成 Level1 任务。 | 同上，读取各关原配置。 |

Level1 原先五种武器的资格都为开，五个图标根的场景初值都为隐藏。现在拳、剑的资格和图标都以学习结果为准；弓、投掷和魔法仍沿用原关卡的显示配置。图标隐藏与该武器能否用小键盘装备可分别核对。

## 主要修改

- [TimelineCondition](../../Assets/Script/TimelineTools/TimelineCondition.cs)、[DialogueManager](../../Assets/Script/DialogueSystem/DialogueManager.cs)、[QuestManager](../../Assets/Script/QuestSystem/QuestManager.cs) 管理交付／稍后与汇报选项、过期按钮保护及完成幂等。Level1 的两位师父各绑定自己的原授课 Director。村长的 During、Over 对白和 [M01 资源](../../Assets/Prefabs/Quest/M01.asset) 更新了目标与码头指引。
- [InventoryController](../../Assets/Script/BagSystem/InventoryController.cs)、[ItemSlot](../../Assets/Script/BagSystem/ItemSlot.cs) 先规划整笔扣除，再一次性修改各涉及格子的数量和 UI。
- [TimelineManager](../../Assets/Script/TimelineTools/TimelineManager.cs) 校验授课资源，管理本次播放、对白暂停及中断清理。[Level1 场景](../../Assets/Scenes/Level1.unity) 保留两段授课的已有相机、对白和信号轨。
- [GameManager](../../Assets/Script/GameManager.cs)、[PlayerController](../../Assets/Script/PlayerController/PlayerController.cs)、[WeaponManager](../../Assets/Script/WeaponSystem/WeaponManager.cs) 管理本局资格、实际装备和当前玩家 HUD。UIController、UIManager 与 UIController.prefab 为后关直接启动时取得既有武器 HUD。FistTrigger、SwordTrigger 的旧 Signal 接口保留。
- FistFight、SwordManager、BowManager、BombThrow、MagicAttack 的攻击输入区分游戏和对话点击。FistDamage、SwordDamage 检查玩家近战装备资格，箭和魔法仍沿用原有伤害组件。

## 学拳前的采集路线

十个植物初始都可拾取。Item 的入口检查拾取保护期、Player 碰撞标签和背包容量。S11 的目标只包括五颗种子、五株梦菇。三只狼的初始位置为 (159.81, 31.92, 231.12)、(156.51, 32.80, 229.39)、(167.23, 31.04, 231.48)，侦测半径 10，脱离距离 15。十株植物中最接近狼初始位置的是 Dreamshroom2，位于 (115.30, 14.81, 191.70)，三维直线距离约 58.7；种子中最近的是 Luminseeds4，距离约 73.0。古剑在 (169.72, 36.27, 212.54)，距最近的狼约 19.8。靠近山顶的行走路线可能引敌。这些是场景初摆的距离，玩家选路和狼移动都会改变实际距离。[完整收集地图](../Task-006-A/Level1-map.png)

## 实际验证

Unity 6000.1.7f1 的专用副本完成 112 个检查步骤：主路线 58、反序 22、仅学剑与提交后起播故障 18、直接启动两关 6、对白暂停中断 8。25 个实施文件的 SHA-256 与工作区一致。正常操作使用现有 Home PLAY、NPC 选项、物品碰撞回调、背包右键、Signal 接收器与武器切换入口。为缩短寻路，测试将当前玩家定位到实际触发区外再进入，物理确认在范围内才调用 E 对应处理函数。过期按钮、跨格、损坏引用与中断属于边界测试。

| 操作 | 交付前 | 交付后及实际反馈 |
|---|---|---|
| 数量不足，点击过期的确认按钮 | 原本 5/5，打开提示后右键丢下一株梦菇，成为 5/4 | 显示梦菇 4/5、还缺 1。仍是 5/4，S11 进行中，拳未学。 |
| 选择 Later | 师父任务进行中且材料齐备 | 关闭对白，任务、材料和学习资格保留。可以再访确认。 |
| 跨格、授课资源缺失 | 两种植物各拆成 3+2。确认期间在测试副本临时移除授课资源 | 得到资源不可用反馈，四格数量保持不变。 |
| 有效 S11，两种先拾取的植物均跨格 | 种子 3+2，梦菇 3+2，S11 进行中 | 四格扣空，S11 完成，拳可装备；其他物品保留。拳课首句点继续后立即停止 Director，任务和拳资格仍有效。随后 CharacterController 启用，FreeLook 恢复跟随当前玩家。 |
| S12 失败与成功 | 接任务前拾取 Sword ×1；第一次确认时临时移除奖励引用 | 故障时仍持剑、未学剑。恢复引用后重复点击同一确认按钮，S12 只结算一次，剑课正常走完，玩家仍持 Sword ×1，剑可装备。 |
| 重复 Signal 与已完成回访 | 分别在未学和已学状态触发 Signal | 未学习时未获技能；已学习时图标与资格保持。再访只显示已完成内容。 |
| 村长收尾 | 只学剑时拜访；之后双训练完成再访 | 首次提示去找 Herran。双训练完成后选 Later，M01 继续进行；再次选择 Report training，M01 完成，并指引去码头找 Marro。重复回访仍能看到该指引。 |
| 普通切关和新开一局 | 主路线双训练完成，按顺序进入 Level2、Level3，返回 Home | 后两关都能实际切换拳、剑。Home 保留两项学习记录；再次 PLAY 后两项重置，拳、剑切换都被拒绝。 |
| 反序完成 | 另一局先交植物再交古剑 | 拳课的全部对白正常走完。只学拳时切剑被拒，村长提示去找 Kaelen；再学剑并汇报，三个任务均为 Completed。 |
| 提交后意外起播失败 | 剑课与奖励在确认前都有效。在测试副本的剑图标点亮回调中临时禁用授课 Director | 玩家看到 “Your training has been recorded. The lesson could not play.”。S12 仍完成，Sword ×1 保留，剑可用，关闭提示后相机与控制有效。随后还原了故障注入。 |
| 只学剑时普通切关 | 同一局仅完成 S12 再经 Level2 进入 Level3 | 两关均保持拳未学、剑已学。实际请求装备受限的拳不会取得拳，剑可以正常装备。 |
| 等待对白时中断 | 在真正的剑课首句 L1_Master2_Back1 开着、Director 暂停等待输入时，直接 Stop | 对话框、对白暂停标志和课程标志同步清除。随后 FreeLook 恢复跟随当前玩家；控制器可用，S12 仍然完成，剑可以实际装备。 |
| 编辑器直启 | 从编辑模式分别以 Level2、Level3 开始独立 Play 会话 | 两关的拳、剑图标均可见，两个武器切换入口均可实际装备对应武器。Level2 的五项资格全开，Level3 仅投掷关闭，符合所选调试初值。 |

采集测试在无拳、无攻击时触碰全部植物及古剑。最后一株拾取后，玩家生命为 100，三个原狼实例均在且生命为 100。在出生点和 Herran 周围 4 个单位、拾取物周围 5 个单位查找导航网格均未命中，因此本次没有测出完整徒步路径。可以确认拾取和接任务不要求先打赢战斗；山顶绕狼的实际徒步路线仍待人手体验。

Editor 和 Windows Player 的 Assembly-CSharp 脚本编译均为 0 错误，本轮未打包独立 Player。隔离 Editor 的测试窗口内未记录 C# 编译错误、NullReferenceException 或 MissingReferenceException。结束时隔离副本退出 Play Mode，停在 Home，dirty=false。主编辑器的 Home 未被保存。全部按钮记录、状态快照、故障注入与 25 个文件的完整路径见[运行证据](play-mode.json)。
