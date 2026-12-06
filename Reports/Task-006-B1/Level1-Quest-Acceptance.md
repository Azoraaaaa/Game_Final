# Task 006-B1 · Level1 接取与回访

| NPC | 初见选项与正式任务 | 进行中的回访和目标 |
|---|---|---|
| 村长 | Back → [M01 · Be strong!](../../Assets/Prefabs/Quest/M01.asset) | 由 Chief 提醒去找 Herran 和 Kaelen。旧 During、Over 资源已迁移到当前 DialogueNode 格式。 |
| Herran | Find Plants → [S11 · Collect Luminseeds and Dreamshrooms](../../Assets/Prefabs/Quest/S11.asset) | 查背包键 Luminseeds、Dreamshroom，各需 5。分别显示持有量与缺口，全部满足时显示 Ready to deliver。 |
| Kaelen | Find Sword → [S12 · Find the Sword](../../Assets/Prefabs/Quest/S12.asset) | 查背包键 Sword，界面显示 Virelith，需求为 1。达到数量后显示 Ready to deliver。 |

未接取时可反复进入 NPC 自己的初见 Director。已接取时每次读取当前任务和背包，打开这个 NPC 的 During 对白。已完成时打开其 Over 对白。三个接取按钮均调用已有的 StartQuest。若接取失败，原选项保留，可当场重试，也可用 Continue 离开再访。已接取的任务再次收到同一请求时保留进度。新局使用新加载的 Level1 任务管理器和场景触发器。

## 修改清单

下表中的路径相对于仓库根目录。Level1 场景相对任务开始时的工作区仅涉及三个 NPC 条件、任务注册覆盖和任务栏布局及显示。未保存主编辑器中的 Home。

| 文件 | 职责 |
|---|---|
| [Assets/Scenes/Level1.unity](../../Assets/Scenes/Level1.unity) | 在本关 Quest Manager 实例替换 M01、新增 S11/S12。S01、S02 仍继承共享预制体原有注册。三个触发器绑定各自的任务、初见 Director、During 和 Over。任务栏启用目标文字，支线条目按行排列。 |
| Assets/Prefabs/Quest 下的 M01.asset、S11.asset、S12.asset | M01 保留现有标题，补充拜访两人的目标。两项支线配置背包键、显示名称、需求量和交付对象。 |
| Assets/Prefabs/Dialogue/L1_Chief 下的 L1_Chief_Start 5.asset、L1_Chief_During.asset、L1_Chief_Over.asset | 村长末句接取 M01。两份回访资源采用当前格式的文本、发言人和关闭方式。 |
| Assets/Prefabs/Dialogue/L1_Master1Boxing 下的 L1_Master1_Start6.asset、L1_Master1_During.asset、L1_Master1_Over.asset | 为 S11 接取启用重试，新增拳师进行中、完成后的节点和各自的 .meta。 |
| Assets/Prefabs/Dialogue/L1_Master2Sword 下的 L1_Master2_Start3.asset、L1_Master2_During.asset、L1_Master2_Over.asset | 为 S12 接取启用重试，新增剑师两份回访节点和各自的 .meta。 |
| [QuestManager.cs](../../Assets/Script/QuestSystem/QuestManager.cs) | 以唯一任务 ID 注册和枚举，跳过无效和重复注册。再次接取进行中的任务会保留进度和原条目，已完成的任务不能重新开启。 |
| [InventoryController.cs](../../Assets/Script/BagSystem/InventoryController.cs) | GetItemCount 只读汇总所有同名且数量为正的格子，能识别接任务前拾取的物品。 |
| [QuestUI.cs](../../Assets/Script/QuestSystem/QuestUI.cs)、[QuestItemUI.cs](../../Assets/Script/QuestSystem/QuestItemUI.cs) | 启用目标显示的面板渲染标题及目标文字。刷新时先隐藏旧条目，避免同一帧重复显示。 |
| [TimelineCondition.cs](../../Assets/Script/TimelineTools/TimelineCondition.cs) | 显式绑定 offeredQuest 的入口按任务状态选择对白。初见可重播，普通回访不消耗演出状态，背包数量在回访时读取。 |
| [DialogueManager.cs](../../Assets/Script/DialogueSystem/DialogueManager.cs)、[DialogueNode.cs](../../Assets/Script/DialogueSystem/DialogueNode.cs) | 增加独立回访入口及选项级的失败重试配置。现有 Timeline 对话延续原暂停和恢复逻辑，独立回访不会恢复旧 Director。 |

## 编译与兼容性

使用 Unity 6000.1.7f1 随附的 Roslyn 与项目 Bee 的 Editor、Windows Player 两套编译参数重编 Assembly-CSharp，两者均为 0 个错误。此项检查覆盖脚本编译，本轮未打包发布 Player。Level1 的五个任务资源、三组场景引用和六份回访节点均按 GUID 与 fileID 核对。

Level2 的六个、Level3 的五个 TimelineCondition 都使用原条件分支，两个关卡的场景文件均与任务开始时一致。Level2 的原列表包含两份相同的 S23，运行时只登记一次并记录警告。两关也引用正式 M01.asset，可以读取更新后的目标说明。两关现有任务 UI 保留原有单行标题。Level1 的商人、离港和两段授课 Director 均保留原轨道绑定。

## B2 交付接入点

B2 可以从两位师父“任务进行中、材料齐备”的回访接入一个明确的交付选项。玩家确认时再核对背包、执行一次交付和任务完成，随后播放 Level1 原有授课 Director。拳师为 Timeline_Main_L1_2(Back)，fileID 为 1735143400；剑师为 Timeline_Main_L1_3(Back)，fileID 为 808833722。B1 的回访仅显示提示。已有 UpdateQuestObjective 会写入共享 QuestData，并可能自动完成任务；B2 接入时需区分本局交付状态和任务资源中的定义。

## Play Mode 验证

测试使用 Unity 6000.1.7f1 隔离编辑器和独立 PlayerPrefs。启动前逐一比对本轮 24 个变动路径的 SHA-256。通过 Home 已绑定的 PLAY 按钮开局。为了能复测同一位置，将当前玩家移到真实触发区外再进入；物理系统确认 playerInRange 后才调用 E 对应的处理函数。对白等待逐字显示完成，再触发界面上已绑定的实际按钮。拾取由玩家碰撞触发。

| 场景或操作 | 实际观察 |
|---|---|
| 独立冷启动，先找村长 | 从 Home 点 PLAY 后空包直接进村长触发区，正常点击最后的 Back，无故障注入。仅 M01 为 InProgress，任务栏有且仅有 Be strong! 及拜访两位师父的目标。 |
| 村长初见、失败、恢复与回访 | 在测试副本里，仅在点击 Back 的调用期间临时移除运行时注册表的 M01，并在 finally 中恢复。界面显示 “Could not accept quest M01. Choose again to retry, or continue to leave.”。第一次用 Continue 离开后可再次进入整段初见；第二次保留在对话中，点同一个 Back 成功进入 InProgress。回访的发言人为 Chief，指引玩家去找两位师父。 |
| 三项任务 UI | M01、S11、S12 均为 InProgress，S01、S02 仍为 NotStarted。640×480 Game View 中三个任务各有一个活动条目，每条实际渲染为标题、目标两行。实测字形边界位于屏幕内，主线一行与两条支线互不遮挡。 |
| 空包回访 | Herran 分别显示 Luminseeds 0/5、Dreamshrooms 0/5，各缺 5。Kaelen 显示 Virelith 0/1，缺 1。 |
| 部分拾取与重复接受 | 实际拾取一颗种子、两株梦菇后回访，读到 1/5 和 2/5，分别缺 4 和 3。还分别验证了连续触发两次 Find Plants 的绑定回调，以及已有材料时再次调用 StartQuest(S11)。再次回访仍显示相同进度。 |
| 古剑齐备 | 触碰 Viking_Sword 后，Kaelen 显示 Virelith 1/1 与 “You have everything. Ready to deliver.”。 |
| 植物齐备 | 真实拾取关内全部十株植物后，Herran 显示 5/5、5/5 和可交付提示。再打开任务栏，两项支线均仍在进行中，背包保留五颗种子、五株梦菇及古剑。拳、剑 HUD 继续保持初始关闭状态。 |
| 返回 Home，再次 PLAY | 通过暂停菜单已有的 Home 按钮返回。旧局的三个任务仍为 InProgress。点 PLAY 之后，Level1 的五个注册任务均回到 NotStarted，背包与活动任务栏均为空。村长、两位师父均能再次从初见接取。 |
| 提前拾取 | 第二局先触碰 Luminseeds1 和 Viking_Sword，随后才分别接 S11、S12。Herran 第一次回访显示种子 1/5，Kaelen 第一次回访立即显示 Virelith 1/1 和可交付提示。 |
| Level2、Level3 旧入口 | 沿正常 LoadNextScene 顺序进入后两关。首次在 Level2 村长位置没有形成有效入区，保留了失败记录。重新进入真实触发区后，村长的 OK 接到 M02，S22 的 Got it. 接到 S22；在 Level3，M03 入口的 No... 接到 M03。三项均读回 InProgress。其余旧入口只核对了绑定，未逐一进行对话。 |

逐步的碰撞位置、点击的按钮、屏幕内文本范围、任务和包内快照可见[运行记录](play-mode.json)。两次 Quest M01 not found! 均来自上述故障注入。采集窗口内未记录 S11/S12 未注册、NullReferenceException、MissingReferenceException 或 C# 编译错误。验证结束时隔离编辑器已退出 Play Mode，活动场景为 Home，dirty=false。本轮未使用实体键盘或手柄做整关徒步复测，也未重跑 Tasks 004–005 的死亡复活和五页收集全套用例。
