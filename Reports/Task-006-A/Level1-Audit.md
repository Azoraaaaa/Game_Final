# Tide Whisperer · Level1 玩法与玩家体验审计

Task 006-A · Unity 6000.1.7f1 · `feature/game-flow-fix` 当前工作区。位置和绑定取自 Level1 实际场景、展开后的预制体实例及场景覆盖。本文采用四种证据标记：**【资产／代码】** 为可核对的配置或控制流，**【实测】** 为第 10 节记录的 Play Mode 结果，**【内容意图】** 为对白或描述支持的推断，**【待决定／待验证】** 为当前证据不能确定的事项。

## 1. 执行摘要

**取证范围。** 场景绑定与坐标来自 Unity 展开后的 Level1，包含初始隐藏对象。隔离副本与工作区的 Home、Level1、构建场景表及相关脚本、预制体、任务和 Timeline 等 764 个文件逐一对照，内容一致。Play Mode 使用独立的测试存档；没有打开或保存原工程的 Home。查找具体道具可直接看第 6 节，逐句对白见第 4 节，实际操作结果见第 10 节。

**【实测＋资产／代码】按剧情顺序，第一个断点是村长最后的 Back。** 从 Home 正常开局，走完村长的 10 次对白推进并选择 Back，M01 仍为 NotStarted。该按钮保存了 M01 参数，事件类型却是 None。再次拜访村长，实际出现拳师 Herran 的 Find Plants。这个断点阻止任务登记，玩家仍可探索。

**【实测】14 个初始拾取物全部可以取得。** 两张纸页点亮日志，十株植物、一把古剑和一个测试箱进入背包。带着足额道具返回两位师父，能看到回报对白与武器图标，但材料数量与注册任务状态均未改变。钱包为 0 时 Marro 仍说已付清 50 金。随后触发船边 17.6 秒的演出，结束时活动场景仍为 Level1。

| 内容 | 现有关卡能提供什么 | 中断位置 |
|---|---|---|
| 两位师父 | 十株植物和一把剑均有场景实体、图标和拾取脚本 | 接受按钮请求未注册的 S11/S12，回报也没有交付核验 |
| 背包与线索 | Tab 可调用背包，U 可调用日志。两张故事页独立于普通物品 | 普通物品接触拾取缺少提示；保护期、空格丢弃、满堆标记和部分物品效果都有可确认的边界问题 |
| Marro 和经济 | 船资有完整的接受、取消文本；ShopCanvas 配置了四件商品 | 船资对白不校验钱包，Level1 连到 Marro 的对话也不提供交易入口。敌人钱袋进入背包，无法给钱包入账 |
| 离港 | 船边有独立 E 触发区和一段约 17.6 秒的演出 | 结尾 Director 绑定相机及动画轨，没有加载 Level2 的信号或完成回调；本次只登记此边界 |

## 2. 台词所表达的关卡流程

**【内容意图】** 主角向村长追问父母之死。村长提及邪教与两位师父，因此内容支持先找村长，但没有证据规定两位师父的固定先后。Herran 要求五颗 Luminseeds 与五个 Dreamshrooms，回报教授 Fist of the Earth。Kaelen 要求从 Stormspire Peak 带回 Virelith，之后教授剑术。Marro 在码头开价 50 金，接受分支写有付款和上船的台词。关内两张故事页可补充本局日志，五个剧情入口均未以持有纸页为条件。材料是否必须消耗、50 金应如何取得、交易是否由 Marro 提供，尚待制作方决定。

## 3. 按当前入口游玩 Level1

以下路线按可定位的场景对象和运行逻辑编排。逐步实测的操作、辅助定位方式和失败位置另见第 10 节。世界坐标顺序为 X、Y、Z，地形图与全部拾取位置见第 6 节。

1. **从 Home 点 PLAY。** 新局进入 Level1，Player 1 的初摆点为 (167.765, 14.110, 99.988)。出生点附近有可碰拾的 TestItem 和名为 Home 的地图点。此处的 Home 是 Level1 内地图标记。山顶 cp1 和另一处 cp2 需触碰登记，二者坐标见第 6 节。
2. **按线索拜访村长。** 到 (36.360, 10.010, 113.251) 的剧情区，出现交互提示后按 E。等待逐字显示结束，再用获得焦点的继续或选项按钮推进。最后的 Back 不启动 M01。重访该区会在 M01 未完成时选拳师初见片段。
3. **找 Herran。** 拳师入口位于 (101.538, 14.000, 138.240)。Find Plants 尝试接受 S11；没有明确的拒绝任务选项。按台词可在第 6 节的十处坐标分别碰拾，再回原入口。当前回报只看 S11 是否尚未完成，因而可能提前播出。背包中没有对这位 NPC 的交付按钮。
4. **找 Kaelen。** 剑师入口位于 (37.010, 12.860, 64.940)。Find Sword 尝试接受 S12。山顶古剑位于 (169.723, 36.265, 212.537)，附近有 cp1 和三只狼。按内容应把剑带回 Kaelen。当前回报不验证背包、持剑情况或任务状态。两位师父各自的回报信号连到武器 HUD；实际可装备状态另见第 5 节。
5. **沿途检查背包与故事页。** 普通 Item 需要在保护期过后进入触发区，Tab 开包，选格查看，重复点击选中格尝试使用，右击丢一件。纸页 1 在 (35.020, 9.605, 131.640)，纸页 2 在 (191.740, 9.867, 141.230)，触碰后到 U 日志查看。
6. **找码头商人。** 从村长区域朝世界 +Z、稍向 −X，目标为 Marro 交互区 (25.260, 7.499, 275.588)。Spot1 地图点靠近码头，已经发现且满足地图传送条件时可作为定位参考。接受或取消报价只选不同台词，没有为船或离港区设置通行标记。Level1 的这段对话没有买卖选项。
7. **尝试离港。** 从 Marro 再向 +Z 约 20 个世界单位，到船旁的 TimeTrigger_Ending（根位置 28.140, 5.530, 296.030），进入 BoxCollider 后按 E。进入范围与按键是两个条件；触发一次后该状态即被消耗。导演轨道只驱动镜头及动画。【实测】进入触发区后，这段演出启动并结束，活动场景仍为 Level1。测试没有验证玩家能否沿栈桥徒步上船或在画面中随船移动。

### 剧情入口的场景绑定

| 场景入口及世界位置（根 Transform） | 状态与实际 Director，依状态索引排列 | 重访及分歧 |
|---|---|---|
| 村长 `TimeTrigger_Chief`，GO `1978269904`，条件 `1978269910`，触发 `1978269911`，约 (36.36, 10.01, 113.25) | 0 无条件、一次 → 村长开场 `2059938193`；1 要求 M01「未完成」、可重复 → 拳师**首次** `235737977`；2 要求 M01「已完成」、一次 → 剑师**首次** `1597447053` | 村长的 During/Over 文本没有进入上述两条 Director 绑定。M01 未开启也满足状态 1。完成态耗尽后没有更多状态。 |
| 拳师 Herran `TimeTrigger_Master1`，GO `1335095352`，条件 `1335095353`，触发 `1335095354`，约 (101.54, 14.00, 138.24) | 0 无条件、一次 → 初见 `235737977`；1 要求 S11「未完成」、一次 → 回报 `1735143400` | 没有材料数量检查。未注册的 S11 查询结果也是「未开始」，因此第二次可选中回报；播完两态后再次交互无可播项。村长复用同一首次 Director，但持有独立状态索引。 |
| 剑师 Kaelen `TimeTrigger_Master2`，GO `878036177`，条件 `878036178`，触发 `878036179`，约 (37.01, 12.86, 64.94) | 0 无条件、一次 → 初见 `1597447053`；1 无条件、一次 → 回报 `808833722` | 未检查 M01、S12 或背包里的 Sword；不交剑也可走第二态。两态耗尽后无后续。 |
| 码头商人 Marro `TimeTrigger_DockMerchant`，GO `1139858575`，条件 `1139858576`，触发 `1139858577`，约 (25.26, 7.50, 275.59) | 0 无条件、可重复 → 商人 `2106896845` | 每次仍从同一条 Timeline 开始。接受与取消均走文本分支；台词结束后没有支付或开放下个触发区的调用。【实测】先 Cancel、再访时仍从首句开始；这次 Accept → Go 可走通，两次结束钱包均为 0。 |
| 独立结尾 `TimeTrigger_Ending`，GO `75060949`，条件 `75060950`，触发 `75060951`，约 (28.14, 5.53, 296.03) | 0 无物品/任务门槛、一次 → 结尾 `841816330` | 与商人相距约 21 米（根位置），有自己独立的 BoxCollider `75060952`。从商人对话退出不会替玩家调用此触发区。该 Timeline 不含 DialogueClip。 |

**场景与代码**　五个入口都带启用的 `TimelineTrigger` 和 BoxCollider，`isChase=0`。玩家标签进入后显示 “Press E to Interact”，E 的按下沿才调用同物体 `TimelineCondition.TryPlayTimeline()`。剑师与商人的碰撞体在 YAML 中 `m_IsTrigger: 0`，`TimelineTrigger.Start` 会设为 true。实际进入请以 collider.bounds 为准，拳师和码头都有非零中心偏移。上表状态的 `requiredItemId` 全空，`hasPlayed` 初值全为 0。不可重复状态在请求播放时便前移，并不等待对话、任务或奖励成功；当前状态不满足时向后查找首个可播状态，失败再恢复索引。可重复状态不前移，直到该状态失去资格。即使填入物品 ID，当前 `HasRequiredItem` 也固定返回 false。[场景入口](<../../Assets/Scenes/Level1.unity#L1825>) · [触发器](<../../Assets/Script/TimelineTools/TimelineTrigger.cs#L12>) · [状态筛选](<../../Assets/Script/TimelineTools/TimelineCondition.cs#L20>)

**场景**　`Chief&Master` 是模型父物体（GO `1062240143`），其中 `villageHead`、`BoxingMaster`、`SwordMaster` 分别为 Prefab 实例 `1943355079`、`1452731671`、`1063317396`。码头剧情实际入口名称是 `TimeTrigger_DockMerchant`，对话自报发言人 Marro。另有 `VillagersNPC`（GO `1118119137`，Female1–5、Male1–4、Child1–2）和 `WalkingNPC`（GO `901280302`，`AISpawner #901280304` 的 AiToSpawn=6），以及有寻路组件的 Deer/Deer2；这些对象的存在不能证明它们各有任务或对话。关内还有 `LocationTrigger` 标记 Home、Chief、Master1、Master2、Sword、Spot1，E 用于发现地图传送点；它们与 TimelineTrigger 使用相同按键、不同组件和目的。Level1 的 NPC 入口没有直接的 `DialogueInteractor`/`TimelineInteractor`/`InteractionZone`/`QuestTrigger` 实例；Player Prefab 有通用射线 `PlayerInteraction #5843798197178797626`，不能据此给这四位 NPC 增加另一条已配置入口。[村长模型组](<../../Assets/Scenes/Level1.unity#L28798>) · [地图激活](<../../Assets/Script/MapController/LocationTrigger.cs>) · [射线交互](<../../Assets/Script/Interaction/PlayerInteraction.cs>)

**完整性**　Level1 序列化了 23 个 PlayableDirector。六个剧情 Director 合计 27 个有效 DialogueClip，统一绑定本场景 DialogueManager（组件 `1626025209`）；另一个是结尾。其余 16 个来自 `Assets/zhini/Timeline`，对应的父物体 Timeline1–Timeline16 初始关闭，这些资产均不含 `startingNode`。商人有四个额外的选项后继节点。因此下表共列 **31 个可达节点**，另列两份未绑定的村长旧资源。商店模板、Level2/3 对话不在 Level1 配好的这条图内。[Level1 对话管理器](<../../Assets/Scenes/Level1.unity#L48023>) · [另一个摄影机 Timeline 示例](<../../Assets/zhini/Timeline/Timeline14.playable>)

### Level1 实例化的全部 PlayableDirector

以下结果来自 Unity 展开场景。自动播放列是 playOnAwake 的配置，停用父物体下的 Director 在进入关卡时不播放。时长为该资产的本地秒数，停在对白时，实际耗时随玩家输入改变。

| GameObject | Timeline 资产 | 初始层级启用 / 自动播放 | 时长（秒） | 轨道及场景目标 |
|---|---|---|---:|---|
| Timeline | [Timeline](<../../Assets/zhini/Timeline/Timeline.playable>) | 否 / 是 | 7.58 | Cinemachine Track → 未指定 |
| Timeline2 | [Timeline2](<../../Assets/zhini/Timeline/Timeline2.playable>) | 否 / 是 | 8.88 | Cinemachine Track → 未指定 |
| Timeline3 | [Timeline3](<../../Assets/zhini/Timeline/Timeline3.playable>) | 否 / 是 | 11.20 | Cinemachine Track → 未指定 |
| Timeline4 | [Timeline4](<../../Assets/zhini/Timeline/Timeline4.playable>) | 否 / 是 | 7.27 | Cinemachine Track → 未指定 |
| Timeline5 | [Timeline5](<../../Assets/zhini/Timeline/Timeline5.playable>) | 否 / 是 | 10.88 | Cinemachine Track → 未指定 |
| Timeline6 | [Timeline6](<../../Assets/zhini/Timeline/Timeline6.playable>) | 否 / 是 | 6.78 | Cinemachine Track → 未指定 |
| Timeline7 | [Timeline7](<../../Assets/zhini/Timeline/Timeline7.playable>) | 否 / 是 | 7.92 | Cinemachine Track → 未指定 |
| Timeline8 | [Timeline8](<../../Assets/zhini/Timeline/Timeline8.playable>) | 否 / 是 | 8.62 | Cinemachine Track → 未指定 |
| Timeline9 | [Timeline9](<../../Assets/zhini/Timeline/Timeline9.playable>) | 否 / 是 | 6.55 | Cinemachine Track → 未指定 |
| Timeline10 | [Timeline10](<../../Assets/zhini/Timeline/Timeline10.playable>) | 否 / 是 | 5.53 | Cinemachine Track → 未指定 |
| Timeline11 | [Timeline11](<../../Assets/zhini/Timeline/Timeline11.playable>) | 否 / 是 | 7.67 | Cinemachine Track → 未指定 |
| Timeline12 | [Timeline12](<../../Assets/zhini/Timeline/Timeline12.playable>) | 否 / 是 | 11.95 | Cinemachine Track → 未指定 |
| Timeline13 | [Timeline13](<../../Assets/zhini/Timeline/Timeline13.playable>) | 否 / 是 | 6.48 | Cinemachine Track → 未指定 |
| Timeline14 | [Timeline14](<../../Assets/zhini/Timeline/Timeline14.playable>) | 否 / 是 | 10.55 | Cinemachine Track → 未指定 |
| Timeline15 | [Timeline15](<../../Assets/zhini/Timeline/Timeline15.playable>) | 否 / 是 | 7.07 | Cinemachine Track → 未指定 |
| Timeline16 | [Timeline16](<../../Assets/zhini/Timeline/Timeline16.playable>) | 否 / 是 | 6.25 | Cinemachine Track → 未指定 |
| Timeline_Main_L1_1 | [Timeline_Main_L1Timeline](<../../Assets/Timeline/Timeline_Main_L1Timeline.playable>) | 是 / 否 | 11.17 | Cinemachine Track → Main Camera；Dialogue Track → DialogueManager |
| Timeline_Main_L1_2 (Start) | [Timeline_Main_L1_2Timeline](<../../Assets/Timeline/Timeline_Main_L1_2Timeline.playable>) | 是 / 否 | 12.67 | Dialogue Track → DialogueManager；Cinemachine Track → Main Camera |
| Timeline_Main_L1_2(Back) | [Timeline_Main_L1_2(Back)Timeline](<../../Assets/Timeline/Timeline_Main_L1_2(Back)Timeline.playable>) | 是 / 否 | 9.90 | Cinemachine Track → Main Camera；Dialogue Track → DialogueManager；Signal Track → Fist |
| Timeline_Main_L1_3 (Start) | [Timeline_Main_L1_3Timeline](<../../Assets/Timeline/Timeline_Main_L1_3Timeline.playable>) | 是 / 否 | 8.00 | Dialogue Track → DialogueManager；Cinemachine Track → Main Camera |
| Timeline_Main_L1_3(Back) | [Timeline_Main_L1_3(Back)Timeline](<../../Assets/Timeline/Timeline_Main_L1_3(Back)Timeline.playable>) | 是 / 否 | 7.50 | Cinemachine Track → Main Camera；Dialogue Track → DialogueManager；Signal Track → Sword |
| Timeline_L1_DockMerchants | [Timeline_L1_DockMerchantsTimeline](<../../Assets/Timeline/Timeline_L1_DockMerchantsTimeline.playable>) | 是 / 否 | 13.02 | Cinemachine Track → Main Camera；Dialogue Track → DialogueManager |
| Timeline_L1_Ending | [Timeline_L1_EndingTimeline](<../../Assets/Timeline/Timeline_L1_EndingTimeline.playable>) | 是 / 否 | 17.60 | Cinemachine Track → Main Camera；Animation Track → boat；Animation Track (2) → CinemachineCamera |

【资产／代码】最后一条 Timeline 长 17.6 秒，Director 的包裹模式为 None，三条轨道分别绑定 Main Camera、boat、CinemachineCamera。它没有 Signal Track。TimelineManager.Play 播放指定 Director，未注册结束后调用 LoadNextScene 的逻辑。此处可核对演出内容、实际用到的关尾回调，以及第 10 节的活动场景观察。[结尾 Timeline](../../Assets/Timeline/Timeline_L1_EndingTimeline.playable) · [TimelineManager](../../Assets/Script/TimelineTools/TimelineManager.cs)

## 4. NPC 对话图与玩家选项

**代码**　Timeline clip 的 `DialogueBehaviour.ProcessFrame` 在权重大于零且本 clip 尚未触发时启动节点。DialogueManager 让 TimelineManager 暂停当前 Director，逐字符显示一句；中间句使用继续按钮，末句有选项时生成选项按钮，没选项时继续按钮负责结束该节点并恢复 Director。按钮获得 UI 焦点；键盘 Submit 与鼠标使用同一回调。一个节点结束后下一段通常来自 Timeline 的下一 clip。表中仅在确有 `nextNode` 引用时标为选项跳转。所有列出的节点主资源 fileID 均为 `11400000`，GUID 由各自同路径 .meta 唯一定位。时间是 Timeline 的本地秒数，已经按 `m_Start` 排序；玩家读字时暂停，因此不等于实际游戏经过的秒数。[对话 clip](<../../Assets/Script/DialogueSystem/DialogueBehaviour.cs#L16>) · [逐句与选项](<../../Assets/Script/DialogueSystem/DialogueManager.cs#L67>) · [暂停/恢复](<../../Assets/Script/TimelineTools/TimelineManager.cs#L37>)

【资产／代码】逐字显示每帧增加一个字符，完成后才显示并选择继续按钮或首个选项。场景 EventSystem 使用带 Submit 的输入模块；这一操作链支持键盘提交。表中按钮原文保留英文。真人盲走、实体按键与辅助测试的界限见第 10 节。

#### 村长 · [Timeline_Main_L1Timeline](<../../Assets/Timeline/Timeline_Main_L1Timeline.playable>)

| NPC | 对话节点 / 片内时间 | 发言人和实际台词 | 玩家选项 | Action | 任务 ID / 参数 | 后继节点 | 按绑定实际执行 |
|---|---|---|---|---|---|---|---|
| 村长 | [L1_Chief_Start](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start.asset>) · 5.55 s | **Chief**　Hello, Sophia. What brings you here? | 继续 | 结束节点 | — | 下一 clip [L1_Chief_Start 1](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 1.asset>) | 结束本节点，恢复 Director |
| 村长 | [L1_Chief_Start 1](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 1.asset>) · 6.47 s | **Ina**　I... I want to know what really happened to my parents.<br>**Sophia**　Who killed them? I want to make them pay. | 继续 | 结束节点 | — | 下一 clip [L1_Chief_Start 2](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 2.asset>) | 结束本节点，恢复 Director |
| 村长 | [L1_Chief_Start 2](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 2.asset>) · 7.33 s | **Chief**　That night... they came without warning. Followers of the dark cult.<br>**Chief**　Your parents fought bravely to protect you. They gave their lives so you could live. | 继续 | 结束节点 | — | 下一 clip [L1_Chief_Start 3](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 3.asset>) | 结束本节点，恢复 Director |
| 村长 | [L1_Chief_Start 3](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 3.asset>) · 8.17 s | **Ina**　Tell me who did it! I’ll hunt them down myself! | 继续 | 结束节点 | — | 下一 clip [L1_Chief_Start 4](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 4.asset>) | 结束本节点，恢复 Director |
| 村长 | [L1_Chief_Start 4](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 4.asset>) · 9.17 s | **Chief**　No, child. Not yet. You’re still too young… too untrained. Hatred may burn in your heart, but strength must guide your hand.<br>**Chief**　If you truly wish to walk this path, you must first seek out two masters— Herran, the warrior, and Kaelen, the mage.<br>**Chief**　They will teach you what I cannot. | 继续 | 结束节点 | — | 下一 clip [L1_Chief_Start 5](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 5.asset>) | 结束本节点，恢复 Director |
| 村长 | [L1_Chief_Start 5](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start 5.asset>) · 10.17 s | **Ina**　Then I’ll find them. I’ll become strong—no matter the cost. | Back | None | M01 | 返回当前 Timeline | 结束本节点，恢复 Director；M01 仍未开始 |

#### Herran 初见 · [Timeline_Main_L1_2Timeline](<../../Assets/Timeline/Timeline_Main_L1_2Timeline.playable>)

| NPC | 对话节点 / 片内时间 | 发言人和实际台词 | 玩家选项 | Action | 任务 ID / 参数 | 后继节点 | 按绑定实际执行 |
|---|---|---|---|---|---|---|---|
| Herran 初见 | [L1_Master1_Start1](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start1.asset>) · 5.93 s | **Master Herran**　So... the village girl comes knocking. What is it you seek, child? | 继续 | 结束节点 | — | 下一 clip [L1_Master1_Start2](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start2.asset>) | 结束本节点，恢复 Director |
| Herran 初见 | [L1_Master1_Start2](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start2.asset>) · 7.00 s | **Ina**　I want to become stronger. I need to fight. I need to know. | 继续 | 结束节点 | — | 下一 clip [L1_Master1_Start3](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start3.asset>) | 结束本节点，恢复 Director |
| Herran 初见 | [L1_Master1_Start3](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start3.asset>) · 8.07 s | **Master Herran**　Strength isn’t given—it’s earned.<br>**Master Herran**　You say you want to fight, but do you know what it means to carry that power? | 继续 | 结束节点 | — | 下一 clip [L1_Master1_Start4](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start4.asset>) | 结束本节点，恢复 Director |
| Herran 初见 | [L1_Master1_Start4](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start4.asset>) · 9.17 s | **Ina**　I’m not afraid. | 继续 | 结束节点 | — | 下一 clip [L1_Master1_Start5](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start5.asset>) | 结束本节点，恢复 Director |
| Herran 初见 | [L1_Master1_Start5](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start5.asset>) · 10.28 s | **Master Herran**　Good. Then let’s begin.<br>**Master Herran**　In the forest lie two rare plants—Luminseeds and Dreamshrooms. They grow only in the hidden corners of this land.<br>**Master Herran**　Bring me five of each. Let’s see if you have the will to find them. | 继续 | 结束节点 | — | 下一 clip [L1_Master1_Start6](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start6.asset>) | 结束本节点，恢复 Director |
| Herran 初见 | [L1_Master1_Start6](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Start6.asset>) · 11.55 s | **Ina**　I’ll be back soon. With all of them. | Find Plants | StartQuest | S11 | 返回当前 Timeline | 向未注册键请求；失败，对话仍结束 |

#### Herran 回报 · [Timeline_Main_L1_2(Back)Timeline](<../../Assets/Timeline/Timeline_Main_L1_2(Back)Timeline.playable>)

| NPC | 对话节点 / 片内时间 | 发言人和实际台词 | 玩家选项 | Action | 任务 ID / 参数 | 后继节点 | 按绑定实际执行 |
|---|---|---|---|---|---|---|---|
| Herran 回报 | [L1_Master1_Back1](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Back1.asset>) · 6.03 s | **Ina**　I found them—all ten. It wasn’t easy, but I did it. | 继续 | 结束节点 | — | 下一 clip [L1_Master1_Back2](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Back2.asset>) | 结束本节点，恢复 Director |
| Herran 回报 | [L1_Master1_Back2](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Back2.asset>) · 6.98 s | **Master Herran**　Hahah... you're more stubborn than you look.<br>**Master Herran**　That’s good. You’ll need it. | 继续 | 结束节点 | — | 下一 clip [L1_Master1_Back3](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Back3.asset>) | 结束本节点，恢复 Director |
| Herran 回报 | [L1_Master1_Back3](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Back3.asset>) · 8.00 s | **Ina**　So… now will you teach me? | 继续 | 结束节点 | — | 下一 clip [L1_Master1_Back4](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Back4.asset>) | 结束本节点，恢复 Director |
| Herran 回报 | [L1_Master1_Back4](<../../Assets/Prefabs/Dialogue/L1_Master1Boxing/L1_Master1_Back4.asset>) · 8.93 s | **Master Herran**　Now… let me show you what you’ve earned.<br>**Master Herran**　This is the Fist of the Earth.<br>It strikes not with anger, but with control.<br>**Master Herran**　When your mind is clear, your enemies will fall before you.<br>**Master Herran**　Use it well. Your journey is only just beginning. | Back | None | — | 返回当前 Timeline | 结束本节点，恢复 Director |

#### Kaelen 初见 · [Timeline_Main_L1_3Timeline](<../../Assets/Timeline/Timeline_Main_L1_3Timeline.playable>)

| NPC | 对话节点 / 片内时间 | 发言人和实际台词 | 玩家选项 | Action | 任务 ID / 参数 | 后继节点 | 按绑定实际执行 |
|---|---|---|---|---|---|---|---|
| Kaelen 初见 | [L1_Master2_Start1](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Start1.asset>) · 5.00 s | **Master Kaelen**　So… you’ve come. I’ve heard of you—Ina, the orphan of the fire night. | 继续 | 结束节点 | — | 下一 clip [L1_Master2_Start2](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Start2.asset>) | 结束本节点，恢复 Director |
| Kaelen 初见 | [L1_Master2_Start2](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Start2.asset>) · 6.00 s | **Ina**　I need to learn the way of the sword. The village elder said you could help me. | 继续 | 结束节点 | — | 下一 clip [L1_Master2_Start3](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Start3.asset>) | 结束本节点，恢复 Director |
| Kaelen 初见 | [L1_Master2_Start3](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Start3.asset>) · 7.02 s | **Master Kaelen**　Help? No. A sword does not help. It chooses.<br>**Master Kaelen**　Before I teach you anything, there is something you must prove.<br>**Master Kaelen**　High above this land, in the cliffs of Stormspire Peak, lies an ancient blade—Virelith.<br>**Master Kaelen**　It has waited for someone with a steady heart and unshaking hands.<br>**Master Kaelen**　Bring it to me. If the blade chooses you… so will I. | Find Sword | StartQuest | S12 | 返回当前 Timeline | 向未注册键请求；失败，对话仍结束 |

#### Kaelen 回报 · [Timeline_Main_L1_3(Back)Timeline](<../../Assets/Timeline/Timeline_Main_L1_3(Back)Timeline.playable>)

| NPC | 对话节点 / 片内时间 | 发言人和实际台词 | 玩家选项 | Action | 任务 ID / 参数 | 后继节点 | 按绑定实际执行 |
|---|---|---|---|---|---|---|---|
| Kaelen 回报 | [L1_Master2_Back1](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Back1.asset>) · 5.57 s | **Master Kaelen**　You return... and you carry Virelith.<br>**Master Kaelen**　Impressive. Many have tried. They were not ready. But you... perhaps you are. | 继续 | 结束节点 | — | 下一 clip [L1_Master2_Back2](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Back2.asset>) | 结束本节点，恢复 Director |
| Kaelen 回报 | [L1_Master2_Back2](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Back2.asset>) · 6.02 s | **Ina**　So… now you’ll teach me? | 继续 | 结束节点 | — | 下一 clip [L1_Master2_Back3](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Back3.asset>) | 结束本节点，恢复 Director |
| Kaelen 回报 | [L1_Master2_Back3](<../../Assets/Prefabs/Dialogue/L1_Master2Sword/L1_Master2_Back3.asset>) · 6.50 s | **Master Kaelen**　Good. You are ready.<br>**Master Kaelen**　"A sword is not swung with strength. It is guided with intention. Let it move like wind—strike like lightning."<br>**Master Kaelen**　Take this knowledge. Let your blade speak for you. | Back | None | — | 返回当前 Timeline | 结束本节点，恢复 Director |

#### Marro · [Timeline_L1_DockMerchantsTimeline](<../../Assets/Timeline/Timeline_L1_DockMerchantsTimeline.playable>)

| NPC | 对话节点 / 片内时间 | 发言人和实际台词 | 玩家选项 | Action | 任务 ID / 参数 | 后继节点 | 按绑定实际执行 |
|---|---|---|---|---|---|---|---|
| Marro | [L1_Start1](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start1.asset>) · 6.03 s | **Marro**　So... you’re the girl the whole island whispers about. | 继续 | 结束节点 | — | 下一 clip [L1_Start2](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start2.asset>) | 结束本节点，恢复 Director |
| Marro | [L1_Start2](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start2.asset>) · 7.00 s | **Ina**　I need passage. | 继续 | 结束节点 | — | 下一 clip [L1_Start3](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start3.asset>) | 结束本节点，恢复 Director |
| Marro | [L1_Start3](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start3.asset>) · 7.97 s | **Marro**　Urgent always comes with a price, kid. This boat doesn’t sail on hopes and dreams—it runs on coin. | 继续 | 结束节点 | — | 下一 clip [L1_Start4](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start4.asset>) | 结束本节点，恢复 Director |
| Marro | [L1_Start4](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start4.asset>) · 9.02 s | **Ina**　How much? | 继续 | 结束节点 | — | 下一 clip [L1_Start5](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start5.asset>) | 结束本节点，恢复 Director |
| Marro | [L1_Start5](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start5.asset>) · 9.98 s | **Marro**　Fifty gold coins.<br>No haggling. No favors. No tales of destiny. | Accept | None | — | [Accept](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/Accept.asset>) | 进入指定文本 |
| Marro | [L1_Start5](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start5.asset>) · 9.98 s | 同上 | Cancel | None | — | [Cancel](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/Cancel.asset>) | 进入指定文本 |
| Marro | [Accept](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/Accept.asset>) · 选项直达 | **Ina**　Here. Fifty gold. Now take me across. | Go | None | — | [Accept2](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/Accept2.asset>) | 进入指定文本 |
| Marro | [Cancel](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/Cancel.asset>) · 选项直达 | **Ina**　I… I don’t have enough yet. | Back | None | — | [Cancel2](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/Cancel2.asset>) | 进入指定文本 |
| Marro | [Accept2](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/Accept2.asset>) · 选项直达 | **Marro**　Very well. Get aboard.<br>**Marro**　No turning back once we set off. | 继续 | 结束节点 | — | 返回当前 Timeline | 结束本节点，恢复 Director |
| Marro | [Cancel2](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/Cancel2.asset>) · 选项直达 | **Marro**　Then come back when you do.<br>**Marro**　The sea waits for no one—but I might. | 继续 | 结束节点 | — | 返回当前 Timeline | 结束本节点，恢复 Director |

### 两个未接入的村长节点

| 文件（fileID 11400000） | 旧字段 speakerName / sentence | 引用和兼容性 |
|---|---|---|
| [L1_Chief_During.asset](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_During.asset#L15>) | Master / You need to find... | 六条对话 Timeline 的 clip 和可达选项均未引用。没有 sentences 或 speakerNames 字段。 |
| [L1_Chief_Over.asset](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Over.asset#L15>) | Master / You did it! | 同上。当前 DialogueNode 的旧名是 C# 属性，PlayNextSentence 实际读取字段 sentences；将旧文件直接接入不能保证显示旧字段里的文本。 |

## 5. 任务依赖、交付与技能

| 任务键 | 当前 Level1 运行注册来源 | 剧情发起点与结果 |
|---|---|---|
| M01 | 实例 `2079223919` 继承 [Quest Manager.prefab](<../../Assets/Prefabs/UI/Manager/Quest Manager.prefab#L51>) 的 `allQuests`。实际条目是 [quest1.asset](<../../Assets/Prefabs/Quest/quest1.asset#L15>)，名为 **beat the boss**。另有同 ID 的 [M01.asset](<../../Assets/Prefabs/Quest/M01.asset#L15>)，标题 **Be strong!**，未被 L1 的注册表选中。 | 村长 `L1_Chief_Start 5` 的 Back 把 M01 写在 stringParameter，但 eventType=0；不会调用 StartQuest。村长后两态仅检查 Completed。场景另带测试组件 `SimpleQuestTester #1176622257`，配置 M01、isCompleted=0；这不构成玩家可达的任务完成动作。 |
| S11 | 剧情资源 [S11.asset](<../../Assets/Prefabs/Quest/S11.asset#L15>)，标题 **Collect Luminseeds and Dreamshrooms**，不在注册表。数据库三个实际键为 M01、S01、S02。 | 拳师 Find Plants 为 eventType=5、参数 S11。StartQuest 返回 false 并记录 `Quest S11 not found!`。对话代码未使用该布尔返回值，按无后继分支结束。回报只要求此键**不为 Completed**。 |
| S12 | 剧情资源 [S12.asset](<../../Assets/Prefabs/Quest/S12.asset#L15>)，标题 **Find the Sword**，不在注册表。 | 剑师 Find Sword 为 eventType=5、参数 S12；记录 `Quest S12 not found!` 后对话仍结束。回报没有任务或物品条件。 |
| S01、S02 | 实际注册的两个不同键为 [SideQuest1.asset](<../../Assets/Prefabs/Quest/SideQuest1.asset#L15>)（**sidle quest1**）和 [SideQuest2.asset](<../../Assets/Prefabs/Quest/SideQuest2.asset#L15>)（**Side Quest 02**）。 | 两个师父的对白和触发器没有使用 S01/S02。代码以字符串键精确查表，没有 S11→S01 或 S12→S02 的别名映射。这两项注册内容在本关均没有玩家可达的接受选项。 |

**资产与代码**　这六份相关 QuestData 的先决条件、objectives 和 itemRewards 都空，金币及经验均为零。S11/S12 资源的 `questType=0`（枚举 Main），已注册的 S01/S02 为 1（Side）。QuestManager 初始化只枚举注册列表，不自动扫描资产。未知 ID 查询返回 `NotStarted`，因此要区分「没注册」与「有注册但尚未接受」须同时检查 allQuests 和 StartQuest 返回值。UpdateQuestObjective 只更新**已注册、InProgress 且匹配 objectiveID**的条目；空目标列表不会使这些物品拾取自动完成任务。CompleteQuest 可以被外部代码直接调用，GiveQuestRewards 只记日志。没有发现村长或师父的 Level1 正常按钮、信号或拾取脚本调用上述剧情目标更新、物品消耗、给钱或 CompleteQuest。[Level1 注册实例](<../../Assets/Scenes/Level1.unity#L61203>) · [QuestManager 查询与更新](<../../Assets/Script/QuestSystem/QuestManager.cs#L31>) · [测试组件](<../../Assets/Scenes/Level1.unity#L33470>)

**内容意图与对应物件**　Herran 要求五个 Luminseeds、五个 Dreamshrooms，回报称“all ten”并授予 Fist of the Earth；Kaelen 要求前往 Stormspire Peak 带回 Virelith。Level1 有 **5 个 `itemName=Luminseeds`、5 个 `itemName=Dreamshroom`、1 个 `itemName=Sword`**，各 quantity=1、pickupDelay=1 秒。种子组件 fileID 为 `1426371001/1776114403/1863075698/1949946231/2067097598`；蘑菇为 `1220986685/1431399821/1698840912/1866181637/2008609663`；场景 `Viking_Sword` 的 Item 为 `3469287836956880649`。拾取延时后与 Player 标签碰撞，走 InventoryController.AddItem；装完销毁物件，有余量则保留。物品和目标在文字上吻合，但拾取代码没有提交 QuestObjective，NPC 回报也不检查或扣除这些物品。剑的包内键是 Sword，Virelith 是对白专名。HUD 的 Sword 图标和可拾取的 Viking_Sword 也分别属于两个不同 GameObject。[剑物件](<../../Assets/Scenes/Level1.unity#L75151>) · [Item.OnTriggerEnter](<../../Assets/Script/BagSystem/Item.cs#L32>)

**技能和装备**　拳师回报 Timeline 在 9.9s 发出 `OnTimelineEndSignal`（emitter `-8793803037333455960`）；Director `1735143400` 的 SignalTrack `-558946109620179041` 指向 `Fist` 接收器 `635839171`，调用场景组件 `1335095357` 的 FistTrigger.hasLearned，显示 HUD 目标 `323444977`。剑师回报在 7.5s 发出同一 SignalAsset（emitter `3759208950344041783`）；Director `808833722` 绑定 Track `-1857187157657198881` → `Sword` 接收器 `576427394` → SwordTrigger `878036182`.hasLearned → HUD 目标 `323444976`。两个目标实际是 WeaponCanvas prefab 实例内对应子物体，Level1 的初始 activeSelf 均覆盖为 0。两种 hasLearned 均仅执行 SetActive(true)。这两条接收器没有装备解锁、物品授予或任务完成回调。[拳信号](<../../Assets/Scenes/Level1.unity#L17080>) · [剑信号](<../../Assets/Scenes/Level1.unity#L15155>) · [HUD 覆盖](<../../Assets/Scenes/Level1.unity#L8469>) · [FistTrigger](<../../Assets/Script/WeaponSystem/FistTrigger.cs#L17>) · [SwordTrigger](<../../Assets/Script/WeaponSystem/SwordTrigger.cs#L17>)

**实际装备资格**　PlayerController.SwitchWeaponTo 读取每个 Weapon.isUnlocked。Level1 实例覆盖五个槽位引用：0 拳 `844834260`，1 剑 `1348095485`，2 弓 `1478855569`，3 投掷 `790980187`，4 魔法 `400701368`。对应配置中四个管理器 prefab 及本地投掷组件均为 `isUnlocked: 1`。小键盘 1–5 的装备入口与 NPC 的 HUD 开关独立。【实测】新局五种武器的 isUnlocked 均为 true，拳、剑图标的引用均报告初始关闭，分别在各自回报演出后启用。五种攻击未逐一做操作测试。文本还有两个本地化/设定问题：村长称呼 Sophia、女主行内署名在 Ina/Sophia 之间变化；村长介绍 Kaelen 为 mage，后续实际对白和 HUD 引导为剑术。需制作方确认意图。[五个槽位](<../../Assets/Scenes/Level1.unity#L87582>) · [装备判断](<../../Assets/Script/PlayerController/PlayerController.cs#L207>) · [拳配置](<../../Assets/Prefabs/FistManager.prefab#L63>) · [剑配置](<../../Assets/Prefabs/SwordManager.prefab#L64>)

**渡海选择**　Marro 开价 50，Accept→Accept→Go→Accept2 和 Cancel→Cancel→Back→Cancel2 的全部选择都为 eventType=0。没有读余额、扣 50、余额不足提示、设置支付标志、调用 BoardBoat、启用 Ending 触发器或 LoadNextScene。取消对白“钱不够”也是玩家可任意选择的文本分支，不是余额检查。Level1 巡查到了 Boat 组件（场景 `Boat` 物体约第 72678 行）；DockingPoint 的通用 E 上下船逻辑不能单凭脚本存在视为这里已经绑定；Level1 场景直接组件与项目 prefab 中均未找到 DockingPoint 实例。【实测】领取口头放行后，另行进入终点触发区才启动演出；结束时活动场景为 Level1。[商人分支](<../../Assets/Prefabs/Dialogue/L1_DockMerchant/L1_Start5.asset>) · [选择事件分派](<../../Assets/Script/DialogueSystem/DialogueManager.cs#L175>) · [Ending Director](<../../Assets/Scenes/Level1.unity#L22924>)

## 6. Level1 的拾取物与世界坐标

![Level1 拾取物、交互点与码头、山顶局部位置](Level1-map.png)

**场景与序列化证据。** 在独立 Unity 6000.1.7f1 编辑器中展开 Level1 的全部根和子物体，包含 inactive 对象。表中 X、Y、Z 是 Transform 的世界坐标，保留三位小数；碰撞体的尺寸与中心是组件本地值。图只绘制 X、Z 平面，坐标线不表示地面高度或实际可步行路径。实测结果见 Play Mode 记录。

场景里有 **12 个带普通 Item 的初始对象、2 张故事页**，下表各一个，全部 activeInHierarchy 为 true。这十四个拾取物的根标签均为 Untagged；玩家碰撞体需要 Player 标签。Item 使用区分大小写的 itemName 做数据库匹配，未定义另一个游戏物品 ID。表内明确区分背包键、故事页序号与图中标记。

| 图中标记 | 关卡 GameObject | 背包键或页序 | 初始世界坐标 (X, Y, Z) | 来源／碰撞组 | 任务关系 |
|---|---|---|---|---|---|
| L1 | `Luminseeds1` | Luminseeds | (113.478, 13.326, 91.299) | 种子 L | 拳师台词要求 5 个 |
| L2 | `Luminseeds2` | Luminseeds | (46.780, 10.409, 21.840) | 种子 L | 拳师台词要求 5 个 |
| L3 | `Luminseeds3` | Luminseeds | (40.970, 10.061, 177.674) | 种子 L | 拳师台词要求 5 个 |
| L4 | `Luminseeds4` | Luminseeds | (219.087, 15.107, 182.668) | 种子 L | 拳师台词要求 5 个 |
| L5 | `Luminseeds5` | Luminseeds | (197.310, 9.939, 132.870) | 种子 L | 拳师台词要求 5 个 |
| D1 | `Dreamshroom1` | Dreamshroom | (80.560, 14.387, 72.181) | 梦菇 D | 拳师台词要求 5 个 |
| D2 | `Dreamshroom2` | Dreamshroom | (115.295, 14.809, 191.700) | 梦菇 D | 拳师台词要求 5 个 |
| D3 | `Dreamshroom3` | Dreamshroom | (56.440, 9.850, 210.330) | 梦菇 D | 拳师台词要求 5 个 |
| D4 | `Dreamshroom4` | Dreamshroom | (267.720, 19.160, 180.670) | 梦菇 D | 拳师台词要求 5 个 |
| D5 | `Dreamshroom5` | Dreamshroom | (41.809, 10.218, 101.387) | 梦菇 D | 拳师台词要求 5 个 |
| 古剑 | `Viking_Sword` | Sword | (169.723, 36.265, 212.537) | 古剑 S | 剑师台词中的 Virelith |
| 测试箱 | `TestItem` | Test | (163.569, 13.999, 93.655) | 箱 T | 未发现 Level1 任务引用 |
| 页 1 | `paper` | 故事页 1 | (35.020, 9.605, 131.640) | 纸 P | 计入本局五页 |
| 页 2 | `paper (1)` | 故事页 2 | (191.740, 9.867, 141.230) | 纸 P | 计入本局五页 |

**场景与代码证据。** 拳师台词同时要求两种植物各五个；地图每种刚好五个。剑的背包键是 Sword，Virelith 仅出现在台词。现有任务登记和回访逻辑没有把这些拾取计入目标，也没有检查或扣除持有量。两张故事页走各自的 Story1、Story2 脚本，不占用背包，以编号写入 StoryManager；在已检查的 Level1 任务和离场条件中均未引用这些编号。

| 碰撞组 | Unity 的预制体或场景来源 | 根 BoxCollider 的本地尺寸；本地中心（约） | 拾取行为 |
|---|---|---|---|
| 种子 L | 五个同源 FBX 模型实例 `Assets/zhini/magical things/flural-dragon-egg/source/Coolegg.fbx`；Level1 配置 Item | (0.020, 0.016, 0.043)；(0.0023, 0.0003, 0.0206)。根缩放约 20.129 | 数量 1；Item 开始后等待 1 秒游戏时间，随后进入触发器加入背包 |
| 梦菇 D | 五个同源 FBX 模型实例 `Assets/zhini/magical things/magic-mushroom-cluster/source/SM_MagicMushroom.fbx`；Level1 配置 Item | (0.071, 0.083, 0.094)；(0.0007, 0.0415, −0.0055)。缩放约 8 | 同种子 |
| 古剑 S | `Environment/Area4_Mountain/Viking_Sword` 的拾取根是场景本地对象。项目另有 Viking_Sword.prefab，Unity 对此拾取根返回空预制体路径 | (0.264, 1.000, 0.078)；(0, 0.5, 0)。缩放 1.2 | 同种子；角色通过背包获得一把任务物品 |
| 箱 T | `Assets/Prefabs/TestItem.prefab`；根有启用重力的动态 Rigidbody；【实测】拾取前仍在表列坐标 | (1, 1, 1)；(0, 0, 0)。子物体 SM_Chest_01、SM_Chest_lid_01 另有 6 个启用的非 Trigger 凸 MeshCollider | 同种子；实际加入名为 Test、描述为 A box! 的物品 |
| 纸 P | 两个拾取根都是场景本地对象，无对应根预制体；分别挂 Story1、Story2 | (2.782, 2.013, 0.064)；(0, −0.9993, 0.0319)。缩放约 0.252 | 玩家进入就标记该页并移除纸页；没有 Item 的 1 秒延迟 |

序列化交叉核对可用以下 GUID。 `Assets/Items/Luminseeds.asset` 为 `ee081ecbe886f3541af3ae3232e79b77`，`Dreamshroom.asset` 为 `9bbfc5b36a74a2644974836adf47c3b5`，`Sword.asset` 为 `88ef90dbe21473c42afe257945555dec`。TestItem 的预制体为 `158c5096be891a84baf1b7e2c91db2b0`；种子与梦菇 FBX GUID 分别为 `368d312bbfd68054fb73996b2ea56f7a`、`ca122bb02ceaa8547b5a18602ae4260c`。位于场景文件本身的拾取根可按 fileID 查找，古剑为 `919132148648819223`，两张纸页为 `8305444883936509551` 与 `1675278013`。

五组拾取根的 BoxCollider 全部 enabled=true、isTrigger=true。两种植物的本地中心在不同模型实例上有微小浮点差，以上四位小数覆盖其差异。普通 Item 入包后，剩余数量为零才移除对象，否则将未容纳的数量留在地面。[Item.cs](<../../Assets/Script/BagSystem/Item.cs#L26>) · [Story1.cs](<../../Assets/Script/StorySystem/Story1.cs#L5>) · [Story2.cs](<../../Assets/Script/StorySystem/Story2.cs#L5>)

### 山顶的狼、掉落物和宝箱

**场景与代码证据。** 山顶的三个狼预制体均为 `Assets/Enemy/Prefab/Enemy(wolf).prefab`。带 EnemyHealthController 的子对象名都是 Capsule，初始坐标依次为 (159.807, 31.921, 231.116)、(156.506, 32.796, 229.390)、(167.227, 31.036, 231.480)。三者绑定相同的两个掉落预制体，初始时地面没有 Meat 或 Money。

| 背包键 | 生成体来源／每只狼掉落 | Collider／根刚体 | 生成位置和用途 |
|---|---|---|---|
| Meat | `Assets/EnemyDrop/meat.prefab`，meat(Clone) ×1，内含 1 | Sphere trigger，已启用；本地半径 0.7，中心 (0,0,0)，缩放 0.5；运动学刚体，无重力 | Instantiation 位置为死亡时 Capsule 的世界位置加 (0,0.5,0)。经过 1 秒拾取保护期后，由玩家再次接触拾取。未发现 Level1 任务交付绑定 |
| Money | `Assets/EnemyDrop/money_bag.prefab`，money_bag(Clone) ×1，内含 6 | Sphere trigger，已启用；本地半径 0.001562，中心约 (0.000130, −0.000077, −0.000630)，缩放 300；运动学刚体，无重力 | 位置为死亡时 Capsule 的世界位置加 (0.5,0.5,0)。接触后进入背包 Money 堆栈，钱包不随该入口增加 |

死亡位置取决于当时的狼位置，没有固定的掉落世界坐标。TryDropItem 按掉落列表逐项生成，当前实现没有读取 dropChance；按三只初始狼的列表合计可生成 3 单位 Meat 与 18 单位 Money。物品的运行时实例 ID 由 Unity 分配。[EnemyHealthController.cs](<../../Assets/Script/Enemy/EnemyHealthController.cs#L73>) · [money_bag.prefab](<../../Assets/EnemyDrop/money_bag.prefab#L105>) · [meat.prefab](<../../Assets/EnemyDrop/meat.prefab#L99>)

另有场景宝箱 `Treasure`，位置 (263.404, 19.519, 187.026)，初始启用，来源 `Assets/Prefabs/Treasure.prefab`。根在 layer 9，使用实体 BoxCollider，大小 (1,1,1)，中心 (0,0.5,0)。玩家预制体上的 PlayerInteraction 向前射线检测，射程 15，层掩码 512，按 E 调用 Interact。宝箱只记录一次 isOpened，播放 Open 动画、粒子和声音；没有生成、入包、接任务或发钱调用。与出生点附近能直接捡起来的 TestItem 分别标在图上。【待验证】本轮没有对 Treasure 做面向宝箱按 E 的射线或提示可见性测试。[TreasureChest.cs](<../../Assets/Script/Interaction/TreasureChest.cs#L90>) · [Player 1.prefab](<../../Assets/Prefabs/Player 1.prefab#L2712>)

Level1 的完整层级含停用对象在内，没有带 gem01–gem04 标签的实例。TagManager 中注册了这些标签；这只说明项目可使用它们。当前关卡不可给出宝石的初摆位置或把它列为拳师材料。

### 出生、检查点、地图点与 NPC 触发区

**场景与代码证据。** 新局 Player 1 的根位置为 (167.765, 14.110, 99.988)。山顶检查点 cp1 (170.280, 35.000, 215.660)；cp2 位于 (108.006, 12.019, 165.299)。两者来自 `Assets/Prefabs/CheckPoint 1 1.prefab`，用 Player 触碰进入的 Box trigger 写 Level1_cp。与地图上按 E 解锁的位置是两套组件。[CheckPoint.cs](<../../Assets/Script/CheckPoint/CheckPoint.cs#L30>)

| 可交互位置 | 世界坐标 (X,Y,Z) | 交互提示与对象 |
|---|---|---|
| `TimeTrigger_Chief` | (36.360, 10.010, 113.251) | 按 E 开村长的 Timeline 条件机 |
| `TimeTrigger_Master1` | (101.538, 14.000, 138.240) | 按 E 开拳师的条件机 |
| `TimeTrigger_Master2` | (37.010, 12.860, 64.940) | 按 E 开剑师的条件机 |
| `TimeTrigger_DockMerchant` | (25.260, 7.499, 275.588) | 按 E 开 Marro 船资对话 |
| `boat` | (28.150, 7.880, 293.620) | Boat 的根；BoxCollider 禁用；场内没有 DockingPoint 组件 |
| `TimeTrigger_Ending` | (28.140, 5.530, 296.030) | 独立结尾触发区；与 Marro、船体、Spot1 地图点分别放置 |

五个 TimeTrigger 根都启用。剑师与 Marro 的 BoxCollider 在磁盘上 isTrigger=false，其余三个为 true；TimelineTrigger.Start 会将它们统一设为 trigger。离港区 BoxCollider 本地大小 (16.663, 9.547, 8.699)，中心 (1.325, 4.274, −3.849)。图中绘制根位置，实际触发以碰撞体为准。[TimelineTrigger.cs](<../../Assets/Script/TimelineTools/TimelineTrigger.cs#L11>)

**地图导航。** 从村长区域到码头方向为世界 +Z、略向 −X。先到 Marro，随后往 +Z 约 20 单位到船和结束触发区。两点距离是空间定位，用来找目标；地面路径长度、可行走地形和从头徒步的时间未测。

| 地图点 ID | 区域 GameObject | 初始世界位置 (X,Y,Z) |
|---|---|---|
| `Home` | `TriggerArea_Home` | (167.074, 15.468, 100.298) |
| `Chief` | `TriggerArea_Chief` | (33.560, 11.230, 118.740) |
| `Master1` | `TriggerArea_Master1` | (41.340, 13.060, 59.960) |
| `Master2` | `TriggerArea_Master2` | (105.630, 15.230, 122.370) |
| `Sword` | `TriggerArea_Sword` | (169.980, 35.260, 214.740) |
| `Spot1` | `TriggerArea_Spot1` | (28.270, 9.570, 289.470) |

LocationTrigger 检测进入范围和 E，记录 discoveredLocations。注意地图点 Master1 靠近剑师 TimeTrigger_Master2，地图点 Master2 靠近拳师 TimeTrigger_Master1。坐标证明编号与附近 NPC 区不一致；这些传送点应叫什么名称仍需设计确认。[LocationTrigger.cs](<../../Assets/Script/MapController/LocationTrigger.cs#L28>)

**场景与代码证据。** 村中还能遇到背景行人。场景的 WalkingNPC（fileID 901280302）有 184 个路径子节点，启用的 AISpawner 配置 AiToSpawn=6，从 11 个 Female、Male、Child 村民外形中随机选取，最初生成位置随随机路径节点改变。VillagersNPC 下还摆有对应外形的实例。检查这组预制体未发现与四位剧情人物等价的 DialogueInteractor、TimelineTrigger 或 TimelineCondition 绑定，故无法给普通行人列出固定会话或任务。场景可重复的定位依据是前表的具名交互区。[Level1.unity](<../../Assets/Scenes/Level1.unity#L24816>) · [AISpawner.cs](<../../Assets/Script/AI Character/Prefab/AISpawner.cs#L22>)

## 7. Level1 物品与背包目录

**【资产】计数口径。** Level1 打开时，Unity 展开实例与场景覆盖后可见 12 个带 `Item` 的地面对象，包含 5 株 Dreamshroom、5 份 Luminseeds、1 把 Sword 和 1 个 Test。另外两张纸使用专用故事触发器。三只狼携带死亡掉落配置，物品尚未生成。下表的“0”表示开局地面没有该物品。具体坐标、碰撞体和物理拾取结果见位置表与实测章节。背包有 42 个空槽，每槽上限 99。每种已入槽物品都可右击丢单件；没有任何物品具备售价或出售入口。纸页直接写入故事状态，不进入格子。依据为 `Assets/Prefabs/InventoryCanvas.prefab:17497`、`Assets/Scenes/Level1.unity:41925` 及 Unity 展开场景的取样。

**【代码＋资产】ID 与显示资料。** 背包的匹配键是区分大小写的 `itemName`。下表第一列同时给出物品名和背包 ID；四个商店编号只给价格数组寻址。ItemSO 自身仅保存名称、枚举与数值，不保存图标或说明。入槽时的 Sprite 和描述取自具体拾取物或商品按钮。“无 L1 绑定”表示在本关没有提供这两项资料的来源。商店及敌人图标中的编号属于 `Assets/UI_LYYYYYY/InlineIcons.png` 的子 Sprite。依据为 `Assets/Script/BagSystem/ItemSO.cs:8`、`InventoryController.cs:47`、`ItemSlot.cs:35`、`Assets/Prefabs/ShopCanvas.prefab:362`。

| 物品名 / 背包 ID | 地面初始数量；其他来源 | L1 图标；说明或含义 | 当前使用效果与任务关联 |
|---|---|---|---|
| Bomb Skill | 0；仅在本关使用表 | 无 L1 绑定 | `statToChange=none`，使用返回 false。代码虽有 BombThrow 分支，该资产没有选择它；无 L1 交付绑定 |
| Bread | 0；商店配置 #1 | InlineIcons_28；“Resume 50 health immediately.” | 血量恰好等于上限时不消耗，否则直接加 50；可溢出。无任务绑定 |
| Energy Magic | 0；仅在使用表 | 无 L1 绑定 | 最大能量增加 100；使用本身不补当前能量。无任务绑定 |
| Energy Potion | 0；商店配置 #4 | InlineIcons_119；“Increase maximum energy after use.” | 最大能量增加 100；无任务绑定 |
| Health Book | 0；仅在使用表 | 无 L1 绑定 | 最大生命被设为 1000；当前生命不变。无任务绑定 |
| Health Potion | 0；商店配置 #3 | InlineIcons_3；“Increase maximum health after use.” | 最大生命被设为 500。原上限若超过 500 会下降，重复使用仍消耗；无任务绑定 |
| Rice | 0；仅在使用表 | 无 L1 绑定 | 与 Bread 相同的分支，加当前生命 100；无任务绑定 |
| Sword Skill | 0；商店配置 #2 | InlineIcons_209；“Improve sword damage after use.” | 已初始化的 `SwordDamage.instance.damage` 加 20；若该实例为空则有空引用路径。不是拜师开关。默认新局经商人取得并使用的结果无证据 |
| Dreamshroom | 5 × 1，Dreamshroom1–5 | Dreamshroom；“A mystical mushroom that grows only in enchanted soil” | 可进背包；使用无效果。拳师的对白要求植物，回报入口没有按名验证或移除它 |
| Luminseeds | 5 × 1，Luminseeds1–5 | Luminseeds；“A bioluminescent seed that glows with ancient energy. Rare and difficult to find.” | 可进背包；使用无效果。同属拳师的叙事所需物，实际回报没有消费 |
| Sword | 1 × 1，Viking_Sword | Sword；“An old, weathered sword embedded deep in a stone atop the mountain.” | 可进背包；双击无效果；不装备成玩家武器。剑师要求带回剑，回报入口既不查剑也不移除它 |
| Test | 1 × 1，出生点附近 TestItem | InlineIcons_20；“A box!” | 可按通用规则拾取；L1 使用表无此键，无绑定任务 |
| Meat | 0；每只配置狼死亡可产生 1，三只共 3 | InlineIcons_94；“You can restore HP or sell it for money.” | 当前 L1 使用表没有 Meat，使用无效，也没有售卖。项目另有同名 ItemSO，Health 数值为 0 |
| Money | 0；每只配置狼死亡可产生 1 个钱袋，内含 6，三只合计 18 单位 | InlineIcons_52；“You can use it to buy things in shops.” | 进普通背包，不能使用或转换为钱包，不满足商店的余额检查 |
| 故事纸页 1、2 | 各 1，paper 与 paper (1) | 以 StoryCanvas 中各自的页面及按钮展示；无背包图标或背包描述 | 故事 ID 为 1、2，直接进入日志。一页只能置位一次，不能像物品丢弃或出售；本关 NPC 和结尾触发区没有检查这两页 |
| 四色 Gem | 0；Level1 无此类对象或交付装置 | 本关无图标和拾取说明绑定 | Blue/Green/Purple/Yellow Gem 的资产属于项目；Level3 另有 gem01–04 放置条件。本关没有实际宝石位置、数量要求或售价 |

**【资产】数据库差异。** InventoryCanvas 的原始 `itemSOs` 不代表当前 Level1。场景将长度显式设为 11，并将索引 8–10 替换为 Dreamshroom、Luminseeds、Sword；索引 0–7 即表中 Bomb Skill 至 Sword Skill。其余物品仍可通过 `AddItem` 存储，`UseItem` 只能处理这 11 项。参见 `Assets/Prefabs/InventoryCanvas.prefab:17540`、`Assets/Scenes/Level1.unity:41925`、`Assets/Items/*.asset`、`Assets/EnemyDrop/meat.prefab:99` 和 `money_bag.prefab:105`。

| 操作 | 【代码／资产】可确认的行为 | 对玩家的影响 |
|---|---|---|
| 拾取和再次拾取 | `Item.Start` 按缩放时间等待 1 秒，只在 `OnTriggerEnter` 检查 Player 标签；没有 Stay、交互键或此物品专属拾取提示 | 保护期内踏入并一直站在物上不会补发拾取；开包暂停也暂停保护计时。离开再进入才重新尝试 |
| 普通拾取时满包 | `AddItem` 可跨格递归，返回剩余量。拾取回调在剩余为零时销毁地面物，否则保留剩下数量 | 满包地面物不会丢失，没有面向玩家的满包原因提示 |
| 堆叠 | 按槽位顺序找“同名且未满”或“数量恰为 0”；前面的空格优先于后面未满的同名堆。达到 99 时写 `isFull=true` | 用掉或丢掉一件、99 变 98 时没有清除标志，要清空才重新可补；可重复占格或过早报告满包 |
| 背包使用 | Tab 开包暂停，第一次左击选中并看说明，再左击同一格尝试使用。只有 `UseItem` 返回 true 才减一 | 材料、任务道具和无注册项可正常入槽，使用失败无原因提示 |
| 右击空格 | 无数量检查。先创建数量 1、空名的普通 Item 和 Trigger，再把该格数量从 0 改为 −1。`EmptySLot` 不归零数量 | 格子看起来空了，计数却不满足下一次分配条件。此为源码可复现的边界，是否实测见运行章节 |
| 丢弃非空物品 | 新建 SpriteRenderer＋BoxCollider Trigger 的通用对象，复制名称、图标、文本，数量 1；生成在玩家位置加世界偏移 (0,0.3,0.2) | 原预制体、模型和标签不被复制；任务材料也可丢。Level3 原四色水晶的 gem01–04 标签在此步骤会丢，`AreaZone` 按 Tag 匹配；不属于 Level1 的实际宝石交付故障 |
| 生命效果 | Bread/Rice 直接写 `currentHealth`，绕过 `PlayerHealthSystem.AddHealth` 的 Clamp 与通知。仅 `current == max` 拦截 | 比如 90/100 加 50 得 140/100；在上限以上仍可继续用。变更最大值的物品也没有即时同步当前值或发同一通知 |

实现证据为 `Assets/Script/BagSystem/Item.cs:24`、`ItemSlot.cs:35,86,139`、`InventoryController.cs:47,60`、`ItemSO.cs:15`、`Assets/Script/PlayerController/PlayerHealthSystem.cs:111`、`Assets/Script/QuestSystem/PanDing/AreaZone.cs:24`、`Assets/Scenes/Level3.unity:106743`。狼死亡时当前 `EnemyHealthController.TryDropItem` 遍历掉落列表，不读取 `dropChance`；在死亡位置上方 0.5、依次向世界右偏 0.5 生成两个掉落物，绝对坐标取决于死亡位置。宝箱 `TreasureChest.Interact` 标记已开、触发动画/音效，脚本未发物品或金币。

## 8. 码头商人、商店与经济

**【资产＋代码】Marro 报价。** Level1 的码头对话在 `L1_Start5.asset` 写着 “Fifty gold coins.”。Accept → Accept → Go → Accept2，Cancel → Cancel → Back → Cancel2；所有这些选择的 eventType 均为 None。接受分支让 Ina 声称已付 50，未读取或扣除钱包、未记录购票标记，也未启用离港触发器。拒绝分支也没有锁船。支付在文本上是渡海前提；本关实现没有将支付设成出港条件。依据为 `Assets/Prefabs/Dialogue/L1_DockMerchant/` 的五个分支节点与 `Assets/Timeline/Timeline_L1_DockMerchantsTimeline.playable`。

**【资产＋代码】有商店面板，无对应的 Level1 商人交易路径。** 审计到的 Level1 Marro 对话只有 Accept/Cancel。通用 `Shop_Intro` 另有 BUY → OpenShop 与实际拼写为 **Seeling** 的选项 → OpenBag。后者只打开普通背包，说明节点 Back/Test 执行 CloseBag。没有售卖动作、卖价、移除后加钱的路径。引用 Shop_Intro 的 `Timeline1Timeline` 与 `Timeline_L2_ShopTimeline` 不在本关实际加载的 23 个 Director 中。直接调用开店处理器能展示场景已有 ShopCanvas，这只说明面板可用。依据为 `Assets/Prefabs/Dialogue/Shop/Shop_Intro.asset:21`、`Shop_Selling_Info.asset:21`、`Assets/Script/DialogueSystem/DialogueManager.cs`、`Assets/Scenes/Level1.unity:53210`。

**【资产＋代码】配置商品。** #1 Bread 5、#2 Sword Skill 10、#3 Health Potion 15、#4 Energy Potion 15，每次发 1。四个商品按钮的 UnityEvent 都指向同一 ShopController.Buy；余下的 Close 只关闭面板。价格 UI 使用 `$` 前缀；Marro 用词是 gold coins。四件商品的效果、图标和已知问题见目录。依据为 `Assets/Prefabs/ShopCanvas.prefab:340,495,725,2037,3054`、`Assets/Script/ShopSystem/ButtonInfo.cs:22`。

| 经济流 | 【代码／资产】当前结果 |
|---|---|
| 新局 → 钱包 | `UIController.coins` 未序列化非零初值。新局删除 `coinNum`；找到的唯一钱包算术写入是购买扣款，没有发现余额增长或从该键恢复的路径 |
| 杀狼 → 钱袋 → 拾取 | 生成 Money ×6 → `Item.OnTriggerEnter` → 背包 Money 数量增加 → 钱包余额不变 |
| 任务完成 → 金币奖励 | QuestData 有 `goldReward`，`GiveQuestRewards` 只输出日志，没有计入钱包 |
| 背包右击或 SELL | 右击产生地面物，Seeling 开包，均没有收入 |
| BUY → 余额不足 | 读取 EventSystem 当前选中商品的 `ButtonInfo.ItemID`；条件不满足时直接返回，没有余额不足提示 |
| BUY → 余额足够 | 先扣余额、刷新文本并写入 `coinNum`，再尝试 `AddItem`，忽略返回的剩余量。满包时会扣钱而未交货，没有回滚；默认新局没有合法入账路径，因此不把此源码边界算作正常新局购买实测 |
| 50 金船费 → 收据／放行 | 只推进台词，付费、持票状态和离港处理没有连接 |

依据为 `Assets/Script/UIController.cs:8,88`、`Assets/Script/GameManager.cs:240`、`Assets/Script/ShopSystem/ShopController.cs:54`、`Assets/Script/QuestSystem/QuestManager.cs:149`、`Assets/EnemyDrop/money_bag.prefab:105`。**【待设计决定】** 50 金是否必须支付、如何获得、哪些东西可卖、各自售价，以及最大生命药水应设置还是增量提升，都不能从现有可玩的交易链推出。

## 9. 已由资产或代码确认的问题

| 优先 | 玩家遇到的问题 | 根因与复核位置 |
|---|---|---|
| 1 | 承诺寻找师父后主线没有开始，重访村长听到师父的初见内容 | 最后一个 Back 的 eventType=None；村长后续两个状态接到师父初见 Director。两个 M01 资源还指向不同内容。见第 3–5 节 |
| 1 | Find Plants 和 Find Sword 外观像已接任务，实际不能生成对应任务 | 精确键 S11、S12 不在 allQuests；StartQuest 返回 false，对话继续结束。第 4 节列出受影响的实际选项 |
| 1 | 材料未交仍可播回报，演出后可能再无对话 | 拳师只要求 S11 非 Completed，剑师无条件；未比较数量或扣物。状态在请求播放时前移。拳、剑信号仅显示 HUD |
| 2 | 玩家难以判断何时能继续讲话或捡起物品 | 每渲染帧显示一个字，结束后才选择继续／选项按钮；没有即时显示全文的输入。物品只在保护期后的 OnTriggerEnter 处理拾取，缺少物品提示及满包反馈。详见第 4、7 节 |
| 2 | 空格丢弃可生成空名物品，满堆使用后可能不能补回 | ItemSlot 缺空格数量检查，清空数量与 isFull 维护不一致。丢弃会重新构建物体，省略原 prefab 和 tag。详见第 7 节 |
| 2 | 面包可把当前生命加到上限以上，部分物品描述与效果不符 | Bread、Rice 直接加当前生命。Health Potion 赋值上限 500；Sword Skill 依赖已有 SwordDamage.instance。见物品目录 |
| 2 | 无从挣到可用余额，承诺 50 金也没有真实付款 | 钱袋只进背包，任务奖励只输出日志；没有卖价／出售入账，Marro 的事件不查余额。见第 8 节 |
| 2 | 商店配置可导致扣钱却没收到物品 | ShopController.Buy 扣款并保存后才调用 AddItem，忽略剩余数量。新局无资金来源，满包交易的结论来自代码 |
| 后续边界 | 码头没有接好船只交互，结束演出缺少下一关通知 | Level1 没有 DockingPoint；结尾 Director 没有 SignalTrack，场景没有将其完成事件接至 LoadNextScene。保持关尾切关的独立任务范围 |

## 10. Play Mode 实测

**【Play Mode】测试口径。** Unity 6000.1.7f1 隔离编辑器，使用独立 PlayerPrefs。通过 Home 的 PLAY 按钮进入 Level1。测试以场景内当前玩家的 Relocate 到达已测坐标，让物理系统处理碰撞。NPC 只有在触发器报告玩家在范围内时，才调用 E 键对应的同一个处理入口；逐句等待实际界面按钮就绪，再触发其已绑定的回调。未对任务状态或钱包赋值。该方法可测试交互线路，不能证明初见玩家能找到路线或验证实体键盘的按键手感。

新局首次采样：活动场景 **Level1**，角色世界坐标 (167.765, 14.110, 99.988)，钱包 0.0，包内 0 件，注册任务 M01=NotStarted、S01=NotStarted、S02=NotStarted。

| 实测交互 | 实际 Director / 入区情况 | 按钮、结果与后续场景 |
|---|---|---|
| 村长初见 | Timeline_Main_L1_1；已入区并启动 | 实际按钮 10 次；Back [Back]；注册任务 M01=NotStarted, S01=NotStarted, S02=NotStarted |
| 重访村长 | Timeline_Main_L1_2 (Start)；已入区并启动 | 实际按钮 9 次；Find Plants [Find Plants]；注册任务 M01=NotStarted, S01=NotStarted, S02=NotStarted |
| 拳师初见 | Timeline_Main_L1_2 (Start)；已入区并启动 | 实际按钮 9 次；Find Plants [Find Plants]；注册任务 M01=NotStarted, S01=NotStarted, S02=NotStarted |
| 剑师初见 | Timeline_Main_L1_3 (Start)；已入区并启动 | 实际按钮 7 次；Find Sword [Find Sword]；注册任务 M01=NotStarted, S01=NotStarted, S02=NotStarted |
| 重访拳师 | Timeline_Main_L1_2(Back)；已入区并启动 | 实际按钮 8 次；Back [Back]；注册任务 M01=NotStarted, S01=NotStarted, S02=NotStarted；HUD 引用均为 activeSelf=true |
| 重访剑师 | Timeline_Main_L1_3(Back)；已入区并启动 | 实际按钮 6 次；Back [Back]；注册任务 M01=NotStarted, S01=NotStarted, S02=NotStarted；HUD 引用均为 activeSelf=true |
| Marro 拒绝 | Timeline_L1_DockMerchants；已入区并启动 | 实际按钮 8 次；Cancel [Accept,Cancel] → Back [Back]；钱包 0 |
| Marro 接受 | Timeline_L1_DockMerchants；已入区并启动 | 实际按钮 8 次；Accept [Accept,Cancel] → Go [Go]；钱包 0 |
| 终点触发器 | Timeline_L1_Ending；已入区并启动 | 无对白按钮；场景 Level1，采样播放状态 Paused，片长 17.6 秒 |

**【Play Mode】场景拾取逐件对照。** 以背包或页标产生正确增量、原拾取对象消失两项同时成立为成功。在脚本异常或无法证实两项时保留限制。

| 场景对象 | 物品 ID | 正确增量 | 原物消失 | 实测结果 |
|---|---|---:|---|---|
| paper | Story 1 | +1 | 是 | 成功 |
| paper (1) | Story 2 | +1 | 是 | 成功 |
| Viking_Sword | Sword | +1 | 是 | 成功 |
| Luminseeds1 | Luminseeds | +1 | 是 | 成功 |
| Luminseeds2 | Luminseeds | +1 | 是 | 成功 |
| Luminseeds3 | Luminseeds | +1 | 是 | 成功 |
| Luminseeds4 | Luminseeds | +1 | 是 | 成功 |
| Luminseeds5 | Luminseeds | +1 | 是 | 成功 |
| Dreamshroom1 | Dreamshroom | +1 | 是 | 成功 |
| Dreamshroom2 | Dreamshroom | +1 | 是 | 成功 |
| Dreamshroom3 | Dreamshroom | +1 | 是 | 成功 |
| Dreamshroom4 | Dreamshroom | +1 | 是 | 成功 |
| Dreamshroom5 | Dreamshroom | +1 | 是 | 成功 |
| TestItem | Test | +1 | 是 | 成功 |

**【Play Mode】背包、商店和经济。**

- 植物 Dreamshroom；选中后再次点击前后数量 5 → 5，本次操作后数量 4。右键生成 Dreamshroom ×1（Untagged）。
- 旧剑 Sword；选中后再次点击前后数量 1 → 1，本次操作后数量 1。
- 恢复／强化品：本轮未完成用法实测。
- 丢弃后重拾 Dreamshroom；数量 4 → 5，原丢弃实体消失：是。
- 单独打开 Level1 已配置的 ShopCanvas，选中 Bread（标价 5），点真实购买按钮。钱包 0.0 → 0.0，包内数量 0 → 0。此操作不代表 Marro 提供入口。
- 单独展示通用 Shop_Intro，点 Seeling 时背包可见为 True，钱包 0.0 → 0.0。

最后活动场景 **Level1**，钱包 0.0，背包 Sword=1, Luminseeds=5, Dreamshroom=5, Test=1。

- 初见村长的最后按钮是 Back，点完 M01 仍未开始。拳师和剑师的接受按钮各自触发 Console 警告 `Quest S11 not found!`、`Quest S12 not found!`。两段回报演出之后，拳、剑的 HUD 引用均报告 activeSelf=true，三项注册任务仍未开始，材料与剑仍完整留在包内。玩家五项武器的 `isUnlocked` 在新局首次采样时已经全部为 true。
- 玩家钱包为 0 仍能依次选择 Marro 的 Accept 和 Go，看见 “Very well. Get aboard.”。触发器位置上的真实结尾 Director 启动并回到 Paused，活动场景仍为 Level1。场景里有 boat，未发现 DockingPoint 组件。触发框实际中心为 (29.465, 9.804, 292.181)。最后一次定位至触发框到结束采样，物理时钟经过约 20.66 秒，已超过资产时长；此时 Director 为 Paused 且本状态已用尽。沿栈桥步行或驾船到这个位置的可行性仍待检验。
- 本次 Console 采集包括码头层级未设置、缺脚本、非根对象使用 DontDestroyOnLoad、负缩放的 BoxCollider，以及渲染包／Shader 错误（含一条 Shader 的 MissingReferenceException）。未将渲染或未定位的挂载警告归因为任务失败。
- 本次未获得可用货币或恢复／强化品，也没有实际宝石掉落；正余额交易、满包扣款、恢复品数值、宝石标签和空格丢弃保留为代码证据。物理键盘、徒步发现和初到即站在物品上的保护期体验仍需单独验证。

**补测边界。** 独立的 Enter 输入和狼掉落实验都在进入 Play Mode 的域重载期间与 MCP 断开，未到达按键或攻击步骤。主路线与 14 个初始拾取物的记录在断开前已完整保存。Level1 的 EventSystem 预制体把 Submit 接到输入包的 `*/{Submit}`，该版本的键盘布局将主键盘 Enter 标为 Submit。这里能确认绑定，不能从按钮回调推定手感。隔离编辑器导入时还记录了一条 URP Burst BC0102，提示找不到 Smash 0.3.0.0；本轮没有执行发布版本构建。[Level1 EventSystem 实例](<../../Assets/Scenes/Level1.unity#L15668>) · [Submit 引用](<../../Assets/Prefabs/EventSystem.prefab#L70>)

**可在编辑器中复核的三项体验**

1. 从 Home 点 PLAY，到村长面前按 E。等第一句显示完整后松开再按一次主键盘 Enter，记录是否只推进一句；分别在逐字显示中、选项出现后复测。到 Marro 处用方向键选择 Cancel 后按 Enter，检查取消结果和焦点。
2. 从出生点按第 6 节地图徒步找十株植物、山顶古剑，再去 Marro 与船边触发区，记录第一次能看清模型、提示和栈桥的位置。独立实验可在两次初见后空包重访师父，对照带齐材料的已测结果。
3. 在 cp1 附近用常规攻击击败一只狼。记下击杀点、钱包余额和背包，离开掉落物至少一秒后重新走入，对照 Meat ×1、Money ×6 与钱包是否增加。满包购买及原本只在后关出现的宝石，按第 7、8 节作为单独的边界用例。

逐节点按钮、拾取前后数量、场景状态和选取的 Console 原文见[运行证据](play-evidence.json)。

## 11. 尚需设计决定或专项验证

| 问题 | 当前证据 | 需要决定或验证的内容 |
|---|---|---|
| 主线与支线的正式身份 | 可见两个 M01 资源；S11/S12 与草药、古剑文本吻合，已注册 S01/S02 是其他标题 | 选定正式资源、任务类型，以及村长应收到的完成条件与回访文本。保留既有键，先确定迁移需求 |
| 交付及奖励 | 地面有恰好五颗种子、五株蘑菇和一把剑；回报没有核验或扣除，武器预设已解锁 | 是否收走材料、是否允许提前采集、丢失物品后如何恢复、显示 HUD 与获得装备资格是什么关系 |
| 船费与商人职责 | 台词说 50 金；Marro 的本关对话只连船资。项目另有交易对话与四种价格 | 船费应为硬门槛或剧情文本；若需收费，明确可达的资金来源、可售品、售价与付款后重访结果 |
| 说明与命名 | 同一主角出现 Ina、Sophia；村长对 Kaelen 的职业称呼与剑术文本不一致；Master1/2 地图点靠近对方的剧情区 | 确认最终人名、职业与地图标签，决定探索提示的粒度；实际徒步路线长度和玩家发现难度需人手体验 |
| 对话、物品边界与实机感受 | 选择器依赖 UI 焦点；连续触发时缺少播放互斥；丢弃不保留宝石标签 | 检查实际键盘节奏、早按或连按时的反馈，以及按第 10 节注明的未覆盖边界。宝石投放装置应在实际含宝石的关卡单测 |

## 12. 建议实施顺序

1. **先确定任务资源与成功条件。** 定下村长 M01、Herran 材料、Kaelen 取剑的正式 ID、前置、交付及奖励。验收用真实玩家路径分别证明接受成功、失败反馈和重复对话。
2. **修复接受与重访。** 将村长和两位师父的选项、QuestManager 注册表和 Director 条件接到第 1 步的决定。失败时允许重试，任务期间和完成后的回访各有对应对白。用实体 Enter 分别验收下一句、默认选项和更换选项，检查打字途中是否能辨认何时可继续。
3. **打通实际拾取与交付。** 分别验证数量不足、刚好足够、重复交付和提前拾取。交付成功后只更新一次进度／奖励。检查五加五植物和古剑的场景落点，再补定位与拾取提示。
4. **修复背包基本操作与物品效果。** 优先验证零数量、满堆减一、跨格入包、丢弃再拾和满血／接近上限使用。先确保数量、数据和反馈一致，再决定是否保留开发用 Test 物品。
5. **接通经济和码头对话。** 依据设计决定明确钱包、钱袋和出售入口，验证成功购买、余额不足、满包和重复支付。若船资成立，实际付款和放行应能在同一次游玩中观察到。
6. **关卡整体验收后再排关尾。** 从 Home 正常 PLAY，徒步或使用已发现传送点走一遍，使用实体键盘验证对话，且不直接改钱、任务或物品。单独记录抵达码头、触发离港演出、演出完成三个里程碑，再进入后续的场景切换任务。
