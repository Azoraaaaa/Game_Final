# Game_Final 项目分析报告

日期：2026-12-07 · 分支：`feature/game-flow-fix` · 分析时的 HEAD：`53f282a4`（Unity 6000.1.7f1） · 分析时的工作区：Unity 6000.6.12f1 就地升级，尚未提交（之后已提交，见 2.5 节）

> 本报告基于静态分析，范围包括：C# 源码，场景、预制体与资产的 YAML，`Library/PackageCache` 中的包源码，git 历史，`Logs/Editor.log`，以及 `Reports/Task-006-*` 的实测记录。分析时工程无法编译，也就无法进入 Play Mode，所以凡涉及运行时表现的结论，都要在恢复编译后实机复验。分析期间没有修改任何工程文件。文中的代码行号都以分析时的 `53f282a4` 为准。
>
> **当日后续更新：** 团队选择了向前修复到 6.6。编译已经恢复，Play Mode 已实测通过；实测中发现的小地图断言问题也已修复。全部改动已拆成 5 个提交。详见 [2.5 节](#25-进展更新向前修复到-66) 和 [Unity66-Forward-Fix.md](../Unity66-Upgrade/Unity66-Forward-Fix.md)。

---

## 0. 结论摘要

1. **分析时工程进不了 Play Mode。** 当时工作区已被 Unity 6000.6.12f1 就地升级，共 1810 个文件，均未提交（之后已修复，并拆成 5 个提交，见 2.5 节）。URP 17.6 删除了旧版 `Execute` 接口，第三方插件 `WaterCausticsEffect.cs` 因此报 2 个 CS0115，`Assembly-CSharp` 在新编辑器里一次都没有编译成功。修好这 2 处后，还有 10 处 `GetInstanceID()` 会报错，它在 6.6 中是错误级弃用。核查代理用 6.6 自带的 csc 实际编译验证过：这 12 处改完后，`Assembly-CSharp` 和 `Assembly-CSharp-Editor` 都是 0 错误。另外，本机没有安装 6000.1.7f1。
2. **正式版只能玩到 Level1。** 原因有三：
   - Level1 离港演出结束后不会切关。
   - Level2 的结尾 Timeline 没有任何触发入口，它的切关信号又挂在会被销毁的 GameManager 副本上。
   - HEAD 把原先无条件生效的数字键 2/3 跳关放进了 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`，正式版因此失去了唯一的前进手段。
3. **Level3 的 Boss 战必然软锁。** Boss 激活 0.1 秒后，状态机协程调用 `StoryManager.CheckEnd()`，把 `timeScale` 设为 0。结局界面引用的是从未实例化的预制体资产，屏幕上不会出现任何界面，Esc、Tab、U、E 也全部失效。即使修掉这一点，玩家武器仍伤害不到 Boss：唯一能扣血的是随包发布的 F1 测试键。而 Boss 死亡后也不会触发胜利。
4. **影响面最大的体验问题：**
   - 武器只能用小键盘 1–5 切换。
   - 对话期间光标保持锁定，点一下鼠标左键就可能让对话卡死。
   - 打开大地图后游戏不暂停、光标不解锁，传送按钮点不到。
   - 攻击中切换武器，会让移动速度永久归零，或者让炸弹、魔法永久失效。
5. **架构上的共性根因：**
   - 每个关卡场景里都放了常驻管理器的副本，例如 GameManager。正常流程中这些副本在 Awake 时被销毁，绑在副本上的事件（切关信号、Quit 按钮）和按关卡覆盖的参数都会静默失效。
   - `Time.timeScale` 和光标状态由 6 个脚本各自写入。
   - 伤害系统没有统一接口，`IDamageable` 无人实现。
6. **仓库与资产：**
   - git pack 有 15.95 GiB，没有使用 LFS。
   - 有 1101 个重复文件，合计 7.93 GiB；约四分之三的资产不在构建依赖闭包内。
   - URP、HDRP 和旧后期栈（PPv2）同时安装，部分材质在 URP 下显示为洋红。
   - 有 4 个 `.meta` 文件被提交时带着合并冲突标记。
7. **做得好的部分：** HEAD 中 Task-006 对 Level1 的改造结构清晰、校验完善，并配有详尽的实测记录。具体包括统一交互总线、钱包与船资、买卖事务和任务交付校验。

---

## 1. 项目概览

| 项 | 内容 |
|---|---|
| 类型 | 第三人称动作冒险，带 RPG 元素：任务、Timeline 驱动的剧情对话、背包与商店、船只、五种武器、跑酷、追逐、Boss 战、由故事页决定的好/坏结局 |
| 场景（Build 顺序） | Home(0) → Level1(1) → Level2(2) → Level3(3) |
| 渲染 | URP。PC 质量级用 Forward+，Mobile 质量级用 Forward。HDRP 和 PPv2 包也已安装，但运行时没有用到 |
| 自定义代码 | 135 个脚本，13,160 行。其中 `Assets/Script` 117 个（12,165 行），`Assets/ChaseTimeline` 11 个，`Assets/zhini/Parkour` 4 个，`Assets/Editor` 2 个，`Assets/lyyAsset/Scripts` 1 个 |
| 程序集 | 游戏代码全部在 Assembly-CSharp。项目中的 asmdef 只属于第三方插件：WaterCausticsModules.Effect/TexGen 和 Unity.UOS.Encrypt |
| 资产 | HEAD 中有 31,287 个文件，约 32.7 GiB。最大的目录：lyyAsset 8.8 GB、zhini 7.8 GB、Assest 6.4 GB、MedievalKingdomUI 2.7 GB。构建依赖闭包约 6.8–7.8 GiB |
| 仓库 | github.com/Azoraaaaa/Game_Final，pack 15.95 GiB，没有 `.gitattributes`，未使用 Git LFS |

| 关卡 | 主要内容 | 场景文件中的 GameObject / PrefabInstance / MonoBehaviour |
|---|---|---|
| Home | 主菜单：PLAY；Option（只播放音效）；Quit | 26 / 0 / 36 |
| Level1 | 村庄与训练：<br>• 村长 M01、拳师 S11、剑师 S12<br>• 采集 Luminseeds、Dreamshroom、Sword<br>• 狼，掉落肉和钱袋<br>• 码头商人 Marro，50 金船资，离港演出 | 577 / 523 / 451 |
| Level2 | 城堡与码头：<br>• 村长 M02、S21（给射箭师父送酒）、S22（女巫的草药）、S23<br>• 船与 4 个码头、城堡守卫、商店<br>• 结尾演出 Timeline_L2_Final | 441 / 338 / 296 |
| Level3 | 祭坛与 Boss：<br>• 祭坛宝石谜题：gem01–04 放上 4 个收集台后，播放 Boss 解锁演出<br>• 洞穴追逐（4 段 ChaseTimeline）、Gorosaurus<br>• Boss Cavecrawler（三阶段）<br>• 故事页 1–5 决定好/坏结局 | 575 / 397 / 344 |

---

## 2. 分析时的工程状态（最高优先级）

> 2.1–2.4 节记录的是分析时的状态，即 `53f282a4` 加上未提交的 6.6 工作区。之后的修复和提交见 2.5 节。

### 2.1 半升级

- `ProjectSettings/ProjectVersion.txt`：工作区是 6000.6.12f1，HEAD 是 6000.1.7f1。
- 被重新序列化的文件，当时全部未提交：
  - 1810 个已修改文件：1171 个 .mat、627 个 .meta、9 个 .asset、2 个 .json、1 个 .txt。
  - 2 个新增的未跟踪文件：`PhysicsCoreProjectSettings2D.asset`、`ProjectAuditorSettings.asset`。
- 包的大版本随之跳跃：
  - Cinemachine 3.1.4 → 6.6.0，Timeline 1.8.8 → 6.6.0
  - URP、HDRP、ShaderGraph 17.1.0 → 17.6.0
  - Input System 1.14.0 → 1.20.1，uGUI 2.0.0 → 2.6.0，PPv2 3.4.0 → 3.5.4
  - 新增 adaptiveperformance、physicscore2d、tetgen、timelinefoundation 等模块
- 本机 `E:/Unity`（即 Unity Hub 的安装目录）下只有 6000.6.12f1。
- 6000.6.12f1 编辑器仍然打开着这个工程。日志显示它曾进入 Safe Mode，之后退出；到分析时，编译错误仍未解决。

### 2.2 编译阻断（已实测）

| 阶段 | 错误 | 位置 |
|---|---|---|
| 第 1 轮 | CS0115 ×2：`Execute(ScriptableRenderContext, ref RenderingData)` 没有可重写的方法（URP 17.6 只保留了 `RecordRenderGraph`） | [WaterCausticsEffect.cs:963](../../Assets/Assest/WaterCausticsModules/WaterCausticsEffect/Effect/Scripts/WaterCausticsEffect.cs#L963)、[:1070](../../Assets/Assest/WaterCausticsModules/WaterCausticsEffect/Effect/Scripts/WaterCausticsEffect.cs#L1070) |
| 第 2 轮 | CS0619 ×10：`Object.GetInstanceID()` 被标为 `[Obsolete("Use GetEntityId instead.", true)]`；消息中没有 UnityUpgradable，API Updater 不会自动修复 | [WorldInteraction.cs:91](../../Assets/Script/Interaction/WorldInteraction.cs#L91)、[WorldPickup.cs:56](../../Assets/Script/BagSystem/WorldPickup.cs#L56)（这两处由 HEAD 引入）；`Assets/Assest/StylisedWater/.../WaterVolumeBase.cs:83/86`、`Assets/lyyAsset/Pirates Island/.../Water.cs:255/265/284/294`（这两个第三方脚本不在构建闭包内） |

- `WaterCausticsModules.Effect` 是 autoReferenced 程序集，`Assembly-CSharp`（225 个脚本）依赖它，所以它一失败，全部游戏脚本都无法编译。分析时 `Library/ScriptAssemblies` 中没有 `Assembly-CSharp.dll`，场景里的自定义组件全都无法加载。
- 修第 1 轮时，可以直接删除 961/1068 行的 `[Obsolete]` 和 963/1070 行开始的两个旧 `Execute` 方法，因为插件在 916–960、1026–1067 行已有完整的 RenderGraph 实现。这个插件不能直接删除：`PC_Renderer`、`Mobile_Renderer` 两个渲染器和 Level3（`Level3.unity:70354`）都引用了它。
- 修第 2 轮时，改用 `GetEntityId()` 或 `EntityId.ToULong(...)`。不要依赖 int 与 EntityId 之间的隐式转换，它同样已被弃用。

### 2.3 两条路径

决定版本之后才能做其他工作。

| 路线 | 做法 | 优点 | 代价与风险 |
|---|---|---|---|
| **A 向前**（6000.6.12f1） | 改上述 12 处即可编译。把升级产生的 1810 个改动**单独**提交，并通知团队统一使用 6.6 | 本机不用另装编辑器，改动量小 | 与提交基线和队友的版本不一致；包的大版本跳跃。需要实机回归：URP 17.6 的 RenderGraph、WaterWorks 体积水着色器在 17.6 下编译失败、943 个模型的 `MaterialLocation.External` 警告 |
| **B 回退**（6000.1.7f1） | 在 Unity Hub 安装 6000.1.7f1，然后关闭编辑器，执行 `git restore .`，删除两个未跟踪的设置文件，再用旧版本打开。建议同时删除 `Library/` 让它重新导入：6.6 首次刷新用了约 1304 秒 | 与 Task-006 报告的验证基线（0 错误）和队友的版本一致 | 需要安装旧版编辑器，并重新导入一次 |

建议：如果没有升级到 6.6 的明确需求，选 B。如果已经决定迁移，选 A，并且不要把升级改动和功能改动混在同一个提交里。无论选哪条，编译恢复之前都不要提交。

### 2.4 Unity CLI 与 MCP 的情况

- 本机装有 Unity CLI 1.0.1。分析时 `unity status` 返回 `STATUS_NO_INSTANCES`，因为当时工程里没有安装 `com.unity.pipeline` 包（之后已安装，见 2.5 节）。工程装的是 `com.coplaydev.unity-mcp` 10.3.1-beta.11（本地 tgz），本会话也没有连接任何 Unity MCP 工具。
- 安装 pipeline 包会修改工程。而 Play Mode 验证无论如何都要先修好 Assembly-CSharp，所以这次没有安装，也就没有做实机验证。
- CLI 提示有新版本（1.0.1 → 1.3.0，命令为 `unity self-update`），需要用户同意，这次没有执行。

### 2.5 进展更新：向前修复到 6.6

- **决定**：走路线 A，向前升级到 6000.6.12f1。
- **编译**：按 2.2 节修改了 5 个文件共 12 处。6.6 Roslyn 和编辑器实际编译都是 0 错误。
- **工具**：经用户同意，安装了 `com.unity.pipeline` 1.0.1，Unity CLI 现在能连上编辑器（`unity status` 显示 ready）。用它完成了 Play Mode 实测：
  - Home → PLAY → Level1 正常。
  - Level2、Level3 能加载并渲染。
  - WaterCausticsEffect 在 Level3 运行时没有报错。
- **新问题（已修复）**：`MiniMapIcon.cs` 把没有目标的图标挪到 `float.MaxValue`，导致 Level1、Level2 每帧刷出 65–130 条 `IsFinite(distanceForSort)` 断言。根因已用对照实验确认。现在改为关闭图标的 Graphic 来隐藏。
  - 修复后两个关卡实测都是 0 断言。
  - Level3 的两个有目标的图标照常显示并跟随目标。
  - 对照实验和 URP 源码都表明，这个断言只在编辑器的 Scene 视图里出现，打包后的游戏不受影响。
  - 3 份独立评审和各自的核查都确认修复正确，没有回归。可选加固（给 `miniMapSize` 设下限）没有加，理由见升级记录第 3 节末尾。
- **升级风险评审**：4 个评审代理、4 个核查代理已完成，结论见升级记录第 5 节。合入前要决定的有两件事：
  - 全队同步换到 6000.6.12f1。
  - 材质改动和 `URPProjectSettings.asset` 放在同一个提交里（已照此提交，见 `1e93a1ec`）。

  另有一条需要注意：重新烘焙 NavMesh 会把地形上的树算进去，敌人路线会改变。评审还顺带发现一个原有问题：Level1 有两种树显示成洋红色，原因是引用了只支持 HDRP 的材质。
- **状态**：已拆成 5 个提交：`1e93a1ec` 升级重序列化、`5a93f569` 编译修复、`595a0d23` pipeline 包、`608a6e94` 小地图修复，最后一个提交是报告本身。完整记录、截图和每个提交的内容见 [Reports/Unity66-Upgrade/Unity66-Forward-Fix.md](../Unity66-Upgrade/Unity66-Forward-Fix.md) 第 6 节。

---

## 3. 架构解析

### 3.1 启动、切关与返回主菜单

- **开局**：
  1. Home 的 PLAY 按钮（`Home.unity:206-220`）调用 `MenuNavigation.StartNewGame`。
  2. 进入 `GameManager.StartNewGame`（`GameManager.cs:259-274`）。
  3. 执行 `LoadFreshLevel`（`:276-291`）：清空训练记录、已发现地点和 PlayerPrefs 中的检查点键。
  4. 用 `LoadSceneAsync` 加载 Level1。
- **切关**：只能通过 `GameManager.LoadNextScene`（buildIndex + 1，`GameManager.cs:203-213`）。它的调用点：
  - Level1：没有任何调用。
  - Level2：Timeline_L2_Final 发出的 L2_Final 信号，实际不可达。
  - `GameManager.Victory`：不可达。
  - 开发版另有数字键 2/3（`UIController.cs:198-203`）。
- **返回主菜单**（`GameManager.cs:215-244`）：
  1. 以 Additive 方式加载 Home。
  2. 把常驻对象迁回当前关卡场景，再停用关卡的全部根对象，相当于把关卡“停放”起来。
  3. 再次点击 PLAY 时，先卸载被停放的关卡，再开新局。
- **死亡**：在 `PlayerHealthSystem.TakeDamage` 的调用栈内同步完成：回满血量和技能值，然后传送到 PlayerPrefs 键 `<场景名>_cp` 记录的检查点，没有检查点则回出生点（`PlayerHealthSystem.cs:73-101、140-143`）。工程没有存档和读档。

### 3.2 常驻对象与单例

- **静态 Instance + DontDestroyOnLoad**：GameManager、InputManager、TimelineManager、PlayerHealthSystem。
  - 正常流程中，Home 场景里的 GameManager 成为常驻实例。
  - 关卡自带的副本在 Awake 中执行 `Destroy(gameObject)`；PlayerHealthSystem 例外，只销毁组件本身。
- **DontDestroy 8 槽注册表**（`DontDestroy.cs`）：0 背包、1 StoryManager、2 StoryCanvas、3 WeaponCanvas、7 UIController。
- **每关一份**：UIManager、QuestManager、DialogueManager、MapController、MenuAudioManager。
- **每次 `sceneLoaded` 时的绑定**：
  1. `GameManager.BindGameplayScene`（`:65-83`）绑定 `PlayerController.instance` 和 `PlayerHealthSystem.instance`，并按训练记录解锁拳和剑。
  2. 调用本关的 `UIManager.BindRunUI`（`UIManager.cs:53-66`），它用 `DontDestroy.GetOrCreateRunObject` 创建或复用常驻 UI。
  3. 最后由 `UIController.BindSceneUI`（`UIController.cs:64-98`）接管本关的商店、背包和日志面板。
- **共性隐患**：关卡里的常驻管理器副本，只有在直接打开该关时才会存活。因此在正常流程中：
  - 绑在副本上的场景事件静默失效：Level2 的切关信号、三关暂停菜单的 Quit。
  - 按关卡覆盖的参数被静默丢弃（SCN-15）。
  - 单关测试会得到假阳性。

### 3.3 UI 面板栈、timeScale 与光标

- `UIController.PanelChanged`（`UIController.cs:109-140`）维护面板栈：背包、日志、商店、暂停面板入栈时，把 `timeScale` 设为 0 并解锁光标。
- 绕过面板栈的写入：
  - `timeScale` 和光标还被 GameManager、StoryManager、InputManager、PlayerController、CameraController 直接写入，加上 UIController 共 6 个脚本。
  - 对话、大地图、结局和胜负界面都不经过面板栈。
- 面板栈本身也会被 `timeScale` 卡住：
  - `UIController.cs:162` 只在 `timeScale > 0` 时允许打开暂停菜单。
  - `:192` 在 `timeScale == 0` 且栈为空时屏蔽 Tab 和 U。
  - `WorldInteraction.cs:72` 同样要求 `timeScale > 0`。
  - 结果是，任何绕过面板栈把 `timeScale` 置 0 的代码都会造成软锁。Boss 结局就是这样卡死的。

### 3.4 交互总线（HEAD 新增）

- `UIManager.Awake` 在运行时添加 `WorldInteraction`（`UIManager.cs:28`）。
- 以下组件在 OnEnable/OnDisable 时注册到静态集合：TimelineTrigger、WorldPickup（Item、StoryPagePickup）、DockingPoint、LocationTrigger、InteractionZone、PlayerInteraction。
- 选择目标：
  - `LateUpdate` 按“距离 + 1.5 × 朝向惩罚”打分。
  - 菜单、对话或课程进行中时停止选择。
- 按 E（Input System）只对上一帧已显示提示的目标生效，所以按住不放或路过都不会误触。这是整个项目里结构最清晰的模块。

### 3.5 剧情：Timeline + 对话 + 任务

- **对话**：
  - 数据为 DialogueNode（ScriptableObject，82 个资产），选项事件包括 StartQuest、OpenShop、OfferPassage、PayPassage 等。
  - 自定义轨道 DialogueTrack/DialogueClip 用于 23 个 `.playable`。`DialogueBehaviour.ProcessFrame` 调用 `DialogueManager.StartDialogue`，由 TimelineManager 暂停和恢复导演。
- **触发**：
  1. TimelineTrigger 在按 E 或进入追逐区时触发。
  2. TimelineCondition 是每个 NPC 的状态机，字段有 hasPlayed、currentStateIndex、requiredQuestId、isQuestComplete。
  3. 据此决定播放哪段过场、确认训练，或收取船资。
- **任务**：
  - QuestData 资产加场景级的 QuestManager，任务状态不跨关，也不存档。
  - 完成入口分散在三处：
    - `TimelineCondition.ConfirmTraining`：S11、S12。
    - `UIController.TrySettleTrainingReport`：M01。
    - Level2 的 SignalReceiver：S21、S22、M02。
  - M03 和 S23 没有完成入口。
- **故事页**：Story1–5 由 StoryManager（DontDestroy 槽 1）收集，`CheckEnd` 根据收集情况决定好/坏结局。

### 3.6 战斗与伤害

- **武器**：五个武器槽在 `PlayerController.allWeapons` 中，只能用小键盘 1–5 切换。拳和剑按训练记录解锁，弓和魔法默认可用，炸弹在 Level3 被锁。
- **命中判定**：
  - 拳脚和剑用常开的触发器，箭和魔法球用投射物，炸弹用范围检测。
  - 武器脚本写死了 `CompareTag("Enemy")` + `GetComponent<EnemyHealthController>()`。
  - `IDamageable` 接口没有任何实现者。
- **敌人**：
  - EnemyController 是基于 NavMeshAgent 的隐式状态机（待机、追击、攻击），用于狼、城堡守卫和 Gorosaurus。
  - 敌人和 Boss 都直接调用 `PlayerHealthSystem.instance.TakeDamage`。
- **Boss**：
  - BossController 用 Update 轮询加协程实现状态机，HP 在 75% 和 30% 处切换，共三个阶段。
  - 伤害同时走 OverlapBox 和骨骼触发器两套路径，数值都序列化在场景里。
- **NPC**：路点是双向链表，两关共 355 个，全部闭环且前后对称。NPC 用 Transform 平移，再用射线贴地。

### 3.7 经济、背包、船只

- **背包**：InventoryController 是常驻对象，有 42 格，每格上限 99。物品定义 ItemSO 按字符串名查找。
- **金币**：
  - 金币不占格子，存放在常驻的 `UIController.coins` 中。
  - Level1 的船资是一个“未领 / 预留 / 已付”状态机。
- **商店**：ShopController 按行号取价格。确认购买时会重新校验价格、余额、溢出和背包容量。
- **船只**：只在 Level2 生效，由 Boat、DockingPoint、BoatManager 组成。Level1 的“离港”只是一段演出。

### 3.8 输入

- `activeInputHandler: 2`，即新旧输入系统同时启用（Both）：
  - 移动、跳跃、攻击、武器切换、M/J 键和追逐交互用旧 Input Manager。
  - E、Esc、Tab、U 和 UI 用 Input System。
- 项目级的 `InputSystem_Actions` 资产无人引用，`Assets/zhini` 下还有一份同名资产。
- 6.6 的日志已经提示 Input Manager 将被弃用。

### 3.9 代码度量

| 指标 | 数值 |
|---|---|
| `Debug.Log*` | 235 |
| `X.Instance`（大写形式，不含大量小写 `instance`） | 120 |
| `GetComponent*` | 86 |
| 旧版 `Input.*` / 新 Input System | 55 / 5 |
| `StartCoroutine` | 40 |
| `FindObjectOfType` 系列 | 17 |
| `Time.timeScale` | 15 |
| `DontDestroyOnLoad` | 6 |

- 被引用最多（fan-in）：PlayerController 28 个文件，PlayerHealthSystem 15，UIManager 13，UIController 13，GameManager 12，DialogueManager 10，BossController 9。
- 引用最多（fan-out）：PlayerController.cs 12 个自定义类型，UIController.cs 11，TimelineCondition.cs 11，UIManager.cs 10，GameManager.cs 9。
- UIController 一身两职，既是 UI 外壳，又负责 Level1 的钱包、船资和任务结算（FLOW-19）。

### 3.10 做得好的地方

- Task-006 对 Level1 的改造：
  - WorldInteraction 统一了 E 键交互。
  - 钱包、船资、买卖和任务物品的原子扣除构成的事务层很稳健。
  - TimelineManager 播放前会校验轨道绑定。
  - 各项改动都有 `play-mode.json` 逐步实测记录。
- Cinemachine 3 和 Timeline 的 API 在 6.6 下仍然兼容；运行时程序集里没有未加 `#if UNITY_EDITOR` 保护的 UnityEditor 引用。
- 每个关卡的相机、AudioListener 和 EventSystem 数量都正确；NPC 路点数据完整。
- 任务子系统没有漏掉的事件退订。

---

## 4. 已核查的问题

本次工作流共 18 个代理：9 个子系统阅读代理，每个配一个对抗式核查代理。它们覆盖了全部 135 个自定义脚本，共报告 **211 条**发现，核查结果为：

| 核查结果 | 条数 |
|---|---|
| 确认 | 195 |
| 核查代理补充 | 4 |
| 存疑 | 1 |
| 驳回 | 11（见 4.5） |

同一个问题常被多个代理独立发现，例如 Boss 结局冻结被 6 个代理分别报告。下文按问题去重；方括号中是发现编号，完整清单见附录 A。

### 4.1 阻断级

**B1 编译阻断**（分析时的工作区；已在 `5a93f569` 修复，见 2.5 节）[PRJ-01, PRJ-02, QST-01]
- 详见第 2 节。

**B2 Level1 → Level2 没有切关** [FLOW-01, ECO-01, NARR-02, SCN-01]
- 现状：
  - [Timeline_L1_EndingTimeline.playable:82](../../Assets/Timeline/Timeline_L1_EndingTimeline.playable#L82) 为 `m_MarkerTrack: {fileID: 0}`，没有 Signal。
  - [TimelineManager.cs:164-167](../../Assets/Script/TimelineTools/TimelineManager.cs#L164) 的 `OnControlledStopped` 只释放控制。
  - Level1.unity 中没有任何地方调用 `LoadNextScene`。
  - 离港状态 `canRepeat=1`，玩家只能反复重播这段演出。
- 来历：Task-006-A 已把这一点登记为独立任务（`Level1-Audit.md:333`）。但 HEAD 把 [UIController.cs:198-203](../../Assets/Script/UIController.cs#L198) 的数字键 2/3 放进了 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`，而父提交 5ceef6b7 中 Alpha2 是无条件的 `SceneManager.LoadScene(2)`。正式版因此失去了唯一的前进方式。
- 修法：区分离港“自然结束”和 Esc 中断（`StopControlledPlayback` 会先退订 `stopped`），自然结束时调用 `GameManager.Instance.LoadNextScene()`；也可以在演出末尾加 SignalEmitter，交给场景内的中转组件处理。
- 修复时注意：`LoadGameplayScene` 只在开始加载前把 `timeScale` 设为 1。如果加载期间按 Esc，`timeScale` 为 0 会被带进下一关。

**B3 Level2 → Level3 没有切关** [FLOW-02, NARR-03, SCN-02, SCN-V01, ECO-V-01, QST-V1]
- 两个断点叠加：
  - 结尾导演 [Level2.unity:60279-60292](../../Assets/Scenes/Level2.unity#L60279) 没有任何引用，`m_InitialState` 为 0。它在 8a8fd137/dc753e7d 中是 PlayOnAwake，到 5ceef6b7 “feat:build bugs” 改为 0 之后就没有任何触发入口了。
  - L2_Final 信号的接收器（[Level2.unity:6925-6945](../../Assets/Scenes/Level2.unity#L6925)）挂在 GameManager 预制体的场景副本上。正常流程中这个副本会被 [GameManager.cs:52-55](../../Assets/Script/GameManager.cs#L52) 销毁；而且 `CanRequestLoad`（`:24`）要求调用者是 Instance 本身。
- 被掩盖的原因：D1/D2 报告里的跨关验证，是测试脚本直接调用 `LoadNextScene()` 完成的，所以没有暴露这两个问题。

**B4 Boss 结局链路断裂** [BOSS-01/02/03/04, FLOW-03, NARR-01, SCN-03/04, CMB-01, CMB-V-01]
- **激活即冻结**：
  - [BossController.cs:608-614](../../Assets/Script/Boss/BossController.cs#L608) 在 `while (!isDead)` 循环中每 0.1 秒调用一次 `StoryManager.instance.CheckEnd()`。这段代码由提交 dc455c32 加入。
  - [StoryManager.cs:154-166](../../Assets/Script/StorySystem/StoryManager.cs#L154) 不做任何判断，直接 `SetActive` 结局对象并把 `timeScale` 设为 0。
  - 结果：Boss 演出播到约 4.6 秒时游戏冻结。导演是 GameTime 模式，也跟着停住；Esc、Tab、U、E 全部失效，只能强制退出。
- **结局界面不存在**：[StoryManager.prefab:63-64](../../Assets/Prefabs/StoryManager.prefab#L63) 的 goodEnding/badEnding 指向 `goodEndingCanvas.prefab`/`badEndingCanvas.prefab` 资产本身，全工程没有实例。对资产调用 `SetActive` 不会显示任何界面，在编辑器中还可能改写预制体资产。
- **Boss 无法被伤害**：
  - 玩家的 `FistDamage`、`SwordDamage`、`Bomb` 只认 Enemy 标签加 `EnemyHealthController`；Boss 只有 BossController，也没有受击碰撞体。
  - `BossController.TakeDamage`（`:545`）只被测试脚本调用。Level3 中激活的 BossTest 对象（[Level3.unity:72169-72188](../../Assets/Scenes/Level3.unity#L72169)）挂着 BossSystemTest，按 F1 扣 100 血，没有条件编译保护。
- **没有胜利**：
  - `GameManager.bossController` 只在 Home 场景的 Start 中用 `FindFirstObjectByType` 查找过一次（[GameManager.cs:140-141](../../Assets/Script/GameManager.cs#L140)），找不到 Boss；`BindGameplayScene` 不会重新绑定。
  - `Victory` 先把 `timeScale` 设为 0，再 `Invoke` 延时加载；Invoke 按缩放时间计时，永远不会执行。
  - Level3 是最后一个场景，`LoadNextScene` 在这里会直接 return。
- 修法：
  1. 删除轮询，在 `Die()` 中只调用一次结局。
  2. 结局界面改为 Instantiate 或放进常驻 UI，并以面板身份交给 `UIController.PanelChanged`，提供“返回主菜单”按钮。
  3. `BossController` 和 `EnemyHealthController` 都实现 `IDamageable`，给 Boss 加受击碰撞体，武器统一调用 `GetComponentInParent<IDamageable>()`。
  4. Boss 在启用时向 GameManager 注册，或者发出 BossDefeated 事件；延时改用 `WaitForSecondsRealtime`。

### 4.2 高

| # | 问题 | 位置 | 说明 |
|---|---|---|---|
| H1 | 未提交的就地升级 [PRJ-03]（后续：已在 `1e93a1ec` 提交） | `ProjectSettings/ProjectVersion.txt:1` | 见第 2 节 |
| H2 | 武器只能用小键盘 Keypad1–5 切换 [PLY-03, CMB-09] | [PlayerController.cs:311-335](../../Assets/Script/PlayerController/PlayerController.cs#L311) | 没有小键盘的笔记本无法装备武器，也就无法战斗。游戏里没有按键提示，也没有手柄映射。主键盘 2/3 在开发版中被跳关占用 |
| H3 | 对话可能被鼠标点击卡死 [NARR-05] | [DialogueManager.cs:129](../../Assets/Script/DialogueSystem/DialogueManager.cs#L129)、`EventSystem.prefab:78-80` | 对话期间光标保持锁定；EventSystem 设置了 DeselectOnBackgroundClick。按一下鼠标左键（也就是攻击键）会清空按钮的选中状态，之后按 Enter 无效，而导演正处于暂停中。此条依据包源码推断，置信度中 |
| H4 | 大地图没有接入面板栈 [QST-03] | [MapController.cs:23-26](../../Assets/Script/MapController/MapController.cs#L23) | 按 M 后鼠标仍锁定，传送按钮点不到；游戏不暂停，角色仍会移动、攻击 |
| H5 | 攻击中切换武器导致状态残留 [CMB-03, PLY-02] | [SwordManager.cs:63](../../Assets/Script/WeaponSystem/SwordManager.cs#L63)、`PlayerController.cs:293-296` | 停用武器物体会直接终止攻击协程：移动速度停在 0，动画 Bool 卡住，炸弹和魔法在本关永久失效 |
| H6 | Level2 的 MagicAttack 缺少 `magicArea` [CMB-02] | [MagicAttack.cs:24](../../Assets/Script/WeaponSystem/MagicAttack.cs#L24)、`Level2.unity:4842-4861` | 施法时抛出 UnassignedReferenceException，`MagicInAir` 不再复位。玩家 Animator 永久卡在魔法状态，本关所有武器动画都失效，直到重新加载场景 |
| H7 | 拳术姿态失效 [CMB-04] | [FistFight.cs:29-33](../../Assets/Script/FistFight.cs#L29)、`:77` | 5 秒不出拳后 `FistFightActive` 被置为 false，之后不会再打开；另有约六分之一的点击没有任何动作 |
| H8 | 敌人死亡后 AI 不停止 [CMB-06] | [EnemyHealthController.cs:52-63](../../Assets/Script/Enemy/EnemyHealthController.cs#L52) | 销毁前的 5 秒内，尸体仍会追击并攻击。D1 的实测日志印证了这一点：拾取掉落物期间玩家 HP 从 90 降到 85。另外，代码对 Bool 参数调用了 SetTrigger |
| H9 | Level2 守卫配置错误 [CMB-07] | `Level2.unity:31606`、`:42090` 等 | 两名巡逻守卫没有 Enemy 标签，对所有武器免疫；4 个攻击碰撞体中有 3 个不是 Trigger；受击动画引用指向另一名守卫 |
| H10 | Boss 伤害失控 [BOSS-05/06/07] | [BossAttackTrigger.cs:40](../../Assets/Script/Boss/BossAttackTrigger.cs#L40)、`BossController.cs:232`、`:447` | 接触伤害不检查 `canDealDamage`，碰到腹部扣 100（玩家满血 100）；`attackCooldown=0`，每帧开一个近战协程；冲锋时三套伤害叠加，且每帧结算。目前被 B4 的冻结掩盖 |
| H11 | 冲刺沿相机俯角方向 [PLY-01] | [PlayerController.cs:363-369](../../Assets/Script/PlayerController/PlayerController.cs#L363)、`:184` | 冲刺方向直接取相机变换，冲刺期间又不加重力，后退冲刺约抬高 3.7 m，可借此冲上屋顶或越过障碍 |
| H12 | （存疑）Level2 的船也许无法航行 [ECO-02] | `Level2.unity:53265-53284`、`Boat.cs:110` | 船根节点上启用了 Animator，播放的是位置恒定的片段，可能每帧把 Boat 的位移写回去。git 历史中 b6a9378b 加过“上船时禁用 Animator”，8a8fd137 又还原了。需要实机确认 |

### 4.3 中（49 条确认，按主题）

- **跨关状态** [FLOW-05, QST-02, SCN-05]：已发现地点集合常驻且跨关共享，地点 ID 又跨关重名：Cave（Level2/Level3）、Ruin、Spot1。在 Level2 激活过 Cave 的玩家，进入 Level3 后无法激活 Cave（`LocationTrigger1`），追逐就不会开始；Level3 地图上的部分地点会提前显示为已发现。追逐不影响通往 Boss 的进度。
- **任务逻辑**：
  - Level2 的 S21/S22/M02 在第三次对话时由信号直接完成，不检查物品：`HasRequiredItem` 是一个返回 false 的 TODO（[TimelineCondition.cs:324-329](../../Assets/Script/TimelineTools/TimelineCondition.cs#L324)）[NARR-04]。
  - `CompleteQuest` 不要求任务处于 InProgress，NotStarted 可以直接变成 Completed [QST-06]。
  - M03 和 S23 没有完成途径；PanDing 的 Boss 解锁与任务系统无关 [QST-07]。
  - 地图上的任务标记仍用 1:1 的占位坐标 [QST-10]。
- **地图与传送数据** [QST-04, SCN-06, SCN-07]：
  - Level1 的 Master2 传送到 Master1 的位置；Spot1 和 Sword 没有目的地。
  - Level2 的 Spot 2 组件被禁用、ID 大小写不一致、Timeline 为空。
- **经济与道具** [ECO-03, ECO-05, ECO-10, CMB-13, CMB-16, ECO-08, ECO-13]：
  - Bomb Skill 售价 10 金，买了没有任何效果。
  - 酒、草药、钥匙、宝石没有任何消费方。
  - 剑的加成存放在每关重建的实例上，换关即丢失。
  - 船上仍可以冲刺，白白消耗技能点。
  - 测试键 C 能伤害全场敌人并刷出全部掉落。
- **交互** [QST-08, QST-09]：
  - 宝箱打开后没有奖励。
  - Level2 的宝箱脚本被禁用了，却仍可交互。
  - 开箱射线从脚底发出，射程 15 m，会穿墙。
- **菜单、时间与输入**：
  - 三个关卡暂停菜单的 Quit 全部失效，Level1/2 暂停菜单的按钮音效丢失 [FLOW-06, SCN-08]。
  - `timeScale` 和光标由 6 个脚本各自写入 [FLOW-07]。
  - 剧情对话期间不锁定玩家输入，WASD 还会同时切换对话选项 [NARR-06]。
  - 多段 Timeline 可以并发播放 [NARR-07]。
  - 追逐交互脚本直接读旧版 Input，不复位、不受暂停约束 [FLOW-08, FLOW-09]。
- **玩家与跑酷** [PLY-04, PLY-05, PLY-08, PLY-09, PLY-11]：
  - 着地检测会命中触发器。
  - 空格键被三个脚本同时轮询。
  - LedgeCheck 每帧启动协程。
  - 地形放在 Barrier 层。
  - 死亡等同于瞬移回满（技能值也可借此回满），GameOver 不可达，没有无敌时间；Level2 没有检查点。
- **战斗与 AI**：
  - 近战命中窗口没有边界，碰到即伤，一次挥击可多段结算 [CMB-05]。
  - Gorosaurus 误挂了追逐用的 EnemyTrigger，左键一下就会删除它 [CMB-08]。
  - 敌人和 Boss 的物理、动画契约不一致：Boss.controller 参数对不上、左爪状态循环、冲锋留下永久伤害区等 [CMB-10/11/12/18, BOSS-08/09/11/12/13]。
- **测试代码随包发布** [BOSS-14, SCN-11, ECO-13]：
  - Level3：BossSystemTest（F1、F2、F3）、PlayerHealthCheck。
  - Level1/2：SimpleQuestTester，以及名为 “Test”、描述为 “A box!” 的可拾取物品。
  - 敌人测试键 C。
- **资产与渲染**：
  - 6 处网格、材质或字体的 GUID 无法解析（Level2/3），核查时另发现 3 处 [SCN-12]。
  - Level1 的白桦和白蜡树预制体，各有 1 个材质槽用了仅支持 HDRP 的 Shader Graph，共影响约 5 棵树的某一 LOD [PRJ-04]。
  - 村民帽子和 Boss 冰雨特效使用内置管线的 surface shader [PRJ-05]。
- **包与仓库** [PRJ-08, PRJ-09, PRJ-11]：见第 5 节。

### 4.4 低（113 条，按主题）

- **死代码**：21 个脚本确实没有用到 [SCN-18]：
  - BossCombatTest、BossDeathTest、BossHealthBarTest、CompilationTest、CineMachineShake
  - DialogueInteractor、DialogueMixer、DialogueNodeExample
  - EnemyTest、HealthSystemSetup、JobSystemHelper、`PlayerController/CameraController`、PlayerMovement、根目录下 1 字节的 `Projectile.cs`
  - QuestTrigger、QuestUIController、HealthSystemTester、TimelineConditionDebugger、TimelineInteractor
  - `IDamageable`（没有实现者）、endingNPCTrigger

  另外 7 个看似未引用的脚本其实在用：WorldPickup、StoryPagePickup 是基类；WorldInteraction 在运行时被 AddComponent；DialogueBehaviour 由 DialogueClip 使用；IInteractable 有实现者；DialogueNodeEditor、DialogueNodeMigrationTool 是编辑器工具。GameManager 的胜负和 Boss 血条逻辑也全部不可达 [FLOW-04]。
- **健壮性**：
  - 大量单例访问没有判空。
  - 对 `UnityEngine.Object` 使用 `?.`，绕过了 Unity 的已销毁判空 [QST-16]。
  - 静态单例从不清空。
  - `UpdateQuestObjective` 直接改写 QuestData 资产 [QST-13]。
- **性能**：
  - 每帧输出日志或做物理查询：追逐触发器、Boat、DockingPoint [NARR-08, ECO-09, PLY-19]。
  - 每帧重复 `SetActive` [FLOW-18]。
  - 打字机效果逐帧拼接字符串，速度依赖帧率 [NARR-11]。
  - Boss 死亡后血条协程无限累积 [BOSS-15]。
  - 箭矢和特效从不销毁 [CMB-14, CMB-22]。
- **硬编码**：场景路径、build index、任务 ID、船资、PlayerPrefs 键 [FLOW-15, SCN-22, NARR-21, QST-11, ECO-23]。
- **内容一致性**：
  - 主角名有时是 Ina，有时是 Sophia [NARR-23]。
  - 任务资产 ID 重复、内容为占位 [QST-15, SCN-19]。
  - 提示文字直接拼接内部 ID，Level1 的中文提示用了没有中文字形的默认字体 [QST-19]。
  - 任务栏不能隐藏，也从不显示进度 [QST-21]。
- **编辑器工具**：
  - “Batch Set Speaker” 会用文件路径覆盖全部对话节点的说话人，且不可撤销 [NARR-12]。
  - 路点 Gizmo 画 next 连线时误用了 previousWayPoint [CMB-24]。
- **编码**：`TidalWaveDamage.cs`、`AreaManager.cs` 不是 UTF-8 编码 [BOSS-19, QST-17]。
- **构建设置**：
  - Player Settings 仍是 URP 空模板的默认值（`productName: Environment`、`companyName: DefaultCompany`）[PRJ-16]。
  - 运行时脚本 `ParkourController` 引用了 `NUnit.Framework` [PLY-24]。
  - `Assets/Resources/PerformanceTestRunInfo.json` 会随包发布，其中含开发机的设备名和硬件信息 [PRJ-20]。
  - Resources 中有 3 份 TMP Settings [PRJ-19]。
  - 有多套没有用到的渲染管线资产副本 [PRJ-25]。
  - `PC_Renderer` 中残留一个缺失脚本的 “Underwater” 子资产 [PRJ-21]。
  - WaterWorks 体积水着色器在 URP 17.6 下编译失败，它的脚本在编辑模式下每帧改写 Resources 中的材质 [PRJ-23]。
- **资产完整性**：
  - 4 个 `.meta` 被提交时带着冲突标记，只影响演示场景 [PRJ-07]。
  - 3 个丢失的脚本：Level1/2 的 TerrainGroup、Level1 中 Deer (2) 的移动脚本、`Player.prefab` 中的旧 PlayerController [SCN-14, PRJ-22]。
  - `Treasure.prefab` 内含一个指向自身的破损嵌套实例 [SCN-09]。
  - Level3 用的是 SampleScene 目录下 339 MB 的旧烘焙数据，之后 Level3 被修改过 66 次 [SCN-10]。
  - 有 8 个未被引用的 NavMesh 烘焙资产 [SCN-21]。
  - 943 个模型使用 `MaterialLocation.External`，在日志中产生 12,270 条警告 [PRJ-06]。
- **安全与工具**：
  - UOS 加密模块硬编码 AES 密钥并使用全零 IV，模块本身未被使用 [PRJ-17]。
  - unity-mcp 以 beta 版本地 tgz 引入，带一个本地回环 TCP 控制端口，Runtime 程序集对所有平台启用 [PRJ-18]。
  - 存在已弃用或多余的开发包，以及两套版本控制配置 [PRJ-26]。

### 4.5 被核查驳回的结论（11 条，不计入）

| 编号 | 原结论 |
|---|---|
| BOSS-16 | Boss 登场可以被重复触发 |
| ECO-04 | Level2 的酒坛会穿过地面下落 |
| ECO-21 | worldTag 把同名物品拆成多格 |
| ECO-22、NARR-13 | 对话事件访问 UIManager 时没有判空 |
| NARR-09 | TimelineCondition 在调用 Play 时就消耗状态 |
| NARR-10 | 对话短片段会被跳过 |
| NARR-14 | 对话与时间线的生命周期不健壮 |
| NARR-16 | 旧格式的对话节点在运行时显示为空白 |
| PRJ-10 | Level3 引用了已删除场景的错配烘焙数据（实为 Level3 自己的旧烘焙，降级为 SCN-10） |
| PRJ-12 | PPv2 宏问题 |

---

## 5. 资产、渲染与仓库健康

- **仓库体积** [PRJ-08]：
  - pack 15.95 GiB，没有 `.gitattributes`，也没有用 LFS。
  - 最大的 `Settings.psd` 为 96.9 MiB，接近 GitHub 单文件 100 MiB 的硬上限。
  - 45 个文件超过 50 MiB；PSD/PSB 共 168 个，合计 2.48 GiB。
- **重复与冗余** [PRJ-09, SCN-13]：
  - 1101 个完全重复的文件，共 7.93 GiB。例如 TerrainSampleAssets 在 Assest、lyyAsset、zhini 中各有一份，每份约 1.9 GB；ASTROFISH_GAMES、TextMesh Pro、Simple Water Shader 也有多份。
  - 构建依赖闭包只占 Assets 的约 21–24%。
  - 另有 91 个不在构建中的演示场景。
- **渲染管线** [PRJ-11]：
  - URP、HDRP、PPv2 和 Visual Scripting 同时安装，运行时只有 URP 生效。
  - HDRP 资产包带进了 HDRP 材质，见 PRJ-04。
- **洋红与缺失**：HDRP Shader Graph 材质、内置管线的 surface shader（全项目共 76 个 shader、118 个材质，大多不在构建闭包内），以及 6 处以上无法解析的 GUID。
- **Resources**：共有 8 个 Resources 目录，里面的内容会无条件打进包。

---

## 6. 建议路线图

**P0 决定引擎版本，恢复编译**（见 2.3）
- 恢复后先在编辑器中从 Home 按 PLAY 实机走一遍，确认基础流程。

**P1 打通主线**（正式版阻断）
1. Level1 离港自然结束后切关（B2）。
2. Level2 结尾导演接上真实触发，再把信号接收器移到场景本地的中转组件，由它调用 `GameManager.Instance.LoadNextScene()`（B3）。
3. 关卡场景不再承载常驻管理器的副本，或者副本只负责引导，不绑定任何场景事件；Quit 按钮一并修复。
4. 修好 Boss 链路（B4）：伤害通道、一次性结局、结局界面入栈、胜利注册。等伤害通道可用后，再移除 F1 测试脚本。
5. 回归：在 Development Build 和编辑器中各从 Home 的 PLAY 完整走一遍 Level1 → Level2 → Level3 → 结局。**不要**在测试代码里直接调用 `LoadNextScene`。

**P2 高影响体验问题**
- 武器切换增加主键盘 1–5、滚轮或手柄，并在 HUD 上显示提示（H2）。
- 对话和大地图统一交给面板栈管理光标与暂停（H3、H4）。
- 所有武器实现 `OnDisable` 复位（H5）。
- Level2 的魔法与守卫配置（H6、H9）。
- 拳术超时（H7）、敌人死亡（H8）、Boss 伤害门控（H10）、冲刺方向（H11）。
- 实机确认船只问题（H12）。

**P3 内容与逻辑一致性**
- 地点 ID 加上场景前缀，追逐与“发现地点”解耦。
- Level2 任务真正检查物品；为 M03、S23 补上完成条件。
- 道具与商店：Bomb Skill、宝箱奖励、剑的加成存到常驻对象上。
- 传送数据与地图坐标。
- 缺失的 GUID 与脚本、洋红材质。
- 从构建场景中移除测试和作弊组件。

**P4 工程卫生**
- 建立唯一的模态与暂停服务，统一管理 `timeScale` 和光标。
- 把输入迁移到 Input System 的动作资产。
- 删除 21 个死代码脚本。
- 完成材质转换后，移除 HDRP、PPv2 和 Visual Scripting。
- 启用 Git LFS，并对资产包去重；动手前先评估是否需要重写历史，这需要全体成员配合。
- 修复 4 个 `.meta` 的冲突标记，并加上 pre-commit 检查。
- 设置正式的 Player Settings。
- 移出 Resources 中的性能测试 JSON。
- 处理 UOS 密钥。
- unity-mcp 只在开发机上启用。
- 按需要设计存档系统。

---

## 7. 需要团队确认的设计问题

1. Level1 离港后是否应该自动进入 Level2？开发版的数字键跳关是否保留？
2. Level2 的结尾演出应该由什么触发：M02 完成，还是到达某个码头？
3. 结局应由 Boss 死亡触发，还是由别的交互触发？目前 `endingNPCTrigger` 没有挂载，`victoryPanel` 也没有配置。结局之后回到主菜单吗？
4. 宝石的放置方式：Task-006-A 指出，从背包丢出的物品会丢失 gem 标签，而收集台按 Tag 匹配。如果玩家必须先拾取再放置，Boss 战可能根本无法开始，需要在 Level3 实机确认。
5. 目标设备是否包括没有小键盘的笔记本？是否计划支持手柄？
6. 主角的正式名称是 Ina 还是 Sophia？
7. Level2 的 S21、S22、M02 是否应该检查物品？M03 和 S23 的完成条件是什么？
8. 是否需要跨会话存档？死亡后是立即回到检查点，还是显示 GameOver？Level2 没有检查点是有意的吗？
9. Home 的 Option 按钮是打算实现，还是移除？

---

## 8. 方法与局限

- **工作流**：9 个阅读代理分别负责一个子系统：FLOW、PLY、CMB、BOSS、NARR、QST、ECO、SCN、PRJ。每个阅读代理后接一个对抗式核查代理。另有覆盖率检查，确认 135 个自定义脚本全部读完。合计 18 个代理、约 3,500 次工具调用。
- **预计算索引**：全工程的 GUID 映射、脚本使用情况、丢失脚本，以及冲突标记扫描。
- **实测部分**：只有一项。核查代理用 6000.6.12f1 自带的 csc，加上 Bee 生成的 rsp 编译 Assembly-CSharp，输出写到临时目录，以确认 CS0619 的完整清单。没有启动 Unity，也没有进入 Play Mode。
- **局限**：
  - 涉及运行时表现的结论（手感、动画、光标与选中状态、船只）都来自代码、YAML 和包源码的推断。
  - 二进制数据没有解析，例如 NavMesh 的覆盖范围、lightmap。
- **工程状态**：分析前后 `git status` 一致，都是 1810 个修改加 2 个未跟踪文件，全部来自升级。

---

## 附录 A：全部有效发现（按核查后的严重度排序）

格式：`[编号] 原严重度->核查后严重度 结论 | 类别 | 标题 | 位置 | 置信度`。“verifier-added” 表示由核查代理补充。被驳回的 11 条已剔除。


### 阻断（critical）：21 条

- **[BOSS-01]** Boss 存活期间每 0.1 秒调用 StoryManager.CheckEnd：Boss 一出场就触发结局并把 timeScale 置 0 — [Assets/Script/Boss/BossController.cs:613](<../../Assets/Script/Boss/BossController.cs#L613>)（确认；logic-bug；原 critical；置信度 high）
- **[BOSS-02]** 玩家任何武器都伤害不到 Boss：没有受击碰撞体，也没有伤害通道连到 BossController.TakeDamage — [Assets/Script/Boss/BossController.cs:545](<../../Assets/Script/Boss/BossController.cs#L545>)（确认；integration；原 critical；置信度 high）
- **[BOSS-03]** 结局对象引用的是未实例化的预制体资产：CheckEnd 只冻结时间，不会显示任何结局 — [Assets/Prefabs/StoryManager.prefab:63](<../../Assets/Prefabs/StoryManager.prefab#L63>)（确认；data-wiring；原 critical；置信度 high）
- **[CMB-01]** Boss 无法被任何武器伤害，通关只能靠 F1 调试键 — [Assets/Script/WeaponSystem/FistDamage.cs:19](<../../Assets/Script/WeaponSystem/FistDamage.cs#L19>)（确认；correctness；原 critical；置信度 high）
- **[CMB-V-01]** Boss 激活 0.1 秒后就调用 StoryManager.CheckEnd，把 Time.timeScale 设为 0；结局画布引用的是预制体资源，Boss 过场中游戏冻结且没有任何结局界面 — [Assets/Script/Boss/BossController.cs:613](<../../Assets/Script/Boss/BossController.cs#L613>)（核查补充；correctness；原 critical；置信度 high）
- **[ECO-01]** Level1 付费离港演出结束后没有切关路径，正式构建无法进入 Level2 — [Assets/Script/TimelineTools/TimelineManager.cs:164](<../../Assets/Script/TimelineTools/TimelineManager.cs#L164>)（确认；流程阻断；原 critical；置信度 high）
- **[ECO-V-01]** Level2 的结尾 Timeline 无人触发，切关信号接收器又挂在会被单例去重销毁的 GameManager 副本上，正常流程无法从 Level2 进入 Level3 — [Assets/Scenes/Level2.unity:60289](<../../Assets/Scenes/Level2.unity#L60289>)（核查补充；progression；原 critical；置信度 high）
- **[FLOW-01]** Level1 → Level2 没有任何正式切关逻辑 — [Assets/Timeline/Timeline_L1_EndingTimeline.playable:82](<../../Assets/Timeline/Timeline_L1_EndingTimeline.playable#L82>)（确认；flow；原 critical；置信度 high）
- **[FLOW-02]** Level2 → Level3 的切关信号无人触发，且回调目标是会被销毁的重复 GameManager — [Assets/Scenes/Level2.unity:6943](<../../Assets/Scenes/Level2.unity#L6943>)（确认；flow；原 critical；置信度 high）
- **[FLOW-03]** Boss 出现 0.1 秒就判定结局，激活的是预制体资产并冻结时间，游戏软锁 — [Assets/Script/Boss/BossController.cs:613](<../../Assets/Script/Boss/BossController.cs#L613>)（确认；flow/softlock；原 critical；置信度 high）
- **[NARR-01]** Boss 激活 0.1 秒后 StoryManager.CheckEnd 即触发结局并将 timeScale 置 0，Level3 软锁 — [Assets/Script/StorySystem/StoryManager.cs:159](<../../Assets/Script/StorySystem/StoryManager.cs#L159>)（确认；progression-blocker；原 critical；置信度 high）
- **[NARR-02]** Level1 启航过场结束后没有切换到 Level2 的逻辑，发布版无法进入第二关 — [Assets/Script/TimelineTools/TimelineManager.cs:166](<../../Assets/Script/TimelineTools/TimelineManager.cs#L166>)（确认；progression-blocker；原 critical；置信度 high）
- **[NARR-03]** Level2→Level3 的 Timeline_L2_Final 从未被播放，且其 LoadNextScene 接收器挂在会被销毁的 GameManager 副本上 — [Assets/Scenes/Level2.unity:60289](<../../Assets/Scenes/Level2.unity#L60289>)（确认；progression-blocker；原 critical；置信度 high）
- **[PRJ-01]** WaterCausticsEffect 的两个旧版 Execute 重写在 URP 17.6 下报 CS0115，阻断全部脚本编译 — [Assets/Assest/WaterCausticsModules/WaterCausticsEffect/Effect/Scripts/WaterCausticsEffect.cs:963](<../../Assets/Assest/WaterCausticsModules/WaterCausticsEffect/Effect/Scripts/WaterCausticsEffect.cs#L963>)（确认；compile-blocker；原 critical；置信度 high）（后续：已在 `5a93f569` 修复）
- **[PRJ-02]** Object.GetInstanceID() 在 6000.6 中是错误级 Obsolete，修好 PRJ-01 后会出现 10 处 CS0619 — [Assets/Script/Interaction/WorldInteraction.cs:91](<../../Assets/Script/Interaction/WorldInteraction.cs#L91>)（确认；compile-blocker；原 critical；置信度 high）（后续：已在 `5a93f569` 修复）
- **[QST-01]** WorldInteraction 调用 Unity 6000.6 中已标为错误级 Obsolete 的 GetInstanceID，修好 WaterCaustics 后会报 CS0619 — [Assets/Script/Interaction/WorldInteraction.cs:91](<../../Assets/Script/Interaction/WorldInteraction.cs#L91>)（确认；compile/unity-api；原 critical；置信度 high）（后续：已在 `5a93f569` 修复）
- **[QST-V1]** （跨子系统，在核验 QST-02 时发现）从 Home 开局时，各关的 GameManager 副本在 Awake 中被整体销毁：Level2→Level3 的切关信号接收器随之失效，Level3 Boss 死亡也不会触发 Victory — [Assets/Scenes/Level2.unity:6925](<../../Assets/Scenes/Level2.unity#L6925>)（核查补充；game-flow；原 critical；置信度 high）
- **[SCN-01]** Level1 结尾演出不会切到 Level2，发布版主线停在第一关 — [Assets/Timeline/Timeline_L1_EndingTimeline.playable](<../../Assets/Timeline/Timeline_L1_EndingTimeline.playable>)（确认；progression；原 critical；置信度 high）
- **[SCN-02]** Level2 到 Level3 的 L2_Final 信号绑在会被销毁的 GameManager 副本上 — [Assets/Scenes/Level2.unity:6943](<../../Assets/Scenes/Level2.unity#L6943>)（确认；scene-wiring；原 critical；置信度 high）
- **[SCN-03]** Boss 激活 0.1 秒后调用 CheckEnd 冻结游戏，结局 Canvas 是从未实例化的 prefab 资产 — [Assets/Script/Boss/BossController.cs:613](<../../Assets/Script/Boss/BossController.cs#L613>)（确认；progression；原 critical；置信度 high）
- **[SCN-V01]** Level2 的 L2_Final 结尾导演没有任何触发入口，切关信号永远不会发出 — [Assets/Scenes/Level2.unity:60289](<../../Assets/Scenes/Level2.unity#L60289>)（核查补充；progression-wiring；原 critical；置信度 high）

### 高（high）：17 条

- **[BOSS-04]** Boss 死亡不会触发胜利：GameManager 从未获得 BossController，胜利后的延时加载在 timeScale=0 下也不会执行 — [Assets/Script/GameManager.cs:141](<../../Assets/Script/GameManager.cs#L141>)（确认；integration；原 high；置信度 high）
- **[BOSS-05]** BossAttackTrigger.OnTriggerEnter 不检查 canDealDamage：Boss 全身持续造成接触伤害，腹部一碰扣 100（玩家满血 100） — [Assets/Script/Boss/BossAttackTrigger.cs:40](<../../Assets/Script/Boss/BossAttackTrigger.cs#L40>)（确认；logic-bug；原 high；置信度 high）
- **[BOSS-06]** 场景中 attackCooldown=0 且攻击没有忙碌判断：阶段 1 每帧新开一个近战协程，伤害可每帧结算 — [Assets/Script/Boss/BossController.cs:232](<../../Assets/Script/Boss/BossController.cs#L232>)（确认；logic-bug；原 high；置信度 high）
- **[BOSS-07]** 海浪冲锋每帧结算伤害，并与头部触发器、海浪伤害区三重叠加 — [Assets/Script/Boss/BossController.cs:447](<../../Assets/Script/Boss/BossController.cs#L447>)（确认；logic-bug；原 high；置信度 high）
- **[CMB-02]** Level2 的 MagicAttack.magicArea 未赋值：施法即抛异常并永久锁死玩家 Animator — [Assets/Script/WeaponSystem/MagicAttack.cs:24](<../../Assets/Script/WeaponSystem/MagicAttack.cs#L24>)（确认；config；原 high；置信度 high）
- **[CMB-03]** 切换武器会中断攻击协程，留下移动速度 0、卡住的动画 Bool 和永久失效的炸弹/魔法 — [Assets/Script/WeaponSystem/SwordManager.cs:63](<../../Assets/Script/WeaponSystem/SwordManager.cs#L63>)（确认；state-management；原 high；置信度 high）
- **[CMB-04]** 拳术姿态 5 秒不点击后被关闭且不会再打开；六分之一的点击没有动作 — [Assets/Script/FistFight.cs:29](<../../Assets/Script/FistFight.cs#L29>)（确认；correctness；原 high；置信度 high）
- **[CMB-06]** 敌人死亡不会停止 AI，尸体仍会追击并伤害玩家；死亡动画参数类型不匹配 — [Assets/Script/Enemy/EnemyHealthController.cs:52](<../../Assets/Script/Enemy/EnemyHealthController.cs#L52>)（确认；correctness；原 high；置信度 high）
- **[CMB-07]** Level2 守卫配置错误：巡逻守卫无 Enemy 标签，3/4 攻击碰撞体不是 Trigger，受击动画引用指向别的守卫 — [Assets/Scenes/Level2.unity:31606](<../../Assets/Scenes/Level2.unity#L31606>)（确认；data-config；原 high；置信度 high）
- **[CMB-09]** 武器切换只绑定小键盘 Keypad1–5，游戏内没有提示；开发版中主键盘 2/3 会直接跳关 — [Assets/Script/PlayerController/PlayerController.cs:311](<../../Assets/Script/PlayerController/PlayerController.cs#L311>)（确认；input-ux；原 high；置信度 medium）
- **[ECO-02]** Level2 主船上启用的 Animator 播放常量根位置片段，很可能每帧覆盖 Boat 的位移，船无法航行 — [Assets/Scenes/Level2.unity:53275](<../../Assets/Scenes/Level2.unity#L53275>)（存疑；船只/动画冲突；原 high；置信度 medium）
- **[NARR-05]** 对话只能用 Enter/手柄推进，鼠标左键会清空按钮选中，导致对话和过场卡死 — [Assets/Script/DialogueSystem/DialogueManager.cs:129](<../../Assets/Script/DialogueSystem/DialogueManager.cs#L129>)（确认；input；原 high；置信度 medium）
- **[PLY-01]** 冲刺沿用带俯角的相机朝向且期间不加重力，后退冲刺会把玩家抬高数米 — [Assets/Script/PlayerController/PlayerController.cs:364](<../../Assets/Script/PlayerController/PlayerController.cs#L364>)（确认；correctness；原 high；置信度 high）
- **[PLY-03]** 武器只能用小键盘 Keypad1–5 装备，没有小键盘的设备无法攻击 — [Assets/Script/PlayerController/PlayerController.cs:311](<../../Assets/Script/PlayerController/PlayerController.cs#L311>)（确认；input；原 high；置信度 high）
- **[PRJ-03]** 未提交的就地升级：1810 个文件被 6000.6.12f1 重新序列化，回退所需的 6000.1.7f1 本机未安装 — [ProjectSettings/ProjectVersion.txt:1](<../../ProjectSettings/ProjectVersion.txt#L1>)（确认；upgrade；原 high；置信度 high）（后续：已在 `1e93a1ec` 提交）
- **[QST-03]** 大地图没有接入 UIController 面板栈：鼠标保持锁定，传送按钮点不到，游戏不暂停，输入穿透 — [Assets/Script/MapController/MapController.cs:23](<../../Assets/Script/MapController/MapController.cs#L23>)（确认；ui/input；原 high；置信度 high）
- **[SCN-04]** 胜利流程从未绑定 Boss，且 Victory 后的 Invoke 在 timeScale 为 0 时永远不会触发 — [Assets/Script/GameManager.cs:141](<../../Assets/Script/GameManager.cs#L141>)（确认；progression；原 high；置信度 high）

### 中（medium）：49 条

- **[BOSS-08]** Boss.controller 与 BossController 的参数契约不一致：移动和大部分攻击动画不会按预期播放 — [Assets/Animation/Boss.controller:547](<../../Assets/Animation/Boss.controller#L547>)（确认；animation；原 medium；置信度 high）
- **[BOSS-09]** ClawAttackLeft 的返回条件写反且剪辑循环：Boss 会卡在左爪攻击循环，死亡动画可能永不播放 — [Assets/Animation/Boss.controller:1150](<../../Assets/Animation/Boss.controller#L1150>)（确认；animation；原 medium；置信度 high）
- **[BOSS-11]** 冲锋生成的海浪激光及其碰撞特效永不销毁，留下看不见的永久伤害区 — [Assets/Script/Boss/BossController.cs:455](<../../Assets/Script/Boss/BossController.cs#L455>)（确认；lifecycle；原 medium；置信度 high）
- **[BOSS-12]** 弹体实现问题：水团是受重力的动态刚体却用 transform 移动；冰团减速无效、速度被衰减两次 — [Assets/Script/Boss/Projectile.cs:46](<../../Assets/Script/Boss/Projectile.cs#L46>)（确认；physics；原 medium；置信度 high）
- **[BOSS-13]** AI 直接改 transform：无寻路、无碰撞、不贴地，巡逻无边界，登场过场中即开始行动 — [Assets/Script/Boss/BossController.cs:271](<../../Assets/Script/Boss/BossController.cs#L271>)（确认；design；原 medium；置信度 high）
- **[BOSS-14]** 测试脚本 BossSystemTest 挂在 Level3 且启用：F1/F2 作弊热键与调试日志会进入正式构建 — [Assets/Scenes/Level3.unity:72182](<../../Assets/Scenes/Level3.unity#L72182>)（确认；test-code；原 medium；置信度 high）
- **[CMB-05]** 近战命中窗口没有边界：剑与拳脚 hitbox 常开、单次挥击不去重、可连点、无无敌帧 — [Assets/Script/WeaponSystem/SwordManager.cs:61](<../../Assets/Script/WeaponSystem/SwordManager.cs#L61>)（确认；combat-design；原 high；置信度 high）
- **[CMB-08]** Gorosaurus 预制体误挂追逐演出的 EnemyTrigger：接触后任意一次左键即删除怪物且不掉宝石 — [Assets/Prefabs/Gorosaurus.prefab:1300](<../../Assets/Prefabs/Gorosaurus.prefab#L1300>)（确认；design；原 high；置信度 medium）
- **[CMB-10]** Gorosaurus 唯一有效的受击体是脚下 0.6 m 的触发盒 — [Assets/Prefabs/Gorosaurus.prefab:1323](<../../Assets/Prefabs/Gorosaurus.prefab#L1323>)（确认；data-config；原 medium；置信度 medium）
- **[CMB-11]** Level1 狼的咬合判定是挂在动画骨骼上、受重力影响的动态刚体 — [Assets/Scenes/Level1.unity:27354](<../../Assets/Scenes/Level1.unity#L27354>)（确认；physics；原 medium；置信度 medium）
- **[CMB-12]** 魔法球是 Kinematic 刚体，AddForce 不起作用，Magic 本身也不造成伤害 — [Assets/Script/WeaponSystem/MagicAttack.cs:26](<../../Assets/Script/WeaponSystem/MagicAttack.cs#L26>)（确认；correctness；原 medium；置信度 high）
- **[CMB-13]** 武器解锁与弹药模型不一致：炸弹无限、炸弹道具无效、弓/魔法图标永不显示、Level3 投掷被锁 — [Assets/Script/WeaponSystem/BombThrow.cs:15](<../../Assets/Script/WeaponSystem/BombThrow.cs#L15>)（确认；design；原 medium；置信度 high）
- **[CMB-16]** 剑的伤害强化存放在每关重建的静态实例上：装备剑之前无法使用，换关即丢失 — [Assets/Script/SwordDamage.cs:9](<../../Assets/Script/SwordDamage.cs#L9>)（确认；state-management；原 medium；置信度 high）
- **[CMB-18]** EnemyController 行为缺陷：攻击不转向、判定窗口与动画脱节、巡逻和回位动画错误、缺少判空 — [Assets/Script/Enemy/EnemyController.cs:122](<../../Assets/Script/Enemy/EnemyController.cs#L122>)（确认；ai；原 medium；置信度 medium）
- **[ECO-03]** Bomb Skill 售价 10 金却没有任何使用效果，炸弹解锁链路也不存在 — [Assets/Items/Bomb Skill.asset:16](<../../Assets/Items/Bomb Skill.asset#L16>)（确认；经济/数据配置；原 high；置信度 high）
- **[ECO-05]** 酒、草药、钥匙、宝石等收集物没有任何消费方，物品条件检查是空实现 — [Assets/Script/TimelineTools/TimelineCondition.cs:324](<../../Assets/Script/TimelineTools/TimelineCondition.cs#L324>)（确认；任务/物品集成缺失；原 medium；置信度 high）
- **[ECO-08]** 船上仍可跳跃、冲刺、翻滚；冲刺会白扣技能点，并对已禁用的 CharacterController 调用 Move — [Assets/Script/PlayerController/PlayerController.cs:122](<../../Assets/Script/PlayerController/PlayerController.cs#L122>)（确认；输入/状态门控；原 medium；置信度 medium）
- **[ECO-10]** Sword Skill 的加成写在每关重建的玩家剑上，换关即丢失 — [Assets/Script/BagSystem/ItemSO.cs:47](<../../Assets/Script/BagSystem/ItemSO.cs#L47>)（确认；成长/持久化；原 medium；置信度 high）
- **[ECO-13]** 敌人测试伤害键 C 在发布版中仍然有效，可一键伤害全场敌人并刷出全部掉落 — [Assets/Script/Enemy/EnemyHealthController.cs:32](<../../Assets/Script/Enemy/EnemyHealthController.cs#L32>)（确认；经济漏洞/测试代码；原 medium；置信度 high）
- **[FLOW-05]** discoveredLocations 跨关共享且地点 ID 重复，会阻断 Level3 追逐 — [Assets/Script/MapController/LocationTrigger.cs:49](<../../Assets/Script/MapController/LocationTrigger.cs#L49>)（确认；state；原 high；置信度 high）
- **[FLOW-06]** 三个关卡的暂停菜单 Quit 无效，Level1/2 按钮音效丢失 — [Assets/Scenes/Level1.unity:80150](<../../Assets/Scenes/Level1.unity#L80150>)（确认；ui-wiring；原 medium；置信度 high）
- **[FLOW-07]** timeScale 与光标由 6 个脚本各自写入；普通对话不在面板栈中 — [Assets/Script/UIController.cs:137](<../../Assets/Script/UIController.cs#L137>)（确认；architecture/input；原 medium；置信度 medium）
- **[FLOW-08]** 追逐起点没有一次性保护，追逐中死亡也不会复位 — [Assets/ChaseTimeline/ChaseStart.cs:23](<../../Assets/ChaseTimeline/ChaseStart.cs#L23>)（确认；chase；原 medium；置信度 medium）
- **[FLOW-09]** 追逐交互脚本直接读旧版 Input，接近标志不复位，也不受暂停约束 — [Assets/ChaseTimeline/EnemyTrigger.cs:16](<../../Assets/ChaseTimeline/EnemyTrigger.cs#L16>)（确认；input；原 medium；置信度 high）
- **[NARR-04]** Level2 的 S21/S22/M02 任务在第三次对话时由信号直接完成，不需要任何物品 — [Assets/Script/TimelineTools/TimelineCondition.cs:328](<../../Assets/Script/TimelineTools/TimelineCondition.cs#L328>)（确认；quest-logic；原 high；置信度 high）
- **[NARR-06]** 剧情对话和过场期间不锁定玩家输入，WASD 还会同时切换对话选项 — [Assets/Script/PlayerController/PlayerController.cs:102](<../../Assets/Script/PlayerController/PlayerController.cs#L102>)（确认；input；原 medium；置信度 high）
- **[NARR-07]** TimelineManager.Play 不与正在播放的时间线互斥，可并发播放多段剧情 — [Assets/Script/TimelineTools/TimelineManager.cs:38](<../../Assets/Script/TimelineTools/TimelineManager.cs#L38>)（确认；concurrency；原 medium；置信度 medium）
- **[PLY-02]** 剑攻击协程被切换武器打断后，movementSpeed 永久停在 0 — [Assets/Script/WeaponSystem/SwordManager.cs:63](<../../Assets/Script/WeaponSystem/SwordManager.cs#L63>)（确认；correctness；原 high；置信度 high）
- **[PLY-04]** 着地检测会命中触发器，玩家在触发体积内能悬空行走、空中起跳 — [Assets/Script/PlayerController/PlayerController.cs:201](<../../Assets/Script/PlayerController/PlayerController.cs#L201>)（确认；physics；原 medium；置信度 high）
- **[PLY-05]** 空格被三个脚本同时轮询；跑酷和落地期间 PlayerController 仍会跳、冲刺、翻滚和转身 — [Assets/zhini/Parkour/ParkourController.cs:16](<../../Assets/zhini/Parkour/ParkourController.cs#L16>)（确认；input；原 medium；置信度 high）
- **[PLY-08]** LedgeCheck 落地逻辑：滞空期间每帧启动协程，刚离开边缘就播放落地动画，标志位泄漏 — [Assets/zhini/Parkour/LedgeCheck.cs:80](<../../Assets/zhini/Parkour/LedgeCheck.cs#L80>)（确认；correctness；原 medium；置信度 medium）
- **[PLY-09]** 地形放在 Barrier 层，跑酷障碍、落地地面和普通地形共用一层 — [Assets/Scenes/Level1.unity:15761](<../../Assets/Scenes/Level1.unity#L15761>)（确认；design；原 medium；置信度 medium）
- **[PLY-11]** 死亡流程：在 TakeDamage 内同步回满并传送，GameOver 不可达，没有反馈、无敌时间和状态复位 — [Assets/Script/PlayerController/PlayerHealthSystem.cs:140](<../../Assets/Script/PlayerController/PlayerHealthSystem.cs#L140>)（确认；design；原 medium；置信度 high）
- **[PRJ-04]** Level1 使用的树预制体（位于 URP 目录）引用仅支持 HDRP 的 Shader Graph 材质，在 URP 下显示为洋红 — [Assets/zhini/Realistic Tree/Prefabs/URP/Birch/Birch 4.prefab:4909](<../../Assets/zhini/Realistic Tree/Prefabs/URP/Birch/Birch 4.prefab#L4909>)（确认；rendering；原 high；置信度 high）
- **[PRJ-05]** 构建中仍有使用内置管线 surface shader 的材质（村民帽子、冰雨技能），在 URP 下显示为洋红 — [Assets/Script/AI Character/Prefab/Male1.prefab:1144](<../../Assets/Script/AI Character/Prefab/Male1.prefab#L1144>)（确认；rendering；原 medium；置信度 high）
- **[PRJ-08]** 仓库 pack 15.95 GiB 且未使用 Git LFS，单个文件已接近 GitHub 100 MiB 硬上限 — [Assets/MedievalKingdomUI/Artworks/PSD_source/Settings.psd](<../../Assets/MedievalKingdomUI/Artworks/PSD_source/Settings.psd>)（确认；repository；原 high；置信度 high）
- **[PRJ-09]** 资产包多次重复导入（7.93 GiB 完全重复），约 79% 的资产不在构建闭包内 — [Assets/zhini/TerrainSampleAssets](<../../Assets/zhini/TerrainSampleAssets>)（确认；repository；原 medium；置信度 medium）
- **[PRJ-11]** URP、HDRP、PPv2、Visual Scripting 同时存在，后三者在构建中没有运行时用途 — [Packages/manifest.json:15](<../../Packages/manifest.json#L15>)（确认；packages；原 medium；置信度 high）
- **[QST-02]** 地点 ID 跨关重名且发现集跨关保留：Level3 的 Cave（LocationTrigger1）可能无法激活，追逐不会开始 — [Assets/Script/MapController/LocationTrigger.cs:49](<../../Assets/Script/MapController/LocationTrigger.cs#L49>)（确认；logic/cross-scene-state；原 high；置信度 high）
- **[QST-04]** 地图点与传送点数据不一致：Level2 的 Spot 2 大小写不符，Level1 两个师父地图点传到同一位置，Spot1 和 Sword 没有目的地 — [Assets/Prefabs/UI/Canvas/MapCanvas 1.prefab:5393](<../../Assets/Prefabs/UI/Canvas/MapCanvas 1.prefab#L5393>)（确认；data-wiring；原 medium；置信度 high）
- **[QST-06]** 完成任务时不校验状态与目标：可从 NotStarted 直接变为 Completed，Level2 任务看完 Timeline 即完成 — [Assets/Script/QuestSystem/QuestManager.cs:138](<../../Assets/Script/QuestSystem/QuestManager.cs#L138>)（确认；quest-logic；原 medium；置信度 medium）
- **[QST-07]** M03 和 S23 没有任何完成途径，PanDing 的 Boss 解锁与任务系统无关 — [Assets/Prefabs/Quest/S23.asset:25](<../../Assets/Prefabs/Quest/S23.asset#L25>)（确认；quest-logic/content；原 medium；置信度 high）
- **[QST-08]** 宝箱打开后没有奖励；Level2 宝箱脚本被禁用却仍可交互，盖子初始就是打开角度 — [Assets/Script/Interaction/TreasureChest.cs:90](<../../Assets/Script/Interaction/TreasureChest.cs#L90>)（确认；gameplay/content；原 medium；置信度 high）
- **[QST-09]** 宝箱射线从角色脚底沿身体朝向发射，射程 15 m 且不受墙体遮挡，还要求连续多帧命中，开箱不稳定 — [Assets/Script/Interaction/PlayerInteraction.cs:29](<../../Assets/Script/Interaction/PlayerInteraction.cs#L29>)（确认；interaction/ux；原 medium；置信度 medium）
- **[QST-10]** MapSystem 的世界坐标到地图坐标仍是 1:1 占位实现，任务标记落在地图外；无标记时完成状态被改成进行中 — [Assets/Script/QuestSystem/MapSystem.cs:121](<../../Assets/Script/QuestSystem/MapSystem.cs#L121>)（确认；map/ui；原 medium；置信度 high）
- **[SCN-05]** 跨关 locationID 重名，加上常驻的 discoveredLocations，使 Level3 的 Cave 无法开启追逐 — [Assets/Scenes/Level3.unity:41319](<../../Assets/Scenes/Level3.unity#L41319>)（确认；content-data；原 high；置信度 high）
- **[SCN-06]** Level1 地图传送目标错误：Master2 指向 Master1，Spot1 和 Sword 为空 — [Assets/Scenes/Level1.unity:81967](<../../Assets/Scenes/Level1.unity#L81967>)（确认；scene-wiring；原 medium；置信度 high）
- **[SCN-11]** 构建场景中残留调试和作弊组件（如按 F1 直接伤害 Boss） — [Assets/Scenes/Level3.unity:72175](<../../Assets/Scenes/Level3.unity#L72175>)（确认；debug-leftover；原 medium；置信度 high）
- **[SCN-12]** Level2 和 Level3 有 6 处网格、材质或字体的 GUID 无法解析 — [Assets/Scenes/Level2.unity:65136](<../../Assets/Scenes/Level2.unity#L65136>)（确认；asset-integrity；原 medium；置信度 high）

### 低（low）：113 条

- **[BOSS-10]** BossAnimationEvents 完全未接线：所有剪辑都没有动画事件，且特效字段指向带伤害脚本的预制体 — [Assets/Script/Boss/BossAnimationEvents.cs:24](<../../Assets/Script/Boss/BossAnimationEvents.cs#L24>)（确认；dead-code；原 medium；置信度 high）
- **[BOSS-15]** BossHealthBarSimple 在 Boss 死亡后每帧启动一个隐藏协程，冻结时间时无限累积 — [Assets/Script/Boss/BossHealthBarSimple.cs:166](<../../Assets/Script/Boss/BossHealthBarSimple.cs#L166>)（确认；performance；原 medium；置信度 high）
- **[BOSS-17]** 其余 4 个测试脚本未被使用却编译进 Assembly-CSharp，含过时 API 与无效逻辑 — [Assets/Script/Boss/BossCombatTest.cs:150](<../../Assets/Script/Boss/BossCombatTest.cs#L150>)（确认；test-code；原 low；置信度 high）
- **[BOSS-18]** BossController 健壮性与死代码：HP 不钳制、未激活时可被扣血、外部单例无空检查、日志与实现不符 — [Assets/Script/Boss/BossController.cs:549](<../../Assets/Script/Boss/BossController.cs#L549>)（确认；robustness；原 low；置信度 high）
- **[BOSS-19]** TidalWaveDamage.cs 为非 UTF-8 编码，Boss 目录内文档与实现不符 — [Assets/Script/Boss/TidalWaveDamage.cs:6](<../../Assets/Script/Boss/TidalWaveDamage.cs#L6>)（确认；maintainability；原 low；置信度 high）
- **[CMB-14]** 箭矢永不销毁并无限下落；搭在弦上的箭也能伤人，且会穿透 — [Assets/Script/WeaponSystem/BowManager.cs:49](<../../Assets/Script/WeaponSystem/BowManager.cs#L49>)（确认；resource；原 medium；置信度 high）
- **[CMB-15]** 调试键 C 会伤害场景中所有敌人，并随正式版发布 — [Assets/Script/Enemy/EnemyHealthController.cs:32](<../../Assets/Script/Enemy/EnemyHealthController.cs#L32>)（确认；debug-leftover；原 medium；置信度 high）
- **[CMB-17]** Level3 的 Gorosaurus (4) 不在任何 NavMeshSurface 体积内；存在无引用的烘焙数据 — [Assets/Scenes/Level3.unity:28280](<../../Assets/Scenes/Level3.unity#L28280>)（确认；navigation；原 medium；置信度 medium）
- **[CMB-19]** Boss 冰弹的减速依赖从未挂载的 PlayerMovement；命中玩家时没有判空 — [Assets/Script/Boss/Projectile.cs:162](<../../Assets/Script/Boss/Projectile.cs#L162>)（确认；correctness；原 medium；置信度 high）
- **[CMB-20]** 死代码、测试代码和误导性字段 — [Assets/Script/WeaponSystem/IDamageable.cs:3](<../../Assets/Script/WeaponSystem/IDamageable.cs#L3>)（确认；maintainability；原 low；置信度 high）
- **[CMB-21]** 武器 HUD 相关静态单例没有清理和判空，耦合过紧 — [Assets/Script/PlayerController/PlayerController.cs:303](<../../Assets/Script/PlayerController/PlayerController.cs#L303>)（确认；architecture；原 low；置信度 medium）
- **[CMB-22]** 爆炸和死亡特效从不销毁；狼死亡后留下空的根物体 — [Assets/Script/WeaponSystem/Bomb.cs:35](<../../Assets/Script/WeaponSystem/Bomb.cs#L35>)（确认；resource；原 low；置信度 high）
- **[CMB-23]** NPC 路点运行时缺少容错；生成器永远选不到最后一个路点；贴地射线不过滤；与根运动冲突 — [Assets/Script/AI Character/Prefab/AISpawner.cs:30](<../../Assets/Script/AI Character/Prefab/AISpawner.cs#L30>)（确认；robustness；原 low；置信度 medium）
- **[CMB-24]** 路点 Gizmo 的 next 分支误用 previousWayPoint；创建工具不支持撤销、不闭环 — [Assets/Editor/WaypointEditor.cs:40](<../../Assets/Editor/WaypointEditor.cs#L40>)（确认；editor-tooling；原 low；置信度 high）
- **[CMB-25]** AnimalMoving 依赖 Terrain.activeTerrain 且没有处理零长度路径 — [Assets/lyyAsset/Scripts/AnimalMoving.cs:45](<../../Assets/lyyAsset/Scripts/AnimalMoving.cs#L45>)（确认；robustness；原 low；置信度 medium）
- **[ECO-06]** 码头任务门槛实际要靠 debugBypassQuestCheck 才能通过，关掉后玩家可能被困在船上 — [Assets/Script/BoatSystem/DockingPoint.cs:175](<../../Assets/Script/BoatSystem/DockingPoint.cs#L175>)（确认；船只/任务门槛；原 medium；置信度 high）
- **[ECO-07]** 四个码头都没有设置下船点，玩家会被放到码头触发区中心 — [Assets/Scenes/Level2.unity:6781](<../../Assets/Scenes/Level2.unity#L6781>)（确认；船只/关卡配置；原 medium；置信度 medium）
- **[ECO-09]** 船与码头在发布场景中保留了逐帧调试日志、无效动画参数和每帧物理查询 — [Assets/Script/BoatSystem/Boat.cs:112](<../../Assets/Script/BoatSystem/Boat.cs#L112>)（确认；性能/日志；原 medium；置信度 high）
- **[ECO-11]** 任务物品的禁售规则和用途文本写死在代码里，任务完成后多出的材料永远无法处理 — [Assets/Script/ShopSystem/ShopController.cs:159](<../../Assets/Script/ShopSystem/ShopController.cs#L159>)（确认；硬编码/任务物品；原 medium；置信度 high）
- **[ECO-12]** 驾船用旧输入且不受菜单和演出门控，运动学 Translate 没有碰撞和水域边界 — [Assets/Script/BoatSystem/Boat.cs:78](<../../Assets/Script/BoatSystem/Boat.cs#L78>)（确认；船只/输入与物理；原 medium；置信度 high）
- **[ECO-14]** 码头只记录一条船和一个玩家，识别船只时只看碰撞体所在的物体 — [Assets/Script/BoatSystem/DockingPoint.cs:99](<../../Assets/Script/BoatSystem/DockingPoint.cs#L99>)（确认；船只/健壮性；原 low；置信度 medium）
- **[ECO-15]** BoatManager 与码头的多个字段无人使用，并调用已过时的 FindObjectsOfType — [Assets/Script/BoatSystem/BoatManager.cs:29](<../../Assets/Script/BoatSystem/BoatManager.cs#L29>)（确认；死代码/过时 API；原 low；置信度 high）
- **[ECO-16]** 买价绑定在行号而不是商品上：Level2 换商品后价格失衡，上限类效果可无限叠加 — [Assets/Script/ShopSystem/ShopController.cs:147](<../../Assets/Script/ShopSystem/ShopController.cs#L147>)（确认；经济平衡/数据耦合；原 low；置信度 high）
- **[ECO-17]** 清除选择时整体替换 confirmButton.onClick，会连 Inspector 中配置的监听一起清掉 — [Assets/Script/ShopSystem/ShopController.cs:201](<../../Assets/Script/ShopSystem/ShopController.cs#L201>)（确认；UI 事件；原 low；置信度 high）
- **[ECO-18]** 测试物品、测试资产和未解决的 meta 合并冲突仍留在工程中 — [Assets/MedievalKingdomUI/Front/LiberationSans SDF.asset.meta:2](<../../Assets/MedievalKingdomUI/Front/LiberationSans SDF.asset.meta#L2>)（确认；资产卫生；原 low；置信度 high）
- **[ECO-19]** 物品注册表有两份，用哪份取决于启动路径；物品之间只靠字符串关联（未发现重复 ID） — [Assets/Scenes/Level1.unity:41932](<../../Assets/Scenes/Level1.unity#L41932>)（确认；数据模型/ID；原 low；置信度 high）
- **[ECO-20]** 任务奖励从不发放，钱包和背包没有存档，宝箱也不给奖励 — [Assets/Script/QuestSystem/QuestManager.cs:177](<../../Assets/Script/QuestSystem/QuestManager.cs#L177>)（确认；经济闭环/持久化；原 low；置信度 high）
- **[ECO-23]** 余额标签在所有关卡都显示预留船资；船资逻辑用硬编码的场景路径识别 Level1 — [Assets/Script/UIController.cs:226](<../../Assets/Script/UIController.cs#L226>)（确认；UI/硬编码；原 low；置信度 high）
- **[ECO-24]** 交付报告中的拾取规则与当前实现不一致 — [Reports/Task-006-C/Level1-Inventory.md:7](<../../Reports/Task-006-C/Level1-Inventory.md#L7>)（确认；文档漂移；原 low；置信度 high）
- **[FLOW-04]** GameManager 的胜利、失败与 Boss 血条逻辑全部不可达 — [Assets/Script/GameManager.cs:141](<../../Assets/Script/GameManager.cs#L141>)（确认；dead-logic；原 high；置信度 high）
- **[FLOW-10]** 没有存档系统；检查点恢复分支是死代码；Level2 没有检查点 — [Assets/Script/CheckPoint/CheckpointResetter.cs:11](<../../Assets/Script/CheckPoint/CheckpointResetter.cs#L11>)（确认；persistence；原 medium；置信度 high）
- **[FLOW-11]** NotificationCanvas 对非根对象调用 DontDestroyOnLoad，且从未被使用 — [Assets/Script/UI/NotificationCanvas.cs:25](<../../Assets/Script/UI/NotificationCanvas.cs#L25>)（确认；persistence；原 low；置信度 high）
- **[FLOW-12]** MenuAudioManager 是伪单例，按钮音效与 BGM 共用对象，追逐时被一并关闭；BGM 大多不循环 — [Assets/Script/MenuAudioManager.cs:18](<../../Assets/Script/MenuAudioManager.cs#L18>)（确认；audio；原 low；置信度 medium）
- **[FLOW-13]** 使用 Cinemachine 与 Unity 6000.6 的过时 API：能编译但有警告 — [Assets/Script/CineMachineShake.cs:16](<../../Assets/Script/CineMachineShake.cs#L16>)（确认；compat；原 low；置信度 medium）
- **[FLOW-14]** 死代码、孤立 Signal 与遗留数据 — [Assets/ChaseTimeline/ChaseTimeline3.playable:685](<../../Assets/ChaseTimeline/ChaseTimeline3.playable#L685>)（确认；dead-code；原 low；置信度 high）
- **[FLOW-15]** 场景路径、build index、任务 ID 与票价硬编码，并留有开发跳关热键 — [Assets/Script/GameManager.cs:20](<../../Assets/Script/GameManager.cs#L20>)（确认；maintainability；原 low；置信度 high）
- **[FLOW-16]** 关键 UI 与菜单回调缺少空检查 — [Assets/Script/UIManager.cs:235](<../../Assets/Script/UIManager.cs#L235>)（确认；robustness；原 low；置信度 high）
- **[FLOW-17]** 未使用的 RestartGame/ResumeGame 与当前的异步加载和面板栈相冲突 — [Assets/Script/GameManager.cs:313](<../../Assets/Script/GameManager.cs#L313>)（确认；dead-logic；原 low；置信度 high）
- **[FLOW-18]** 每帧重复 SetActive 与大量空回调 — [Assets/Script/ChaseTrigger.cs:27](<../../Assets/Script/ChaseTrigger.cs#L27>)（确认；performance；原 low；置信度 high）
- **[FLOW-19]** UIController 同时承担 UI 外壳与 Level1 经济/任务规则 — [Assets/Script/UIController.cs:14](<../../Assets/Script/UIController.cs#L14>)（确认；architecture；原 low；置信度 high）
- **[FLOW-20]** 返回主菜单时整个关卡场景保持加载，并依赖手工维护的常驻对象列表 — [Assets/Script/GameManager.cs:229](<../../Assets/Script/GameManager.cs#L229>)（确认；memory/state；原 low；置信度 medium）
- **[NARR-08]** 追逐触发器每帧调用 TryPlayTimeline，状态耗尽后仍每帧输出 Debug.Log — [Assets/Script/TimelineTools/TimelineTrigger.cs:75](<../../Assets/Script/TimelineTools/TimelineTrigger.cs#L75>)（确认；performance；原 medium；置信度 high）
- **[NARR-11]** 打字机效果逐帧拼接字符串：速度依赖帧率、不可跳过、富文本标签逐字暴露 — [Assets/Script/DialogueSystem/DialogueManager.cs:166](<../../Assets/Script/DialogueSystem/DialogueManager.cs#L166>)（确认；performance；原 medium；置信度 high）
- **[NARR-12]** “Batch Set Speaker” 菜单会用文件路径覆盖全部对话节点的说话人且不可撤销；迁移工具永远不会迁移 — [Assets/Script/DialogueSystem/DialogueNodeMigrationTool.cs:193](<../../Assets/Script/DialogueSystem/DialogueNodeMigrationTool.cs#L193>)（确认；editor-tooling；原 medium；置信度 high）
- **[NARR-15]** Level3 的 DestoryObject 没有目标，其信号也从未被发出（无效接线） — [Assets/Scenes/Level3.unity:31855](<../../Assets/Scenes/Level3.unity#L31855>)（确认；dead-wiring；原 low；置信度 high）
- **[NARR-17]** DialogueNode 自定义 Inspector 隐藏了 showPassageBalance/finishTimelineOnExit，句子数量也没有下限 — [Assets/Script/DialogueSystem/Editor/DialogueNodeEditor.cs:49](<../../Assets/Script/DialogueSystem/Editor/DialogueNodeEditor.cs#L49>)（确认；editor-tooling；原 low；置信度 high）
- **[NARR-18]** 测试组件随场景发布，且存在大量未使用或过期的代码 — [Assets/Script/TimelineTools/SimpleQuestTester.cs:43](<../../Assets/Script/TimelineTools/SimpleQuestTester.cs#L43>)（确认；dead-code；原 low；置信度 high）
- **[NARR-19]** 场景中残留多个孤立的 PlayableDirector 和无效触发器 — [Assets/Scenes/Level3.unity:33753](<../../Assets/Scenes/Level3.unity#L33753>)（确认；scene-hygiene；原 low；置信度 medium）
- **[NARR-20]** TimelineTrigger 在运行时把碰撞体改为 Trigger，掩盖了场景配置错误；Level2/3 触发器缺少提示配置 — [Assets/Script/TimelineTools/TimelineTrigger.cs:31](<../../Assets/Script/TimelineTools/TimelineTrigger.cs#L31>)（确认；scene-config；原 low；置信度 high）
- **[NARR-21]** 任务 ID、船费和界面文案硬编码在代码中 — [Assets/Script/TimelineTools/TimelineCondition.cs:31](<../../Assets/Script/TimelineTools/TimelineCondition.cs#L31>)（确认；maintainability；原 low；置信度 high）
- **[NARR-22]** 故事页按 1..5 硬编码复制实现，单例每次访问都调用 GetComponent，缺少边界检查和持久化 — [Assets/Script/StorySystem/StoryManager.cs:29](<../../Assets/Script/StorySystem/StoryManager.cs#L29>)（确认；design；原 low；置信度 high）
- **[NARR-23]** 对话数据中的主角名称不一致（Ina / Sophia） — [Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start.asset:16](<../../Assets/Prefabs/Dialogue/L1_Chief/L1_Chief_Start.asset#L16>)（确认；content；原 low；置信度 medium）
- **[PLY-06]** 跑酷和落地脚本不遵守菜单、课程和离港时的输入屏蔽 — [Assets/zhini/Parkour/ParkourController.cs:14](<../../Assets/zhini/Parkour/ParkourController.cs#L14>)（确认；input；原 medium；置信度 high）
- **[PLY-07]** canMove 只拦截 PlayerMovement：乘船时仍能跳、冲刺、翻滚和换武器 — [Assets/Script/PlayerController/PlayerController.cs:150](<../../Assets/Script/PlayerController/PlayerController.cs#L150>)（确认；correctness；原 medium；置信度 medium）
- **[PLY-10]** Level2 关闭了玩家根运动，而跑酷和落地动画依赖未烘焙的根运动 — [Assets/Scenes/Level2.unity:84835](<../../Assets/Scenes/Level2.unity#L84835>)（确认；animation；原 medium；置信度 medium）
- **[PLY-12]** Boss 的减速和击退对当前玩家完全无效 — [Assets/Script/Boss/Projectile.cs:162](<../../Assets/Script/Boss/Projectile.cs#L162>)（确认；integration；原 medium；置信度 high）
- **[PLY-13]** CharacterController.enabled 被多个系统当作控制锁，没有所有权 — [Assets/Script/PlayerController/PlayerController.cs:212](<../../Assets/Script/PlayerController/PlayerController.cs#L212>)（确认；architecture；原 medium；置信度 medium）
- **[PLY-14]** ParkourController 动作循环：每帧调用 MatchTarget，在过渡中读取状态长度，日志刷屏，运行时状态写在共享 ScriptableObject 上 — [Assets/zhini/Parkour/ParkourController.cs:59](<../../Assets/zhini/Parkour/ParkourController.cs#L59>)（确认；correctness；原 medium；置信度 medium）
- **[PLY-15]** 新旧输入系统混用：玩法硬依赖 activeInputHandler=Both，项目级动作资源闲置 — [ProjectSettings/ProjectSettings.asset:955](<../../ProjectSettings/ProjectSettings.asset#L955>)（确认；input；原 medium；置信度 high）
- **[PLY-16]** 跳跃按固定 0.8 s 计时，着地检测晚一帧，没有下落速度上限和出界处理 — [Assets/Script/PlayerController/PlayerController.cs:350](<../../Assets/Script/PlayerController/PlayerController.cs#L350>)（确认；correctness；原 low；置信度 high）
- **[PLY-17]** 生命/技能 UI：回复期间每帧触发事件并分配字符串，背景血条协程不会结束且不可见 — [Assets/Script/HealthBarUI.cs:258](<../../Assets/Script/HealthBarUI.cs#L258>)（确认；performance；原 low；置信度 high）
- **[PLY-18]** 过场时间轴直接驱动玩家 Animator，但不锁定玩家输入 — [Assets/Scenes/Level2.unity:31359](<../../Assets/Scenes/Level2.unity#L31359>)（确认；cinematics；原 low；置信度 low）
- **[PLY-19]** 乘船时 Boat 每帧写入不存在的 Animator 参数并打印日志 — [Assets/Script/BoatSystem/Boat.cs:65](<../../Assets/Script/BoatSystem/Boat.cs#L65>)（确认；performance；原 low；置信度 high）
- **[PLY-20]** 调试和测试用的健康代码会随构建发布 — [Assets/Prefabs/Player 1.prefab:2688](<../../Assets/Prefabs/Player 1.prefab#L2688>)（确认；maintainability；原 low；置信度 high）
- **[PLY-21]** 遗留和重复的玩家实现与预制体 — [Assets/Prefabs/Player.prefab:1437](<../../Assets/Prefabs/Player.prefab#L1437>)（确认；maintainability；原 low；置信度 high）
- **[PLY-22]** 单例和引用没有判空 — [Assets/Script/PlayerController/PlayerController.cs:124](<../../Assets/Script/PlayerController/PlayerController.cs#L124>)（确认；robustness；原 low；置信度 medium）
- **[PLY-23]** FreeLook 跟随 mixamorig:Head 骨骼，动画会带着相机晃动 — [Assets/Scenes/Level1.unity:79675](<../../Assets/Scenes/Level1.unity#L79675>)（确认；camera；原 low；置信度 medium）
- **[PLY-24]** 运行时脚本引用了测试库 NUnit 和用不到的 Cryptography 命名空间 — [Assets/zhini/Parkour/ParkourController.cs:1](<../../Assets/zhini/Parkour/ParkourController.cs#L1>)（确认；build；原 low；置信度 low）
- **[PLY-25]** InputManager 名不副实，光标状态有五处写入 — [Assets/Script/PlayerController/InputManager.cs:24](<../../Assets/Script/PlayerController/InputManager.cs#L24>)（确认；design；原 low；置信度 medium）
- **[PLY-26]** PlayerHealthSystem 单例细节：Destroy(this) 留下空对象，公开可写字段能绕过事件 — [Assets/Script/PlayerController/PlayerHealthSystem.cs:46](<../../Assets/Script/PlayerController/PlayerHealthSystem.cs#L46>)（确认；design；原 low；置信度 high）
- **[PLY-27]** 跑酷配置中的死项：JumpWall1 永不触发，BarrierChecker 组件被禁用，高度区间有空档 — [Assets/zhini/Parkour/ParkourAction/JumpWall1.asset:16](<../../Assets/zhini/Parkour/ParkourAction/JumpWall1.asset#L16>)（确认；content；原 low；置信度 high）
- **[PRJ-06]** 943 个模型使用已不受支持的 MaterialLocation.External（Editor.log 中有 12,270 条警告） — [Logs/Editor.log:35813](<../../Logs/Editor.log#L35813>)（确认；assets-upgrade；原 medium；置信度 medium）
- **[PRJ-07]** 4 个 .meta 文件提交了合并/stash 冲突标记，导致 GUID 冲突风险和断链 — [Assets/Epic Toon FX/Demo/Missile Prefabs/Bullet/BulletSmallBlueOBJ.prefab.meta:2](<../../Assets/Epic Toon FX/Demo/Missile Prefabs/Bullet/BulletSmallBlueOBJ.prefab.meta#L2>)（确认；asset-integrity；原 medium；置信度 high）
- **[PRJ-13]** 使用了 6.6 中已弃用（警告级）的 Find* API，共 22 处 — [Assets/Script/Boss/BossCombatTest.cs:18](<../../Assets/Script/Boss/BossCombatTest.cs#L18>)（确认；api-deprecation；原 low；置信度 high）
- **[PRJ-14]** CineMachineShake 使用已弃用的 CinemachineVirtualCamera，且没有被任何场景引用 — [Assets/Script/CineMachineShake.cs:8](<../../Assets/Script/CineMachineShake.cs#L8>)（确认；dead-code；原 low；置信度 high）
- **[PRJ-15]** 新旧输入系统并存，玩家控制仍依赖 6.6 已标记弃用的 Input Manager — [ProjectSettings/ProjectSettings.asset:955](<../../ProjectSettings/ProjectSettings.asset#L955>)（确认；input；原 medium；置信度 high）
- **[PRJ-16]** Player Settings 仍是 URP 空模板的默认值 — [ProjectSettings/ProjectSettings.asset:16](<../../ProjectSettings/ProjectSettings.asset#L16>)（确认；build-settings；原 low；置信度 high）
- **[PRJ-17]** UOS Launcher 加密模块硬编码 AES 密钥并使用全零 IV（模块本身未被使用） — [Assets/Assest/UOSLauncherEncrypt/EncryptKey.cs:5](<../../Assets/Assest/UOSLauncherEncrypt/EncryptKey.cs#L5>)（确认；security；原 low；置信度 medium）
- **[PRJ-18]** unity-mcp 以 beta 版本地 tgz 引入，带编辑器本地 TCP 控制端口和全平台运行时程序集 — [Packages/manifest.json:3](<../../Packages/manifest.json#L3>)（确认；tooling；原 low；置信度 medium）
- **[PRJ-19]** 三份 TMP Settings 分别位于不同的 Resources 目录 — [Assets/zhini/TextMesh Pro/Resources/TMP Settings.asset](<../../Assets/zhini/TextMesh Pro/Resources/TMP Settings.asset>)（确认；assets；原 low；置信度 high）
- **[PRJ-20]** 性能测试的运行产物被提交到 Assets/Resources，会随包发布 — [Assets/Resources/PerformanceTestRunInfo.json](<../../Assets/Resources/PerformanceTestRunInfo.json>)（确认；privacy；原 low；置信度 high）
- **[PRJ-21]** PC_Renderer 中残留一个缺失脚本的 "Underwater" 子资产 — [Assets/Settings/PC_Renderer.asset:12](<../../Assets/Settings/PC_Renderer.asset#L12>)（确认；rendering-settings；原 low；置信度 high）
- **[PRJ-22]** 构建场景和玩家预制体中存在缺失脚本 — [Assets/Scenes/Level1.unity:19607](<../../Assets/Scenes/Level1.unity#L19607>)（确认；assets；原 low；置信度 high）
- **[PRJ-23]** WaterWorks 体积水着色器在 URP 17.6 下编译失败，相关脚本在编辑模式下每帧改写 Resources 中的材质 — [Assets/zhini/WaterWorks/Scripts/Water_Settings.cs:23](<../../Assets/zhini/WaterWorks/Scripts/Water_Settings.cs#L23>)（确认；shaders；原 low；置信度 medium）
- **[PRJ-24]** 提交了孤立的文件夹 .meta 和 Unity 无法导入的源文件 — [Logs/Editor.log:297](<../../Logs/Editor.log#L297>)（确认；repository；原 low；置信度 high）
- **[PRJ-25]** 存在多套未使用的渲染管线资产副本 — [Assets/zhini/Settings/PC_RPAsset.asset](<../../Assets/zhini/Settings/PC_RPAsset.asset>)（确认；rendering-settings；原 low；置信度 medium）
- **[PRJ-26]** 存在已弃用或多余的开发包，以及两套版本控制配置 — [Packages/manifest.json:10](<../../Packages/manifest.json#L10>)（确认；packages；原 low；置信度 medium）
- **[QST-05]** QuestManager 是场景级且无存档，跨关后任务状态丢失；Level2 码头只靠 debugBypassQuestCheck 才能使用 — [Assets/Script/QuestSystem/QuestManager.cs:18](<../../Assets/Script/QuestSystem/QuestManager.cs#L18>)（确认；architecture/persistence；原 medium；置信度 high）
- **[QST-11]** 任务 ID、场景路径和 NPC 文本硬编码在代码和场景字符串中，QuestData 的奖励、等级、物品、前置等字段基本未使用 — [Assets/Script/QuestSystem/QuestManager.cs:60](<../../Assets/Script/QuestSystem/QuestManager.cs#L60>)（确认；maintainability；原 medium；置信度 high）
- **[QST-12]** isNearTeleporter 是单个全局布尔值，死亡重生、区域重叠或触发器被禁用后会失真 — [Assets/Script/MapController/LocationTrigger.cs:29](<../../Assets/Script/MapController/LocationTrigger.cs#L29>)（确认；state/logic；原 low；置信度 medium）
- **[QST-13]** UpdateQuestObjective 直接修改 QuestData 资产里的进度字段 — [Assets/Script/QuestSystem/QuestManager.cs:119](<../../Assets/Script/QuestSystem/QuestManager.cs#L119>)（确认；data-integrity；原 low；置信度 high）
- **[QST-14]** 遗留未使用的组件、调试脚本和陈旧序列化字段 — [Assets/Script/QuestSystem/QuestUIController.cs:20](<../../Assets/Script/QuestSystem/QuestUIController.cs#L20>)（确认；dead-code；原 low；置信度 high）
- **[QST-15]** 任务资产存在重复 ID、占位内容和复制粘贴的描述 — [Assets/Prefabs/Quest/quest1.asset:15](<../../Assets/Prefabs/Quest/quest1.asset#L15>)（确认；data；原 low；置信度 high）
- **[QST-16]** 对 UnityEngine.Object 使用 ?. 运算符，绕过 Unity 的已销毁判空；静态单例从不清空 — [Assets/Script/QuestSystem/QuestManager.cs:101](<../../Assets/Script/QuestSystem/QuestManager.cs#L101>)（确认；unity-api；原 low；置信度 high）
- **[QST-17]** PanDing 判定缺少空引用保护和“已解锁”锁存，默认 Tag 未定义，脚本使用 GBK 编码 — [Assets/Script/QuestSystem/PanDing/AreaManager.cs:23](<../../Assets/Script/QuestSystem/PanDing/AreaManager.cs#L23>)（确认；robustness；原 low；置信度 medium）
- **[QST-18]** 小地图：多数图标没有目标而被移到 float.MaxValue，缺少 player 判空，Level2 的正交尺寸覆盖无效 — [Assets/Script/MiniMap/MiniMapIcon.cs:30](<../../Assets/Script/MiniMap/MiniMapIcon.cs#L30>)（确认；minimap/performance；原 low；置信度 high）（后续：float.MaxValue 和 player 判空两项已在 `608a6e94` 修复）
- **[QST-19]** 提示文字直接拼接内部 ID；Level1 的中文提示使用没有中文字形的默认字体；E、M、J 键写死且只支持键盘 — [Assets/Script/MapController/LocationTrigger.cs:15](<../../Assets/Script/MapController/LocationTrigger.cs#L15>)（确认；localization/input；原 low；置信度 high）
- **[QST-20]** 交互与地图组件的依赖较脆弱：WorldInteraction 由 UIManager 运行时添加且缺少判空，重叠区域只按距离和朝向打分 — [Assets/Script/Interaction/WorldInteraction.cs:73](<../../Assets/Script/Interaction/WorldInteraction.cs#L73>)（确认；architecture/robustness；原 low；置信度 medium）
- **[QST-21]** 任务栏无法隐藏、从不显示进度，Level2 和 Level3 不显示目标 — [Assets/Script/QuestSystem/QuestUI.cs:67](<../../Assets/Script/QuestSystem/QuestUI.cs#L67>)（确认；ui；原 low；置信度 high）
- **[SCN-07]** Level2 的 Spot 2 传送点无法被发现：组件已禁用、ID 大小写不一致、Timeline 为空 — [Assets/Scenes/Level2.unity:56919](<../../Assets/Scenes/Level2.unity#L56919>)（确认；content-data；原 medium；置信度 high）
- **[SCN-08]** 三个关卡暂停菜单的 Quit 按钮全部失效：目标为空，或绑在会被销毁的副本上 — [Assets/Scenes/Level1.unity:80150](<../../Assets/Scenes/Level1.unity#L80150>)（确认；scene-wiring；原 medium；置信度 high）
- **[SCN-09]** Treasure.prefab 内含一个指向自身且 m_SourcePrefab 为 0 的破损嵌套实例 — [Assets/Prefabs/Treasure.prefab:10531](<../../Assets/Prefabs/Treasure.prefab#L10531>)（确认；asset-integrity；原 medium；置信度 medium）
- **[SCN-10]** Level3 使用 SampleScene 目录下 339 MB 的过期烘焙数据，以及第三方包的 LightingSettings — [Assets/Scenes/Level3.unity:96](<../../Assets/Scenes/Level3.unity#L96>)（确认；lighting-performance；原 medium；置信度 medium）
- **[SCN-13]** 第三方包重复导入，Resources 中有 3 份 TMP Settings，另有 91 个不在构建中的 demo 场景 — [Assets/TextMesh Pro/Resources/TMP Settings.asset](<../../Assets/TextMesh Pro/Resources/TMP Settings.asset>)（确认；project-hygiene；原 medium；置信度 medium）
- **[SCN-14]** 3 个丢失脚本：TerrainGroup（2 个场景）、Deer (2) 的移动脚本、Player.prefab 中的旧 PlayerController — [Assets/Scenes/Level1.unity:19607](<../../Assets/Scenes/Level1.unity#L19607>)（确认；asset-integrity；原 low；置信度 high）
- **[SCN-15]** 关卡内常驻单例的副本在正常流程中静默丢弃按关覆盖的配置 — [Assets/Scenes/Level2.unity:19392](<../../Assets/Scenes/Level2.unity#L19392>)（确认；singleton-lifecycle；原 low；置信度 high）
- **[SCN-16]** 重复或未使用的 prefab：Player.prefab、UI/Manager/GameManager.prefab 等 — [Assets/Prefabs/Player.prefab](<../../Assets/Prefabs/Player.prefab>)（确认；project-hygiene；原 low；置信度 high）
- **[SCN-17]** NotificationCanvas 对非根对象调用 DontDestroyOnLoad，且整个类没有实际用途 — [Assets/Script/UI/NotificationCanvas.cs:25](<../../Assets/Script/UI/NotificationCanvas.cs#L25>)（确认；dead-code；原 low；置信度 high）
- **[SCN-18]** “从未引用”的 28 个脚本经核实：21 个确实是死代码，7 个仍被使用 — [Assets/Script/Projectile.cs](<../../Assets/Script/Projectile.cs>)（确认；dead-code；原 low；置信度 high）
- **[SCN-19]** 任务数据重复：Level2 注册了两次 S23，quest1 与 M01 的 questID 相同 — [Assets/Scenes/Level2.unity:60606](<../../Assets/Scenes/Level2.unity#L60606>)（确认；content-data；原 low；置信度 high）
- **[SCN-20]** Home 的 Option 按钮只播放音效；主菜单有两台 Base 相机同时渲染 — [Assets/Scenes/Home.unity:1504](<../../Assets/Scenes/Home.unity#L1504>)（确认；scene-wiring；原 low；置信度 high）
- **[SCN-21]** 8 个未被引用的 NavMesh 烘焙资产 — [Assets/Scenes/Level1/NavMesh-NavMeshArea_1.asset](<../../Assets/Scenes/Level1/NavMesh-NavMeshArea_1.asset>)（确认；project-hygiene；原 low；置信度 high）
- **[SCN-22]** 场景路径、关卡顺序和 PlayerPrefs 键名都是硬编码 — [Assets/Script/GameManager.cs:20](<../../Assets/Script/GameManager.cs#L20>)（确认；maintainability；原 low；置信度 high）
