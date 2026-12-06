# Task 006-D2 · 村长船资与 Level1 离港

## 玩家流程

1. 完成 Herran 与 Kaelen 的训练，回村长选择 **Report training**。M01 完成，村长将 50 金拨入本局钱包并预留给 Marro，同时指引玩家沿岸向北到码头。
2. 背包和商店分别显示 **Spendable** 与 **Reserved fare**。商店只能支出第一行的金币。普通钱袋、出售所得和旧 Money 兑换继续增加可消费金额。
3. 在码头找 Marro。**Accept** 查看本次 50 金报价，**Go** 确认付款，**Cancel** 离开。报价、确认页与收据都显示钱包总额、可消费余额及预留额。付过款后回访可选择 **Leave** 或 **Trade**。
4. 到船边原有的 `TimeTrigger_Ending` 范围内按 **E**。未汇报时提示回村找村长，已领款但未付款时提示去码头找 Marro。合格后播放原有的 `Timeline_L1_EndingTimeline`。**Esc** 可中止，回到船边可重试。自然结束后本轮仍停留在 Level1。

## 结算与场景绑定

| 文件 | 本轮职责 |
|---|---|
| [UIController.cs](../../Assets/Script/UIController.cs) | 在现有本局钱包内区分未领取、已预留、已付款。汇报、付款和登船资格各有一个入口。将任务状态和预留额写入后才通知界面；购买按可消费额检查。处理演出期间的 Esc。 |
| [QuestManager.cs](../../Assets/Script/QuestSystem/QuestManager.cs)、[TimelineCondition.cs](../../Assets/Script/TimelineTools/TimelineCondition.cs) | 村长显示进度和实际提交使用同一次训练判定，核对两项任务及相应学习结果。已完成 M01 的旧局可在 Level1 重新绑定或回访时补领；已付款的 Marro 直接显示回执。 |
| [InventoryController.cs](../../Assets/Script/BagSystem/InventoryController.cs)、[ShopController.cs](../../Assets/Script/ShopSystem/ShopController.cs) | 两个界面打开及余额变化时更新同样的两行金额，复用原有 TMP 引用。 |
| [DialogueNode.cs](../../Assets/Script/DialogueSystem/DialogueNode.cs)、[DialogueManager.cs](../../Assets/Script/DialogueSystem/DialogueManager.cs) | 配置报价与付款两种选项。报价记录发起它的本局钱包；确认时重查钱包、价格、任务、付款状态及收据节点。失效回调不能重复扣款。 |
| [村长完成对白](../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Over.asset)、[Marro 报价与答复](../../Assets/Prefabs/Dialogue/L1_DockMerchant) | 更新村长指引与 Marro 的报价、确认、收据、两段取消对白；保留原有对话资产和 GUID。 |
| [Level1.unity](../../Assets/Scenes/Level1.unity)、[TimelineManager.cs](../../Assets/Script/TimelineTools/TimelineManager.cs) | 场景仅改船边的离港状态与 Marro 的已付对白绑定。船边保留原导演、镜头及动画轨道。播放前校验绑定，结束或中断时释放 Timeline 对相机和玩家输入的控制。 |

已领取和已付款是同一状态的不同阶段，因而不会同时出现“已付款但仍预留 50 金”。普通收入只改总额，登船本身没有扣款。跨关复用本局钱包；返回 Home 停用并保留原钱包，再按 PLAY 使用新钱包。Level1 的补领同时核对活动场景和该场景的 M01 注册，后关直启没有补领入口。

## 实际金额流水

以下记录来自同一次从 Home 开始的隔离 Play Mode 游玩。两次各 5 金的普通收入由测试准备，通过现有钱包入账；两次购入 Bread 都用了 Marro 的商品行和确认按钮。

| 操作后 | 钱包总额 | 预留船资 | 可消费 | 离港资格 |
|---|---:|---:|---:|---|
| 新局，在汇报前尝试付款或登船 | 0 | 0 | 0 | 无 |
| 准备 5 金普通收入 | 5 | 0 | 5 | 无 |
| 在 Marro 处购买一份 Bread | 0 | 0 | 0 | 无 |
| 完成两项训练，向村长选 Report training | 50 | 50 | 0 | 待付款 |
| 重放汇报按钮，再访村长；到船边尝试登船 | 50 | 50 | 0 | 待付款 |
| 只有船资时尝试买 Bread，购买被拒 | 50 | 50 | 0 | 待付款 |
| 再准备 5 金普通收入 | 55 | 50 | 5 | 待付款 |
| 成功再买一份 Bread | 50 | 50 | 0 | 待付款 |
| Accept 后选 Cancel | 50 | 50 | 0 | 待付款 |
| 重新 Accept，选择 Go | 0 | 0 | 0 | 已取得 |
| 重放 Go、已付后 Trade、船边中断及重试 | 0 | 0 | 0 | 已取得 |
| 正常切到 Level2，再回 Home 查看停用的旧钱包 | 0 | 0 | 0 | 旧局保留已付款 |
| Home 再次 PLAY，重放上一局的 Go | 0 | 0 | 0 | 新局未领取、未付款 |
| 独立兼容性用例，构造已完成 M01 且未领取的 Level1 旧状态，再绑定两次并回访 | 50 | 50 | 0 | 只补领一次，仍需付款 |
| 最终版本独立用例，领取后准备 7 金普通收入，取消或提交失效的 49 金报价 | 57 | 50 | 7 | 待付款 |
| 重新询价，按正确的 50 金付款，随后中断并重试演出 | 7 | 0 | 7 | 已取得 |

独立的 D1 回归从 50 金全额预留开始。测试准备两个旧 Money 格共 11，绑定后总额 61、可用 11，旧格清空，第二次绑定没有新增。角色实际碰撞测试生成的 6 金钱袋后总额 67、可用 17。拾取测试生成的 Meat 后经 Marro 的 Sell 出售一件，总额 72、可用 22。这三笔普通收入的预留额始终为 50。

## 玩家可见反馈

| 时机 | 实际显示 |
|---|---|
| 未汇报便登船或确认付款 | “Return to the village and report your training to the Chief before boarding.” |
| 已领船资，试图登船 | “Speak to Marro at the dock and pay the 50 gold fare before boarding.” |
| 只剩船资时购买 Bread | “Not enough gold. You have 0 spendable gold. This item costs 5. The other 50 gold is reserved for Marro's boat.” |
| 付款确认页 | “Use the Chief's 50 gold to pay for passage?” 下方同时显示钱包总额、可消费额及船资。 |
| 付款后回访 | “Your passage is paid. Get aboard at the end of the dock.” 下方显示扣款后的余额，仍可选 Trade。 |

## Play Mode 覆盖范围

**正常游戏入口。** 隔离编辑器从 Home 的 PLAY 进入 Level1。原场景 5 个 Luminseeds、5 个 Dreamshroom 和 1 把 Sword 通过碰撞入包。经三位 NPC 的原有入口接取任务、完成两项交付和授课，再向村长汇报；汇报前还分别试过付款和登船，两者都给出了回村提示。付款后的离港测试复用了先前拒绝玩家的同一个船边触发器。

**辅助定位和输入。** 测试移动当前场景玩家进入碰撞区，确认 `playerInRange` 后调用与 E 键相同的触发器方法。菜单、商店和对话均调用场景中的实际按钮。购买所用的两笔 5 金由测试准备，狼的掉落到钱包链路已在 D1 验收。本轮没有用实体键鼠从村庄步行到码头。

**回访时序。** 第一轮实测，未付款时关店后 0.054 秒再次交互，原 Marro 导演仍在约 10.04 / 13.02 秒，按键没有打开对白。最后报价是这段演出的最后一条 DialogueClip，余下只有同一镜头。最终修改为在离开这段最终对白时释放它的原导演。复测关店约 0.05 秒即再次交互，导演从 0 重新播放并出现原首句。确认页取消后也能立即重进。已付款则在当次交互直接显示带 Trade 的收据。

**故障注入。** 测试重复触发已保存的汇报或付款按钮、在下一局重放旧 Go、将报价临时从 50 改为 49、构造补丁前已完成 M01 的状态并反复绑定，以及在播放中调用 `PlayableDirector.Stop()`。异常报价提示重新询价，保留全部余额。已付款后在演出约 0.99 秒主动停止，稍后重新登船并让 17.6 秒演出自然结束。两种情况都恢复了当前玩家的 FreeLook 跟随、角色控制和正常时间倍率；演出中重放同一登船回调两次，额外启动数为 0。

**Esc 与界面。** 未聚焦的隔离编辑器最初过滤了虚拟 Esc。将测试键盘临时路由到 Game View 后，在导演约 0.096 秒送入 Esc，下一游戏帧读到按键并提前结束演出，随后恢复玩家镜头和输入。钱包保留 7 金及已付款状态。背包和商店在实际渲染帧均显示两行金额，采样未溢出。

**跨关和开局。** 正常进 Level2 时仍是同一个已付钱包；回 Home 后查得这个停用对象仍保留已付款。再次 PLAY 创建另一实例，三项金额均为 0、未领未付。单独在 Level2 和 Level3 启动 Play Mode，两关都建立了钱包，M01 均为 NotStarted，可消费与预留均为 0。M01 的任务条目属于 Level1，跨关保留的是钱包及其付款记录。

最终版本从干净 Home 又完成了 31 步复验，包含真实任务物拾取、两位师父的训练、村长 Report、Marro 付款、演出自然收尾、正常切关、返回 Home 和重新 PLAY。这次完整路线通过原任务交付获得两项训练。兼容性用例里构造的旧 M01 状态单独记录。[逐步快照、首次失败及最终复测](play-mode.json)

## 工程检查

Unity 6000.1.7f1 的 Roslyn 使用工程 Bee 参数编译了 Editor 与 Windows Player 的 `Assembly-CSharp`，两者均为 0 错误，分别有 35、36 条警告。未构建独立可执行文件。

隔离编辑器已退出 Play Mode 并回到 Home。最终读取 Console 为 0 错误、45 条警告，包含既有 missing script、非根对象 DontDestroyOnLoad、负缩放 Collider 和码头配置提示。[Console 分类与编辑器结束状态](play-mode.json)

逐项检查了 Marro 的 8 条选项及其 GUID、50 金报价、三个金额显示节点，以及唯一的离港标记。船边实际绑定的导演是 `841816330`；现有演出包含相机与动画绑定。与本轮开始时的快照逐行比较，Level1 只有船边和商人两处序列化差异。15 个工程文件通过 `git diff --check`，并与隔离测试副本的 SHA-256 一致。Home、Level2、Level3 的磁盘场景和核对的 534 个既有 meta 文件哈希均相同。主编辑器保留了原先未保存的 Home 编辑。
