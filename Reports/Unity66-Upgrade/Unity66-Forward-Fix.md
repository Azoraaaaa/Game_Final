# Unity 6000.6 向前修复记录

日期：2026-12-07 · 分支：`feature/game-flow-fix` · 基线（下文简称 HEAD）：`53f282a4`（Unity 6000.1.7f1） · 现状：已升级到 Unity 6000.6.12f1，全部改动拆成 5 个提交（见第 6 节）

> 本记录接续 [项目分析报告](../Project-Analysis/Project-Analysis-2026-12-07.md) 第 2 节。团队已决定走“路线 A：向前升级到 6.6”。下文的运行时结论都来自编辑器 Play Mode 实测，驱动工具是 Unity CLI 1.0.1 + `com.unity.pipeline` 1.0.1。

---

## 0. 结论

1. **能编译了。** 5 个文件共 12 处改动。用 6.6 自带的 Roslyn 加编辑器自己的 Bee 响应文件编译，3 个受影响程序集都是 0 错误；编辑器里也出现了 `Tundra build success`，域重载正常。
2. **能玩了。** Home → PLAY → Level1 流程正常。Level2、Level3 都能加载并渲染，截图里没有洋红色材质，HUD、小地图、交互提示都正常。改过的 WaterCausticsEffect 在 Level3 实际运行，没有报错。评审另外发现 Level1 有两种树会显示成洋红色，这是升级前就有的问题，见 5.5。
3. **新发现的运行时问题已修复并实测。** 修复前，Level1、Level2 中控制台每帧刷出 65–130 条 `Assertion failed on expression: 'IsFinite(distanceForSort)'`。根因是 `MiniMapIcon.cs` 把没有目标的小地图图标挪到 `float.MaxValue`，这一点已用 A/B/A 对照实验确认。现在改为关闭图标的 Graphic 来隐藏。
   - 修复后，Level1、Level2 各跑约 780 帧，断言和错误都是 0。
   - Level3 中两个有目标的图标照常显示，并跟随目标移动。
   - 另一组对照实验确认，这个断言只由编辑器的 Scene 视图触发，Game 视图不会触发。因此推断打包后的游戏不受影响，危害只在编辑器里：控制台刷屏、触发 Error Pause、编辑器变慢（见第 3 节）。
   - 3 个评审代理独立审查了这次修复，每份评审又经过独立核查，结论都是正确、没有回归（见第 3 节末尾）。
4. **升级的剩余风险**见第 5 节，经过多代理评审和对抗核查。
5. **已提交。** 升级、编译修复、pipeline 包、小地图修复和报告各占一个提交，见第 6 节。

---

## 1. 改动清单

| 文件 | 改动 | 原因与影响 |
|---|---|---|
| [WaterCausticsEffect.cs](../../Assets/Assest/WaterCausticsModules/WaterCausticsEffect/Effect/Scripts/WaterCausticsEffect.cs) | `WCEAtOncePass`、`WCEEachMeshPass` 中旧的 `Execute(ScriptableRenderContext, ref RenderingData)` 重写都包进 `#if !UNITY_6000_6_OR_NEWER` | URP 17.6 删除了这个虚方法（CS0115）。插件自带的 `RecordRenderGraph` 实现原样保留。HEAD 中生效的 URP 全局设置（`Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`）是 `m_EnableRenderCompatibilityMode: 0`，说明工程在 6000.1 上本来就走 RenderGraph，所以渲染行为不变 |
| [WorldInteraction.cs](../../Assets/Script/Interaction/WorldInteraction.cs#L78) | 同分并列时的决胜键从 `int` 实例 ID 改为 `EntityId`：初值 `EntityId.None`，比较 `id >= bestId` | `GetInstanceID()` 在 6.6 是错误级弃用（CS0619）。决胜规则仍然确定，Level1 里的 “E Activate Home” 提示实测正常 |
| [WorldPickup.cs](../../Assets/Script/BagSystem/WorldPickup.cs#L56) | 浮动相位种子改为 `GetEntityId().GetHashCode() & 15` | 只用来错开各拾取物的动画相位，任何稳定的逐对象值都可以 |
| [WaterVolumeBase.cs](../../Assets/Assest/StylisedWater/URP/Scripts/Bitgem/VFX/StylisedWater/WaterVolumeBase.cs#L83) | 网格名改用 `GetEntityId()` | 只影响名字 |
| [Water.cs](<../../Assets/lyyAsset/Pirates Island/Standard Assets/Water (Pro Only)/Sources/Scripts/Water.cs#L255>)（Pirates Island） | 4 处反射/折射相机和 RT 的名字改用 `GetEntityId()` | 只影响名字；这个脚本不在构建闭包内 |
| `Packages/manifest.json`、`packages-lock.json` | 新增 `com.unity.pipeline` 1.0.1，同时 `com.unity.nuget.mono-cecil` 的锁定深度从 2 变为 1 | 让 Unity CLI 能连上编辑器。可以单独移除，见第 6 节 |
| `ProjectSettings/ShaderGraphSettings.asset` | 编辑器自动加入 `overrideShaderVariantLimit: 0` | 6.6 重新序列化产生，属于升级改动 |
| [MiniMapIcon.cs](../../Assets/Script/MiniMap/MiniMapIcon.cs#L29) | 没有目标时关闭图标的 `Graphic`，不再把图标挪到 `float.MaxValue`；可见条件新增 `MiniMapController.Instance.player != null` | 修复断言刷屏（第 3 节）。新增的条件避免了 player 为空时每帧抛 NullReferenceException |

---

## 2. 验证

| 项 | 方法 | 结果 |
|---|---|---|
| 编译 | 6.6 Roslyn + `Library/Bee/artifacts/1900b0aE.dag/*.rsp`，编译 WaterCausticsModules.Effect、Assembly-CSharp、Assembly-CSharp-Editor | 0 错误，58 条警告（第 5 节分析） |
| 编辑器编译 | 在编辑器中刷新并重新编译 | `Tundra build success`，域重载成功 |
| Home | Play Mode 启动场景设为 Home | 正常渲染（[home.png](home.png)），不会自动跳关 |
| Level1 | PLAY → `GameManager.StartNewGame()` | 加载成功；HUD、小地图、`WorldInteraction` 提示正常（[level1.png](level1.png)） |
| Level3 | `GameManager.LoadDebugScene(3)`，再逐帧推进 150 帧 | `WaterCausticsEffect` 处于激活状态；没有异常；加载后断言为 0（[level3.png](level3.png)） |
| Level2 | `GameManager.LoadDebugScene(2)`，再逐帧推进 150 帧 | 没有异常；有小地图断言（第 3 节）（[level2.png](level2.png)） |
| 退出 Play Mode | `editor.playmode stop` | 没有异常；回到编辑模式后不再产生新错误 |
| 小地图修复：编译 | 6.6 Roslyn，以及编辑器 `unity recompile` | 0 错误；`MiniMapIcon.cs` 没有警告 |
| 小地图修复：Level1 | Home → PLAY → Level1，运行约 780 帧 | 断言 0、错误 0，没有被 Error Pause 暂停；4 个没有目标的图标处于隐藏状态，坐标为 (0,0)；玩家图标正常显示 |
| 小地图修复：Level2 | `LoadDebugScene(2)`，运行约 780 帧 | 断言 0、错误 0；两个有目标的守卫图标正常显示，没有目标的 NPC 图标隐藏 |
| 小地图修复：动态切换 | 运行时把一个图标的 `target` 置空再恢复；把 `MiniMapController.player` 置空再恢复 | 图标随之隐藏、再显示；player 为空时所有图标隐藏，没有空引用异常；全程 0 错误 |
| 小地图修复：Level3 可见分支 | `LoadDebugScene(3)`，推进 160 帧后检查两个图标；再推进 10 帧；把 NPC 沿 x 方向移动 5 米后推进 2 帧 | 玩家和 NPC 图标都显示，位置与按公式重算的值一致（缩放 13）；NPC 移动后图标的 x 变化 +65（= 5 × 13）；断言 0、错误 0 |
| 断言的影响范围 | Level1 Play Mode 中把 4 个图标临时还原成 HEAD 的状态，分别只渲染 Game 视图、只渲染 Scene 视图、两者都渲染；用相机渲染回调统计每个阶段实际渲染的相机 | 断言数始终等于 Scene 相机渲染次数 × 65；Scene 视图不渲染时为 0。实验结束后撤销注入，又回到 0（第 3 节） |
| 收尾 | 恢复 Play Mode 启动场景、后台运行、auto tick；Level1 仍处于打开状态且没有未保存改动 | 游戏用的 PlayerPrefs 键没有变化，只多了 Unity 引擎自己写入的会话统计键 |

---

## 3. 运行时问题：小地图图标造成断言刷屏（已修复）

**现象。** 在 Level1、Level2 的 Play Mode 中，Scene 视图每渲染一次就出现约 65 条 `Assertion failed on expression: 'IsFinite(distanceForSort)'`。Play Mode 下 Scene 视图每帧大约渲染两次，所以每帧约 130 条。一次约 6 分钟的会话累计了约 98 万条错误：控制台被淹没，编辑器变慢，Editor.log 涨到近 100 MB。用户的控制台开着 Error Pause，本次运行在第 22793 帧被暂停。那段日志里除了这条断言没有其他错误，所以暂停很可能就是它触发的（推断）。

**根因。** HEAD 版本的 `MiniMapIcon.cs` 第 28–31 行：当 `target` 为空时，`LateUpdate` 每帧执行 `anchoredPosition = new Vector2(float.MaxValue, float.MaxValue)`。`IconsContainer` 下作为模板的图标都没有目标，各关卡数量如下：

| 关卡 | 没有目标的图标 |
|---|---|
| Level1 | `NPCIconPreferb` 和 3 个 `EnemyCIconPreferb` |
| Level2 | 1 个 `NPCIconPreferb` |
| Level3 | 0 |

这些坐标乘上画布缩放（0.158）约为 5×10³⁷，本身是有限值，因此 NaN 扫描查不出来。但 Scene 视图把画布当作场景几何体、按到相机的距离排序时，距离的平方会溢出成 +∞，于是触发断言（见下文“影响范围”）。

**排查过程。** 每一步都用控制台错误计数的增量来判断：

1. 关掉全部 2703 个 Renderer 和地形绘制，断言仍然出现。说明问题不在 3D 物体上。
2. 关掉 5 个 UI Canvas，断言归零。
3. 一次只保留一个 Canvas 时，只有 `MainUICanvas` 会触发断言。
4. 逐帧 A/B/A 对照：正常时每帧 +130；只禁用这 4 个图标的 Image，连续 3 帧都是 0；恢复后又是每帧 +130。
5. 交叉验证：Level3 的两个图标都有目标，加载后 0 条；Level2 有 1 个没有目标的图标，约每帧 64 条。

**影响范围：只有编辑器的 Scene 视图会触发。** 修复后又做了一组对照实验。在 Level1 的 Play Mode 中，把 4 个没有目标的图标临时还原成 HEAD 的状态（Graphic 打开，坐标为 `float.MaxValue`），然后统计各阶段的断言数。每个阶段实际渲染了哪些相机，由 `RenderPipelineManager.beginCameraRendering` 回调计数：

| 阶段 | 图标状态 | Game 相机渲染次数 | Scene 相机渲染次数 | 断言 |
|---|---|---|---|---|
| 对照 | 修复后 | 10 | 15 | 0 |
| 推进 5 帧 | HEAD 状态 | 10 | 10 | 650 |
| 只重绘 Scene 视图，不推进帧 | HEAD 状态 | 5 | 10 | 650 |
| 最大化 Game 视图（Scene 视图不渲染），推进 5 帧 | HEAD 状态 | 10 | 0 | **0** |
| 恢复布局，推进 5 帧并重绘 Scene 视图 | HEAD 状态 | 10 | 15 | 975 |
| 对照 | 撤销注入 | 10 | 15 | 0 |

- 断言数始终等于 Scene 相机渲染次数 × 65，与 Game 相机渲染多少次无关。
- 日志佐证：Editor.log 里共有 110 万条这样的断言，其中 481 条带调用栈，全部经过 `SceneView.DoDrawCamera`，没有一条来自 Game 视图。另有 19 处看起来像 Game 视图的调用栈，其实属于紧跟在断言后面的 URP 阴影图集提示，不属于断言本身。
- 原因：URP 17.6 的 `UniversalRenderPipeline.cs:1083-1084` 只对 Scene 视图相机调用 `ScriptableRenderContext.EmitWorldGeometryForSceneView`，把 UI 画布当作场景几何体输出，而且这段代码包在 `#if UNITY_EDITOR` 里。场景几何体要按到相机的距离排序，断言就出在这一步（排序本身在引擎原生代码里，这一环是推断）。Game 视图的 UI 走另一条专用渲染路径。
- 结论：打包后的游戏不会执行这段代码，推断不受影响。实际危害集中在编辑器里：控制台刷屏、触发 Error Pause、编辑器变慢、日志膨胀。玩家看到的画面修复前后一样：这些图标修复前被挪到极远处，看不到；修复后被关闭。

**是否由升级引起。** `MiniMapIcon` 的这段写法在 HEAD 中就有（由 `c3591b4e fix:修复小地图bug` 引入，之后的 `7d31b9b0 fix: mini map` 只改了旋转那一行），升级没有改动过它。本机没有 6000.1.7f1，无法确认旧版本是否也会断言。推断：可能是 6.6 在 Scene 视图里排序 UI 几何体时新加了这条检查。不管是不是，这段代码本身都有隐患。

**修复（提交 `608a6e94`）。** 改为关闭 Graphic 来隐藏图标，不再挪动坐标：

```csharp
// MiniMapIcon.cs
private UnityEngine.UI.Graphic iconGraphic;

void Start()
{
    myRectTransform = GetComponent<RectTransform>();
    iconGraphic = GetComponent<UnityEngine.UI.Graphic>();
    // ...其余不变
}

void LateUpdate()
{
    bool visible = target != null && mapContainer != null && MiniMapController.Instance != null && MiniMapController.Instance.player != null;
    if (iconGraphic != null && iconGraphic.enabled != visible)
        iconGraphic.enabled = visible;   // 替代 anchoredPosition = float.MaxValue
    if (!visible)
        return;
    // ...位置计算不变
}
```

- 禁用的 Graphic 不会产生几何体，所以不会再进入 UI 排序。对照实验里禁用 Image 后断言归零，正是这个原因。
- `player != null` 是这次新增的条件。原来 player 为空时，第 35 行每帧都会抛 NullReferenceException；现在这种情况下图标改为隐藏。
- 修复后的实测结果见第 2 节：
  - Level1、Level2 各跑约 780 帧，都是 0 断言、0 错误。
  - 目标和 player 的动态切换都正常。
  - Level3 的两个有目标的图标照常显示，并跟随目标移动。

**评审。** 3 个评审代理从不同角度独立审查了这次修复：运行时语义、场景与资源数据、全工程同类问题排查。每份评审又由一个独立的核查代理逐条复核。结论一致：修复正确，没有回归。核查没有推翻任何一条发现，只补充了一条：日志里修复后仍有断言，已查明是实验造成的（见下文）。

- **uGUI 行为。** 核查对照了 uGUI 2.6 源码。关闭 Graphic 时，`Graphic.OnDisable` 会清空它的顶点，并把它移出画布注册表和射线检测；遮罩用的模板材质也会释放，重新打开时再重建。图标只在可见状态变化时切换一次，不会每帧都触发重建。
- **场景数据。** 4 个构建场景共有 11 个 `MiniMapIcon`：Level1 5 个、Level2 4 个、Level3 2 个，Home 没有。Level3 的 2 个是预制体实例，按脚本 GUID 搜索场景文件找不到。每个图标物体上只有一个 Image，没有子物体，所以关闭 Graphic 就能完全隐藏。修复前后，没有任何一个图标从“看得见”变成“看不见”，或者反过来。
- **新增的 `player != null` 条件。** 只有 player 为空时它才会改变行为：HEAD 每帧抛 NullReferenceException，现在改为隐藏图标。三个关卡的 `MiniMapController.player` 都已赋值，也没有代码会销毁玩家，所以目前不会出现这种情况。
- **同类问题。** 全工程只有这一处会把 UI 挪到极端坐标。核查扫描了全部运行时 C# 脚本、构建场景用到的场景和预制体，以及动画和 Timeline 的关键帧，没有发现非有限值或超大数值。工程里也没有世界空间的 Canvas。
- **可选加固（没有加）。** 位置计算要除以 `miniMapSize * 2`。
  - 如果把 `miniMapSize` 设成 0 或极小的正数，图标坐标会变成 Inf、NaN，或者大到平方后溢出。这时控制台又会每帧报错：要么还是这条断言，要么是 Unity 拒绝非法坐标的报错（后者是推断）。负值只会让图标镜像，坐标仍是有限值。
  - 当前所有关卡都是 25。而且 `miniMapSize` 为 0 时，小地图相机的正交尺寸也是 0，小地图本身就不能用了。所以这次没有改。
  - 如果要加，应该设下限，而不是只判断 `> 0`：给字段加 `[Min(0.01f)]`，或者在 `visible` 里加上 `MiniMapController.Instance.miniMapSize >= 0.01f`。
- **使用约定。**
  - 图标的 Graphic 必须和 `MiniMapIcon` 在同一个物体上。现有 11 个都满足。如果以后把 Image 放到子物体上，图标没有目标时就不会被隐藏。
  - `MiniMapIcon` 现在负责 Image 的 `enabled`：目标有效时，别处关掉的 Image 会在下一帧被重新打开。目前没有代码这样做。以后要手动隐藏图标，请用 CanvasGroup 之类的独立方式。
- **日志里修复后仍有断言。**
  - Editor.log 里修复后有一段 Level1 会话，出现了 2925 条断言（45 次 Scene 渲染 × 65）。
  - 核查对照 Unity CLI 的 eval 记录确认，它们都出现在上面“影响范围”实验把图标临时还原成 HEAD 状态的期间。表中各阶段合计 2275 条，其余应该是阶段之间 Scene 视图自行重绘产生的（推断）。
  - 这是故意制造的正向对照，不说明修复失效。没有人为改动的会话里，断言都是 0。
- **顺带发现的原有问题。**
  - Level2 敌人图标绑在预制体根节点上；Boss 血条的除数可能为 0。这两项已列入 5.5。
  - 还有一处信息级隐患：Home 菜单的视差脚本 `MenuParallax.cs:23` 用屏幕宽高做除数，只有屏幕尺寸为 0 时才会出问题，正常运行不会发生。

---

## 4. 其他运行时观察（不阻断）

- **缺失脚本。** Level2 加载时有 1 条 `The referenced script (Unknown) on this Behaviour is missing!`，Home 有 2 条。
- **树木原型警告。**
  - Level2 的 `Tree9_2`…`Tree9_5` 和 Level3 的 `Algae2` 提示必须使用 `Nature/Soft Occlusion` 着色器。
  - Level3 的 `SM_SeaWeed_Multi` 因为 LOD 中有非 MeshRenderer，无法实例化。
  - 截图中 Level3 有成簇发黑的水草，Level2 远处有青色块状植被。需要和 6000.1 的画面人工对比，确认是否为升级造成。
- **NavMesh。** Level3 有 1 条 `Failed to create agent because it is not close enough to the NavMesh`。
- **船的碰撞体。** Level2 船上的子物体是负缩放的非凸 MeshCollider，引擎给出警告。
- **阴影图集。** URP 提示 `Reduced additional punctual light shadows resolution by 2 to make 12–13 shadow maps fit in the 2048x2048 shadow atlas`。这是画质和性能提示。
- **Level1 开局镜头。** 刚加载时镜头紧贴木梁（见 level1.png），可能只是出生点的取景。Cinemachine 从 3.1.4 大跳到 6.6.0，建议人工复看一次镜头碰撞和跟随手感。
- **编辑器内存诊断。** `[Warning] Evict-before-extend` 是 6.6 编辑器的内存分配诊断，只是信息提示。

---

## 5. 升级的剩余风险（多代理评审 + 对抗核查）

**做法。** 4 个评审代理分头审查：编译修复的语义、编译警告、导入日志与工程设置、软件包行为。每份评审再交给一个独立的核查代理逐条复核。核查代理重新阅读源码、反汇编 6.6 的程序集、重新统计日志和 diff，可以确认、修正或推翻结论。下面只列复核后仍成立的结论，编号沿用评审原文。

4 份评审、4 份核查都已完成：共 8 个代理，无失败。凡是核查改动过的结论，以核查为准；我又对其中几条做了实测或复核，在正文中注明。

### 5.1 合入前要决定的

| 编号 | 风险 | 依据 | 建议 |
|---|---|---|---|
| SET-01、F-01 | **升级是单向的。** 提交后，6000.1.7f1 很可能无法正常打开工程。这是推断，本机没有 6000.1.7f1，没法实测。<br>- ProjectSettings 改成了 6000.6 的格式：`serializedVersion` 从 28 变为 30，字节数组新增 `i` 后缀。<br>- URP 17.6、Cinemachine 和 Timeline 6.6.0 都是随编辑器内置的包，只能配 6000.6 使用。 | `ProjectVersion.txt`、`ProjectSettings.asset`、`Packages/manifest.json` 的 diff | 全队统一使用 6000.6.12f1 后再合入 |
| MAT-01、F-04 | **URP 材质升级器（V10）改写了 1171 个材质。**<br>- 没有材质换着色器，也没有属性丢失。<br>- 197 个特效材质现在按自身设置保存为透明（队列 3000，不写深度）：196 个 Epic Toon FX，1 个 MedievalKingdomUI。<br>- 547 个材质加上了 BakedEmissive 标记，其中 76 个没有被标为“发光色全黑”，会影响下次光照烘焙。<br>- 14 个 Epic Toon FX 金属材质现在真正关闭了环境反射。这些材质场景里都没用到。<br>- 重新保存时，还按各材质自身的设置刷新了一些状态：150 个材质的关键字有变化，`_MainTex`/`_Color` 重新同步为 `_BaseMap`/`_BaseColor`，并补上了当前着色器声明的属性（如 `_ScreenSpaceReflections`）。 | 逐个比对全部 `.mat` 的 diff；URP `MaterialPostprocessor.cs:435-444`（UpgradeV10） | 材质改动必须和 `URPProjectSettings.asset`（`m_LastMaterialVersion` 9→10）放在同一个提交里，否则别的机器打开工程时会再跑一遍升级器（已在 `1e93a1ec` 中照此提交）。那 197 个透明材质，场景里一个都没用到（见 5.4），不需要抽查 |

### 5.2 需要实测确认或特别注意的

| 编号 | 风险 | 依据 | 建议 |
|---|---|---|---|
| PKG-01、F-03 | Cinemachine 3.1.4 → 6.6.0、Timeline 1.8.8 → 6.6.0 都是大版本跳跃。代码能编译，但镜头混合、过场结束切回 FreeLook 镜头、追逐时间线的表现可能变化 | manifest 的 diff；Level1、Level2、Level3 的场景文件里分别有 55、15、43 个 `CinemachineCamera` 组件（按脚本 GUID 统计） | 在 Level1–3 跑一遍 ChaseTimeline 和 TimelineManager 驱动的过场，并用鼠标转动镜头 |
| F-02（中） | **AI Navigation 2.0.17 烘焙 NavMesh 时会把地形上刷的树也算进去。** 包的 CHANGELOG 说明，旧版漏掉树是 bug，现在已经修好。核查解析了三个关卡的 TerrainData，确认每个 NavMesh 体积里都有树：Level1 有 4 棵树干在体积内，体积外 6 米内还有 6 棵；Level2 有 419 个实例；Level3 约 4.7 万个（珊瑚、水草、藻类）。现有的 NavMesh 不受影响，但只要重新烘焙一次，路线就会变，Level2、Level3 会大变 | `com.unity.ai.navigation` 的 CHANGELOG 第 14 行；`NavMeshSurface.cs:383`；`NavMeshArea_1.prefab` | 重新烘焙前先决定树要不要挡住敌人。如果不要，在 Player Settings 的 Scripting Define Symbols 里加 `AI_NAVIGATION_IGNORE_TERRAIN_TREES`，烘焙结果就和旧版一致；也可以给个别树的预制体加 NavMesh Modifier，模式设为 Remove Object |
| F-05 | URP 17.1 → 17.6 删除了兼容模式。工程本来就走 RenderGraph，SSAO 和 Volume 的默认值也没变。核查没有发现回归 | HEAD 中生效的 `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` 里是 `m_EnableRenderCompatibilityMode: 0`（6.6 重新序列化时删除了这个键） | 每关看一遍画面：泛光、暗角、色调映射、SSAO、水面焦散。第 4 节提到的发黑水草和青色植被也要和旧版画面对比 |
| ENV-01 | 编辑器现在运行在 D3D12 上，Windows 的图形 API 是“自动”。推断：6000.6 打出的 Windows 包也可能用 D3D12，而不是 D3D11，性能和驱动行为可能不同。另外，编辑器是以管理员身份运行的 | Editor.log 第 131–139 行；`m_BuildTargetGraphicsAPIs` 里没有 Windows 项 | 在 Player Settings 里明确指定 Windows 图形 API（要和旧包一致，就把 D3D11 放在第一位），然后打包对比一次。不要以管理员身份启动 Unity Hub 和编辑器 |

### 5.3 以后再处理的技术债（不影响 6.6 上的运行）

| 编号 | 问题 | 建议 |
|---|---|---|
| W1 | 6.6 新弃用了 `FindFirstObjectByType` 和带 `FindObjectsSortMode` 参数的 `FindObjectsByType`。游戏代码里有多处调用，目前只是 CS0618 警告。核查反汇编了 6.6 的 `UnityEngine.CoreModule.dll`，确认它们标的是 `Obsolete(…, false)`，并把严重度从“中”调为“低”：6000.6.12f1 上运行不受影响，风险只在以后升级 | 换成 `FindAnyObjectByType` 或 `FindObjectsByType<T>()`。核查确认这些调用都不依赖查找顺序，替换后行为不变 |
| DEP-01 | 4094 条“序列化数据低于支持的最低版本”警告，另有 19 个 2019.1 之前格式的文件。旧 Input Manager 已被标为弃用：工程用的是 Both 模式，Assets 里有 35 个脚本用旧的 `Input` | 版本定下来后，在单独的分支上重新序列化资源并单独提交；逐步迁移到 Input System |
| SHD-01 | `GapperGames/Volumetric_Water` 着色器在 URP 17.6 下编译失败，原因是 `ShaderPass.hlsl` 的 include 被注释掉了。核查发现没有任何东西用它绘制：`Water_Volume.mat` 只被 `Water_Settings.cs` 从 Resources 里加载并设置参数。所以画面不受影响，只是编辑器和打包日志里多一条着色器错误。核查把严重度从“中”调为“低” | 取消 `Volumetric_Water.shader` 第 77 行的注释，或者删掉不用的着色器和材质 |
| W2 | 调试用的跳关热键用 `DEVELOPMENT_BUILD` 判断，6.6 的分析器提示这个宏已弃用（UAC0009）。编辑器里行为不变，正式包本来就没有这些热键 | 以后改用 `Debug.isDebugBuild`（`GameManager.cs:301-308`、`UIController.cs:198-203`） |
| IMP-01 | 943 个模型仍使用已弃用的“External”材质位置，导入时产生 1.2 万条弃用警告（核查后的结论见 5.6） | 目前不用处理，等 Unity 真正删除这个模式时再迁移 |
| F-08、F-09、F-13 | 装了但基本没用的包：Post Processing（PPv2）、HDRP（连带 VFX Graph）、已弃用的 `com.unity.ide.vscode` 等。核查发现两处例外：<br>- `Assets/Editor/WaypointEditor.cs:3` 引用了 Visual Scripting，直接删包会让编辑器程序集编译失败。<br>- Level1 的两种树引用了只支持 HDRP 的材质（见 5.5）。直接删 HDRP，这两个材质会变成导入错误。 | 升级合入后单独提交清理：先改掉这两处引用，再删包 |
| WCE-GUARD-VERSION | 编译修复里的 `#if !UNITY_6000_6_OR_NEWER` 按编辑器版本判断。如果有人用 6000.4 或 6000.5 打开工程，`Execute` 可能已经被删除，CS0115 会再次出现（推断） | 全队统一用 6000.6 就不会遇到 |
| TOOL-01 | MCP for Unity 的桥接在资源导入子进程里也会启动并占用 6400 端口，编辑器只能退到 6401。只影响工具链，不影响游戏 | 工具通过端口发现机制连接，不要写死 6400 |

### 5.4 已核查、没有问题

- **编译修复的行为。** `WorldInteraction` 只有在分数完全相同时，决胜顺序才从旧的实例 ID 变成 `EntityId`。核查反汇编了编辑器编译出的 IL 来确认这一点。其余 `GetEntityId()` 改动只影响名字或动画相位。
- **WaterCausticsEffect。** 去掉 `Execute` 不影响运行，因为工程本来就走 RenderGraph。Level3 实测运行无报错（第 2 节）。
- **贴图。** 627 个 Sprite 贴图的 `.meta` 由 6.6 重新序列化，补了新字段和默认的 Android 平台项。
  - 每个文件还新增了一个覆盖整张贴图的 `<贴图名>_0` sprite 条目，带新的 spriteID 和 internalID，`internalIDToNameTable` 也多了一行。这些 ID 由名字推导，同名贴图得到的值相同。
  - 原有的 Sprite ID 没有任何改动或删除。工程对这些贴图的引用都用 fileID 21300000 或 2800000，没有引用新 ID。推断（未在编辑器中验证）：Single 模式下现有引用不受影响。
- **首次导入。** 首次打开时的导入错误是暂时的（当时跳过了 Safe Mode），编译成功后不再出现。
- **游戏设置。** ProjectSettings 中影响游戏运行的设置没有变化：色彩空间 Linear、输入模式 Both、脚本后端、物理、时间、标签。
- **特效材质。** MAT-01 里那 197 个改成透明的粒子材质，核查沿预制体、模型和地形数据的引用链逐一追查，4 个场景都没有用到它们，也都不在 Resources 里，所以对游戏没有影响。场景里用到的 18 个粒子材质去掉了 `_FADING_ON`，但它们原本就关闭了相机淡出，显示不变。
- **软件包。** 以下几项没有发现不兼容：
  - Input System 1.20.1：工程只轮询设备，并使用 UI 模块。
  - uGUI 2.6 和 TMP 资源。
  - Timeline 的自定义对话轨道和信号。
  - Cinemachine 的输入轴控制器，所有动作引用都能解析。

### 5.5 评审顺带发现的原有问题（不是升级造成的）

| 问题 | 位置 |
|---|---|
| Boss 出现后，`BossController` 每 0.1 秒调用一次 `StoryManager.CheckEnd()`，后者把 `Time.timeScale` 设为 0，游戏会卡住。项目分析报告已记录 | `BossController.cs:608-614`、`StoryManager.cs:154-165` |
| `GameManager` 的 Boss 胜利分支是死代码，第 141 行的 Boss 查找永远找不到：常驻的是 Home 里的 GameManager，它的 `bossController` 为空，也不会重新绑定 | `GameManager.cs:40-56,141`、`Home.unity:1962` |
| Level3 里挂着测试脚本 `BossSystemTest`，会随包发布：F1 每按一次对 Boss 造成 100 伤害 | `Level3.unity:72158-72187`、`BossSystemTest.cs:21-38` |
| 冰球的减速效果从不生效：`PlayerMovement` 没有挂在任何物体上 | `Projectile.cs:152-166` |
| Boss 血条计算 `CurrentHP / MaxHP` 时没有判断除数为 0。当前 `maxHP` 为 1000，不会触发 | `BossHealthBarSimple.cs:72`、`GameManager.cs:153` |
| Level2 两个敌人的小地图图标绑在预制体根节点上：图标一直停在出生点，敌人死后也不消失（死亡只销毁子物体 `Capsule`） | `Level2.unity:39465,63753`、`Enemy(castle_guard).prefab` |
| 4 个 `.meta` 文件残留 git 合并冲突标记，另有 2 组 GUID 重复。相关 GUID 只被演示场景引用 | `Assets/Medieval props.meta:2-6` 等 |
| 缺失脚本：3 个已删除的项目脚本仍挂在 Level1、Level2 和 `Player.prefab` 上。`PC_Renderer` 里有一个失效的“Underwater”子资源，但它不在渲染功能列表里，不会运行 | Editor.log；`PC_Renderer.asset:3-28,53-56` |
| `CineMachineShake.cs` 用的是已弃用的 `CinemachineVirtualCamera`，但没有任何地方使用它 | `CineMachineShake.cs` |
| **Level1 有两种树会显示成洋红色。** 两个 URP 版树预制体的材质覆盖，指向了只支持 HDRP 的 Shader Graph 材质：Birch 4 的树皮是 `HDRP/Bark/Birch.mat`，The Great Ash Tree 的叶子是 `HDRP/Leaves/Ash/Ash_Leaves_1.mat`。Level1 里两种树各有 3 棵。我在编辑器里查过：URP 下这两个着色器选中的是回退子着色器，片元着色器直接输出 `fixed4(1,0,1,1)`。所以 Birch 4 远景 LOD2 的树皮和 Great Ash 的 LOD1 叶子会显示成洋红色。截图里没出现，是因为这几棵树不在镜头内 | `Realistic Tree/Prefabs/URP/Birch/Birch 4.prefab:4909`、`The Great Ash Tree.prefab:4915`。修法：把覆盖改成同名的 URP 材质（`Source/Materials/URP/...`） |

### 5.6 被推翻或修正的结论

- **IMP-01 被推翻。** 评审原以为 6.6 删除了“External”材质位置，材质会回退成默认材质。核查从 6.6 的程序集里找到说明：这个模式只是弃用，对 `/Assets` 下的模型仍然有效。日志里也没有材质回退的迹象。评审举的例子 `Viking_Sword` 在场景里用的是显式指定的材质。
- **SHD-01、META-01 的影响被高估。** 着色器没人用，冲突的 GUID 只被演示场景引用，所以都从“中”调为“低”。
- **LOG-01 的原因被修正。** 评审猜测是某个游戏物体出现了 NaN 坐标，实际原因是小地图图标，已修复（第 3 节）。
- **W1 从“中”调为“低”，W2 从“低”调为“信息”。**
- **“Underwater”渲染功能被修正。** 它不是启用中的渲染功能，只是一个孤立的子资源。
- **断言调用栈的归属被修正。** 一个核查代理认为有 19 条断言来自 Game 视图。逐行核对后发现，那些调用栈属于紧跟在后面的阴影提示（第 3 节）。
- **F-01 从“中”调为“低”。** 版本锁定是整个编辑器升级带来的：URP 17.6 同样绑定编辑器版本，Cinemachine 和 Timeline 变成内置包并没有额外增加什么。剩下的是协作问题：仓库有 3 位提交者、4 个远程分支，需要一起换版本。
- **F-02 的实例数被修正。** `NavMeshArea_1` 在三个关卡里分别有 1、1、3 个实例，不是评审说的 17、17、51 个。
- **F-15 的依赖变化说错了。** 核查说“加 pipeline 包把 `mono-cecil` 从 1.11.4 升到 1.11.6，并新增 `newtonsoft-json` 3.2.2”。我对比了安装前保存的 lock 文件：安装 pipeline 只新增了它自己一项，另外 `mono-cecil` 的深度从 2 变为 1（第 1 节）。`mono-cecil` 1.11.4→1.11.6 和 `newtonsoft-json` 3.2.1→3.2.2 是 6.6 升级本身带来的，而 `newtonsoft-json` 在 HEAD 里就已经有了。
- **F-03 无法静态判定。** 核查确认 Cinemachine 的相关改动都是混合栈的 bug 修复，没有 API 或序列化上的破坏。手感变没变，只能实际玩一遍确认，已列入 5.2。

---

## 6. 提交

全部改动已按下面的顺序拆成 5 个提交：

1. `1e93a1ec` **chore: upgrade project to Unity 6000.6.12f1**：升级产生的重序列化，共 1813 个文件。
   - 包括 `ProjectVersion.txt`、8 个 `ProjectSettings/*.asset`、2 个新增的设置文件、1171 个材质、627 个贴图 `.meta`，以及 URP 和 HDRP 的全局设置。
   - `Packages/` 的两个文件用的是安装 pipeline 之前保存的副本，所以这个提交**不含** pipeline。
   - 材质和 `ProjectSettings/URPProjectSettings.asset` 在同一个提交里（见 5.1 的 MAT-01）。
   - 单独检出这个提交，工程在 6.6 上无法编译，要配合下一个提交。
2. `5a93f569` **fix: resolve compile errors on Unity 6000.6**：第 1 节中前 5 个 `.cs` 文件。
3. `595a0d23` **chore: add com.unity.pipeline 1.0.1 for Unity CLI access**：manifest 中的 `"com.unity.pipeline": "1.0.1"` 一行，lock 文件中 pipeline 的整个条目，以及 `com.unity.nuget.mono-cecil` 的 `depth: 1`（原为 2）。
   - 这个包是可选的。团队不用 Unity CLI 的话，可以执行 `git revert 595a0d23`。
   - 注意：包里的 `Unity.Pipeline.Attributes` 程序集没有平台或宏限制，会随游戏一起打包。它只是一个很小的特性程序集；其余运行时程序集都要在编辑器环境或定义了专门的宏时才会编译。
4. `608a6e94` **fix: hide target-less minimap icons via Graphic.enabled**：只改了 `Assets/Script/MiniMap/MiniMapIcon.cs`，见第 3 节。
5. **docs: add project analysis and Unity 6.6 upgrade reports**（本报告所在的提交）：`Reports/Project-Analysis/`、`Reports/Unity66-Upgrade/`。

合入前，全队需要统一使用 Unity 6000.6.12f1。

---

## 7. 用 Unity CLI 复现验证

前提是工程装了 `com.unity.pipeline`，并且编辑器开着。`unity status` 应显示 `ready`。

```powershell
unity status
unity command editor.playmode start --project-path E:/LWY_U3D/Game_Final
unity command script eval --project-path E:/LWY_U3D/Game_Final --format json -- --file C:/path/probe.cs --timeout 60
unity command console status --project-path E:/LWY_U3D/Game_Final --format json
unity command capture game_view --project-path E:/LWY_U3D/Game_Final -- --source screen --output-path C:/path/shot.png
unity command editor.playmode stop --project-path E:/LWY_U3D/Game_Final
```

- `script eval` 执行的是一段返回字符串的 C# 方法体，可以调用编辑器 API 和游戏代码；`internal` 成员要通过反射访问。
- 原生渲染线程打出的日志，要等 eval 返回后才进入控制台。统计错误时，应在多次调用之间比较 `console status` 中的 `consoleErrors`。
- Play Mode 暂停时，用 `EditorApplication.Step()` 逐帧推进，可以做出干净的对照实验。uGUI 的改动需要过一帧才会重新合批。
- 区分 Scene 视图和 Game 视图：Play Mode 暂停时，每次 `Step()` 都会顺带重绘 Scene 视图，大约两次。要知道每个阶段实际渲染了哪些相机，可以挂 `RenderPipelineManager.beginCameraRendering` 回调计数。要让 Scene 视图暂时不渲染，可以把 GameView 窗口的 `maximized` 设为 `true`，测完再改回去。
- `editor.playmode start` 不输出任何内容。进入 Play Mode 时会重载域，期间 CLI 会返回 `EDITOR_NOT_RUNNING`，要用 eval 轮询 `EditorApplication.isPlaying`，直到它变为 true。
- 不要使用 `console clear`。用完后记得关闭 `editor set_auto_tick` 和 `set_run_in_background`。
