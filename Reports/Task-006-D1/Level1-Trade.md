# Task 006-D1 · 钱袋与 Marro 交易

## 玩家入口

在 Level1 收取狼掉落的钱袋，每单位 Money 直接计入 1 金。到码头触发 Marro 的原有对话，在 50 金报价处选择新增的 **Trade**。商店的 **Buy** 和 **Sell** 可随时切换。先点商品或库存物，再点 **Confirm**，每次确认交易一件。红 X 或 Esc 关闭商店后返回探索。再次购入或出售需要重新选择和确认。

出售按所有背包格汇总数量。Meat 暂定每件 5 金，位于共享商店的 `salePrices`。植物显示要交给 Herran，Virelith 显示要留给 Kaelen 查验。保护使用实际物品键，采集时机和是否接任务均不影响。其余条目按收购配置显示单价或商人不收购的原因。

| 商品位置 | Level1 | Level2 | 单件价格 |
|---|---|---|---:|
| 1 | Bread | Rice | 5 金 |
| 2 | Sword Skill | Bomb Skill | 10 金 |
| 3 | Health Potion | Health Book | 15 金 |
| 4 | Energy Potion | Energy Magic | 15 金 |

## 改动与结算

| 文件 | 变更 |
|---|---|
| [UIController.cs](../../Assets/Script/UIController.cs) | 现有本局 UI 控制器持有整数金币余额。收入、购买、出售与旧钱袋兑换集中结算。场景绑定及每次成功结算都会刷新背包和本关商店的金币文本，包括当前未打开的面板。 |
| [InventoryController.cs](../../Assets/Script/BagSystem/InventoryController.cs) | Money 进入钱包。提供跨格旧币兑换、按现有堆叠规则存入一件、按键移除一件与库存变动通知。 |
| [Item.cs](../../Assets/Script/BagSystem/Item.cs)、[money_bag.prefab](../../Assets/EnemyDrop/money_bag.prefab)、[meat.prefab](../../Assets/EnemyDrop/meat.prefab) | 钱袋显示真实收益和钱包余额。两件掉落物的描述分别说明入账规则和肉的收购去向。 |
| [ShopController.cs](../../Assets/Script/ShopSystem/ShopController.cs)、[ButtonInfo.cs](../../Assets/Script/ShopSystem/ButtonInfo.cs)、[ShopCanvas.prefab](../../Assets/Prefabs/ShopCanvas.prefab) | 购买复用两关原有四个商品与价格，出售按当前库存生成行，超过四种可翻页。选择行生成当次报价，确认时重新核对配置、数量、容量与余额。报价在结算前失效。 |
| [L1_Start5.asset](../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start5.asset)、[Shop_Intro.asset](../../Assets/Prefabs/Dialogue/Shop/Shop_Intro.asset) | Marro 原来的 Accept、Cancel 后新增 Trade。共享商人原有 BUY 和 SELL 分别打开买页与卖页，两条入口关闭后均回到探索。 |
| [DialogueManager.cs](../../Assets/Script/DialogueSystem/DialogueManager.cs)、[UIManager.cs](../../Assets/Script/UIManager.cs) | 对话使用本关已注册的 ShopCanvas。打开成功才结束当前商人对话。入口不可用时显示反馈，仍能选择其他选项。沿用 C 的菜单堆叠和输入恢复。 |

正常切关复用同一个钱包，返回 Home 时随旧局停用，重新 PLAY 时创建新局钱包。旧背包 Money 在库存与 UI 绑定时按所有格子合并兑换，整笔加款前校验钱包容量。船资付款与放行按 006-D2 安排。

## 一只狼到一份面包

在 Unity 6000.1.7f1 隔离副本通过 Home 的 PLAY 开局。玩家使用已配置的弓，两支箭实际命中同一只原场景狼，狼的 HP 从 100 降为 50，再降为 0，由狼自身掉落 Meat ×1 和 Money ×6。

| 玩家步骤 | 钱包 | 背包 Meat | 背包 Bread | 实测结果 |
|---|---:|---:|---:|---|
| 新局 | 0 | 0 | 0 | 初始 HP 100。 |
| 接触两件实际掉落 | 6 | 1 | 0 | 钱袋消失，背包没有 Money。最终复验时玩家为 85 HP。 |
| Marro → Trade → Sell → Meat → Confirm | 11 | 0 | 0 | 售出最后一件，收益 5 金。再执行同一份确认回调，余额仍为 11。 |
| Buy → Bread → Confirm | 6 | 0 | 1 | 花费 5 金。重复执行本次确认后，面包仍为一份。 |
| 关闭商店 → 开包 → 选 Bread → Use | 6 | 0 | 0 | 最终复验 HP 85 → 100。射线点击商店红 X 时，时间由 0 恢复到 1。 |

**操作覆盖。** Home 和 Marro 使用已绑定的按钮、对话选项和场景商店。远距离移动与弓箭瞄准采用辅助定位。弓通过正式蓄力和释放方法发射，沿用原弹体、伤害和物理命中。没有直接改狼血、调用死亡或手工生成这笔交易的掉落。首轮在隔离实例调整焦点路由后，以 Input System 虚拟 Esc 关店、Tab 开包，用 Bread 将生命 90 → 100。最终版本再次开局，辅助按键部分被无焦点编辑器过滤，改从游戏帧的实际屏幕坐标点红 X，调用原背包打开入口，再用屏幕射线点击实际格子和 Use。实体键鼠和从出生点到码头的全程徒步未测。

## Play Mode 边界记录

| 用例与准备 | 实际数据或反馈 |
|---|---|
| 旧局兑换 | 在两个旧格中分别准备 Money ×4 和 ×7。已有 6 金，首次绑定后 17 金，两个旧格清空。再次绑定仍为 17 金。 |
| 选定 Meat 后库存发生变化 | 选中库存里的最后一件，再用测试准备移除它。确认显示 `You no longer have this item.`，22 金保持。 |
| 独立交易与回调重放 | 连续两次重新选中并购买 Bread，22 → 17 → 12 金。每次重放各自的确认回调都没有再扣款或发货。 |
| 资金不足 | 将余额准备为 0，确认购买 5 金的 Bread。显示 `Not enough gold.`，余额和库存保持。 |
| 无容量购买、满包收钱 | 准备 20 金并填满 42 格，已有 Bread 堆也已满。购买显示空间不足，仍为 20 金。关闭店铺后站在一只原钱袋 prefab 的测试实例上跨过保护期，20 → 26 金，格数与物品总量保持。 |
| 同一钱袋的重复碰撞 | 测试在同一实体延迟销毁前连续执行两次接触回调。余额 26 → 32 → 32，实体余量为 0。 |
| 任务物保护 | 拾取原场景植物和古剑。先到 Marro 查看出售，再通过师父已绑定的 Find Plants、Find Sword 接任务，返回 Marro 复查。两次均能看到三种物品及各自的保留原因。出售确认不可用。 |

上述边界准备只改变隔离 Play Mode 的临时数据。常规买卖和任务物保护从 Marro 进入。故障条件的独立买卖用例直接打开同一场景商店并操作其控件。

**跨关与新局。** 用正式 `LoadNextScene()` 从 Level1 进入 Level2，32 金随本局保留，背包和未打开的商店文本都是 32。进入 Level2 原 ShopArea 后选择 BUY，实测显示表中四种覆盖商品。关店并等待原 5 秒 Director 自然结束，再次进入同一交互选择 SELL。红 X 和 Esc 均有关闭验收记录。返回 Home 后，实查停用的原钱包仍有 32 金。再次 PLAY 时新钱包为 0，背包为空，背包与商店文本都是 0。[Level2 实际购买界面](level2-buy.png)

## 商店界面

两张 Level1 图片均在出售前查看报价时拍摄，钱包均为 6 金。[单件 Meat 的售价与确认](level1-sell.png) · [四种商品及 Bread 报价](level1-buy.png)

实际游戏帧的视口为 1536 × 866。通过标准 EventSystem 从屏幕坐标发射 UI 射线，Buy、Sell、Confirm 与关闭按钮的中心都命中各自的点击处理器。首次由编辑器回调采样时报告的是 640 × 480，不能代表游戏内射线。已在玩家协程和 Canvas 渲染回调中复核。最终版本的 Level1 四个价格标签均为单行，没有溢出。

## 工程检查

Unity 6000.1.7f1 的 Roslyn 使用工程 Bee 参数分别编译 Editor 与 Windows Player 的 `Assembly-CSharp`，两者均为 0 错误，分别报告 35 和 36 条警告。未打包独立 Player。静态检查解析了 ShopCanvas 的 236 个序列化节点、Marro 和共享商人的选项、商品配置与控件引用，12 个改动工程文件通过 `git diff --check`。Home、Level1、Level2、Level3 的场景文件均与 D1 开始时的 SHA-256 一致。主编辑器未参与测试或场景保存。

最终主工程与隔离副本的 12 个文件哈希一致。隔离编辑器退出 Play 后停在干净的 Home，Console 为 0 错误、44 条警告。原始记录保留了首次测试按键被焦点过滤和首次 Level2 辅助定位落在触发区外的尝试，同一流程的后续记录分别覆盖了真实按钮射线与区内重试。[逐步状态、截图哈希与结束状态](play-mode.json)
