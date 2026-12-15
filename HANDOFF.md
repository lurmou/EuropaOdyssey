# EuropaOdyssey（暂定代号）— 项目立项与技术交接文档

> **文档用途**：本文件汇总了前期架构调研、`Barotrauma.dll` 源码实证、社区竞品分析与数值设计结论，供新工作区/新对话直接接手并进入工程落地。
> **当前状态**：仅完成顶层架构调研与目录创建，**尚未生成代码脚手架**（模组最终命名与 Phase 1 启动前可与用户最后确认）。
> **目录位置**：`E:\SteamLibrary\steamapps\common\Barotrauma\LocalMods\EuropaOdyssey`

---

## 1. 产品愿景与核心定位

把《潜渊症（Barotrauma）》从原版 **“8~10 分钟高压 A→B 单线走廊 + 强制回合结算切换”**，重塑为**以“潜艇生活感 + 慢节奏深海远航探索”为核心的开放海域扇区沙盒**：

1. **大海域深海扇区（单次停留 30~90+ 分钟）**：
   - 扩大单张扇区的水平/垂直尺度，在一个海域内并存 **4~6 个 POI**（沉船、遗迹、矿脉、信号塔、怪巢、深渊 Boss 盆地），把直线赶路变为“规划航线 → 探查 → 抉择 → 补给/撤离”。
   - **母港可折返、出口多分支**：支持中途返回出发前哨站卸货/修整/存盘而不必强制走完一条死路；扇区边缘提供多个方向出口通往相邻星图节点。
2. **艇内生活呼吸感 + 有威胁的深渊 Boss**：
   - 压低常规航道刷怪密度，为做饭（配合 `Hungry Europans`）、维修、物流整理（配合 `XenoEnergistics`）、路线规划留出真实的“安静巡航时光”。
   - 在更开阔的深渊盆地与远洋航道中容纳巨型 Boss 级威胁，避免原版狭窄隧道卡死大怪、见怪即贴脸的窘迫感。
3. **长距声呐与光学潜望镜（提前预警的潜艇感）**：
   - 提供三档量程声呐（近程战术 / 巡航中程 / 深海长距）+ 滚轮无级光学变焦潜望镜，让船长与炮手在怪物贴脸前拥有充足的探测、规避、静音潜行或布阵窗口。
   - 超出引擎休眠距离的远方巨怪仍由 **A-Life 宏观代理层**驱动，在长距声呐上产生真实低频回波。
4. **RE_Kenshi 启发式底层性能重铸 & 伪无缝过渡**：
   - 根治原版大地图卡死与掉帧根因（消除生成期 $O(N^2)$ + 墙体视锥分块剔除 + 声呐 LOD），并在潜艇接近出口时后台投机预生成下一扇区几何、配合巡航过渡遮罩压缩切图割裂感。
5. **安全锚泊点中途存盘**：
   - 不试图硬改原版 `SaveUtil` 实时序列化全图物理；改用 **“安全锚泊区 + 确定性种子重放 + 舰体/船员/POI 进度 Sidecar JSON 快照”** 实现长航程中途安全下线/读档。

---

## 2. 本机实证环境与原版引擎真相

> 以下结论均已通过本机 `E:\SteamLibrary\steamapps\common\Barotrauma\Barotrauma.dll` 与 `Content/Map/` XML 实证反编译核验，**切勿凭印象推翻**。

### 2.1 运行时与官方 C# 插件技术栈（无 LuaCs 依赖）
- **游戏安装路径**：`E:\SteamLibrary\steamapps\common\Barotrauma`
- **已验证游戏版本**：`1.15.33.2`
- **引擎技术栈**：`.NET 8 (C# 12)` + `MonoGame` (`MonoGame.Framework.Windows.NetStandard.dll`) + `Farseer.NetStandard.dll`（Box2D 移植，`100 px = 1 sim m`）+ `0Harmony.dll` + 官方自带 `ICSharpCode.Decompiler.dll`。
- **插件框架**：使用 **Barotrauma 原生官方 C# 插件体系（`IBarotraumaPlugin` + `PluginInfo.xml`）**，**不需要依赖 `LuaCsForBarotrauma`**。
- **同机成熟模板参考**：可直接参照同目录下的 `E:\SteamLibrary\steamapps\common\Barotrauma\LocalMods\XenoEnergistics`：
  - `PluginInfo.xml`：分别指向 `%ModDir%/bin/Client/<Name>.Client.dll`（`Targets="Client"`）与 `%ModDir%/bin/Server/<Name>.Server.dll`（`Targets="Server"`）。
  - `filelist.xml`：`gameversion="1.15.33.2"`，引用 `PluginInfo`、中英文 `Text` XML（`ChineseSimplified.xml` / `English.xml`）。
  - 双端工程结构：`SharedSource`（`.projitems` 共享代码）+ `ClientSource`（定义 `CLIENT`，引用 `Barotrauma.dll`）+ `ServerSource`（定义 `SERVER`，引用 `DedicatedServer.dll`，**严格零 Client UI/Graphics TypeRef**）+ `Tests`（xUnit 单元测试）+ `build.ps1`。
  - 官方内置核心服务（`PluginServiceProvider.GetService<T>()`）：
    - `ISettingsService`：原生支持 `FloatSetting`、`IntSetting`、`BooleanSetting`、`StringSetting`、`SettingOverrideUIDelegate`、`SettingSyncMode.ServerAuthority`；
    - `IHarmonyProvider`、`ISimpleHookService`、`IGameNetwork`、`IDebugConsole`、`IItemComponentRegistrar`；
    - 官方生命周期委托：`PluginCampaignSaveDelegate`、`PluginCampaignLoadDelegate`、`PluginLocationSaveDelegate`、`PluginLocationLoadDelegate`、`PluginCampaignMapGenerationFinishedDelegate`、`PluginCampaignOnLeaveOutpostDelegate`、`PluginCampaignOnEnterOutpostDelegate`、`PluginRoundStartedDelegate`、`PluginRoundEndedDelegate` 等。

### 2.2 已实证的引擎硬常量与上限
| 类 / 文件 | 常量 / 行为 | 实证值与架构含义 |
| :--- | :--- | :--- |
| `Barotrauma.Entity` | `MaxEntityCount` | `65531`（`ushort` 实体 ID 硬上限，保留 `65532–65535`）→ **否定真无缝单一无限世界**，确立“大型扇区 + 异步预生成过渡”架构 |
| `Barotrauma.Level` | `GridCellSize` / `ExitDistance` / `MinTunnelRadius` | `2000` / `6000f` / `Level.Generate` 内钳制 `16000`；`MaxEntityDepth = -1000000`，`MaxSubmarineWidth = 16000` |
| `Content/Map/Biomes/TheGreatSea/TheGreatSea.xml` | 原版最大海域实证 | Box2D 原生可稳定承载 `300,000 × 70,000` 与 `100,000 × 140,000` → 推荐本模组安全黄金尺寸区间：**`200,000–260,000 × 100,000–140,000`**（扇区倍率上限锁 `3.0×`） |
| `Barotrauma.Items.Components.Sonar` | 默认参数 | `DefaultSonarRange = 10000f`（100m），`MinZoom = 1.0f`，`MaxZoom = 4.0f`，`DirectionalPingSector = 30f`，`PingFrequency = 0.5f` |
| `Barotrauma.LevelObjectManager` | 渲染限制 | `MaxVisibleObjects = 600`，`GridSize = 2000` |
| `Barotrauma.CampaignSettings` | 原生战役倍率 | 原生已自带 `FuelMultiplier`、`OxygenMultiplier`、`WorldHostility`、`RepairFailMultiplier` 等属性 |

### 2.3 已定位的 5 大原版源码瓶颈（必须直面修复）
1. **`Level.Generate` 隐藏 3 处 $O(N^2)$ 算法陷阱**：
   - Voronoi 合法性校验双层循环 `cells[j].IsPointInside(cells[i].Center)`（无视刚建好的空间网格 `cellGrid`）；
   - `edge.IsSolid = !cells.Contains(adj)` 对 `List<VoronoiCell>` 做线性扫描；
   - 洞穴单元转移时对 `List` 反复 `Contains`/`Remove`。
   - **解法**：空间网格 `cellGrid` 查询 + `HashSet<VoronoiCell>` 替代，大地图生成预计提速 ~100×。
2. **`LevelRenderer.RenderWalls` 零视锥剔除**：
   - 原版将全图墙体塞入整块 `VertexBuffer`，每帧全量提交 GPU 绘制，大地图下顶点与带宽开销线性爆炸。
   - **解法**：按 `16,000 × 16,000` 空间分块构建子网格，每帧按 `cam.WorldView` AABB 视锥剔除后仅提交可见分块。
3. **`Sonar.Ping` 与 `Sonar.Update` 的 4 处硬编码**：
   - `Level.Loaded.GetCells(pingSource, 7)` 导致地形扫描被硬锁死在 `7 × 2000 = 14,000 px`（140m）天花板；
   - 回波点采样间距写死 `350f`（拉远量程后回波点数暴涨，必须按当前量程做自适应 LOD 步进）；
   - 直接跳过 `!character.Enabled`（超出 `Params.DisableDistance` 休眠的远方巨怪声呐全盲，必须引入 A-Life 宏观声学代理回波）；
   - `Sonar.Update` 将 `AITarget.SoundRange` 抬到 `Range / zoom`（必须将“显示/探测半径”与“引怪噪音半径”解耦，避免开远程声呐把全图怪拉过来）。
4. **`CampaignMode.SelectSummaryScreen` 与 `SinglePlayerCampaign.DoLevelTransition`**：
   - 原版已经用 `Task.Run` 异步跑 `StartRound` 关卡生成。
   - **解法**：当潜艇逼近任一出口阈值时，后台线程提前投机生成纯数据层的 Voronoi/主干道/POI 骨架（严禁后台触碰 Box2D/MonoGame）；真正触发切图时秒接预生成结果，并用轻量巡航过渡画面隐藏 `RoundSummary` 停顿。
5. **潜望镜与镜头控制挂点**：
   - `Character.ControlLocalPlayer` 通过 `item.Prefab.OffsetOnSelected * item.OffsetOnSelectedMultiplier * item.GetOffsetOnSelectedMultiplierFromComponents()` 决定视野偏移；
   - `Camera.MoveCamera` 通过 `GetZoomAmount` / `MinZoom` 决定缩放倍率。
   - **解法**：在此无侵入挂载滚轮无级光学变焦与远距侦察偏移（可参考 `Immersive Periscope` 的测距标尺反馈）。

### 2.4 本机快速反编译核验 `Barotrauma.dll` 技巧
后续新增任何 Harmony Patch 前，必须先反编译确认目标方法体与签名。本机用 `dotnet fsi` 直接 `#r "ICSharpCode.Decompiler.dll"` 会因 `System.Collections.Immutable` v8/v9 版本冲突报错；**正确姿势**是脚本内新建隔离的 `AssemblyLoadContext`，在 `Resolving` 事件中优先从 `E:\SteamLibrary\steamapps\common\Barotrauma\` 加载依赖，再反射调用 `CSharpDecompiler.DecompileTypeAsString(new FullTypeName(new TopLevelTypeName(ns, name, 0)))`。

---

## 3. 五大核心子系统设计蓝图

### 3.1 Subsystem A：大扇区生成与渲染引擎
- **确定性种子强约束**：客户端与服务端必须在相同 `(Seed, SectorScale, ConfigHash)` 下产出完全一致的拓扑，严防联机 `Level equality check failed`。
- **空间分区**：在扇区内规划多个独立 POI 槽位（航道安全区 + 多个分支探索区 + 下层开阔 Boss 盆地），并通过 `LevelGenerationParameters` 运行期动态修饰（**禁止 XML `<Override>`**）。
- **渲染与对象优化**：`16,000 × 16,000` 墙体分块剔除 + 保持 `LevelObjectManager` 可见对象池预算受控 + 零 GC 热路径（避免每帧在渲染/声呐循环内 `new List/HashSet`）。

### 3.2 Subsystem B：分级远距声呐、光学潜望镜与 A-Life 宏观生态
- **三档声呐模式**：近程战术（~100m 高精低噪）/ 巡航中程（~200m）/ 深海长距（~350m 低频远探，仅勾勒大地形轮廓与大型生物低频特征，不暴露全图细节）。
- **A-Life 宏观代理层（MacroAgent）**：
  - 记录本扇区高威胁游弋生物/Boss 的逻辑位置、巡逻路径与声纹特征；
  - 当真实 `Character` 因超出 `DisableDistance` 处于 `!Enabled` 休眠态时，由 `MacroAgent` 在远洋低频刷新位置并向长距声呐提供模糊回波；进入激活圈后无缝移交/同步回真实 `Character` 实体。
- **光学潜望镜**：滚轮平滑缩放（如 `1.0×` ↔ 远距侦察倍率）+ 简洁测距与方位标尺。

### 3.3 Subsystem C：母港折返、多出口过渡与异步预生成
- **母港折返**：允许船长驶回起点前哨站对接，弹出选择「**停靠补给/卸货/存盘（保留当前扇区进度）**」或「**结束本轮并推进星图世界**」。
- **多出口**：扇区边界依据当前星图节点连线生成对应出口标位，驶入不同出口直接前往不同目标站点。
- **伪无缝过渡**：接近出口时后台预计算目标扇区纯数据拓扑，过渡瞬间压缩至 1~2 秒内并以巡航过场平滑衔接。

### 3.4 Subsystem D：安全锚泊点中途存盘（Sidecar 快照）
- **触发前提**：潜艇处于安全停泊态（靠近母港/已激活信号塔/无活跃仇恨怪且无致命漏水），点击控制台或暂停菜单「**锚泊保存**」。
- **保存策略**：
  - 不重写原版实时物理快照，改由 Sidecar JSON（伴随战役存档 Key 绑定）记录：当前扇区确定性种子与参数、潜艇精确锚泊坐标、已完成/已探索 POI ID 集合、已击杀 Boss 集合、任务进度增量；
  - 舰体本身状态与船员物品复用原版潜艇/船员序列化管线（经由 `PluginCampaignSaveDelegate` / `SaveUtil` 协调）。
- **读档恢复**：加载该战役时按确定性种子秒重放同一扇区地形 → 跳过已清空 POI/已击杀 Boss → 将潜艇精确放置到锚泊坐标并恢复任务进度。

### 3.5 Subsystem E：平衡滑块系统（原生 `ISettingsService`）

所有参数通过官方 `Barotrauma.Plugins.ISettingsService` 注册为 `FloatSetting` / `BooleanSetting`，统一采用 `SettingSyncMode.ServerAuthority`（仅房主/管理员可改，联机客户端自动同步，**绝不污染 `.sub` 存档属性**）。

#### 推荐默认滑块表（默认 = “深海生活”预设）
| 分组 | Setting ID（建议） | 默认值 | 范围（步进） | 实证引擎挂点与实现要求 |
| :--- | :--- | :---: | :---: | :--- |
| 持续消耗 | `eo_fuel_consumption_mult` | **`0.50×`** | `0.20 – 2.00` (`0.05`) | Postfix `ReactorBase.GetFuelConsumption()`：统一覆盖原版与所有模组反应堆，与原版 `CampaignSettings.FuelMultiplier` 及天赋乘法叠加；UI 提示中同时显示**最终等效倍率**防双重打折 |
| 持续消耗 | `eo_natural_deterioration_mult` | **`0.50×`** | `0.10 – 2.00` (`0.05`) | Prefix `Repairable.UpdateDeterioration(float deltaTime)`：**仅在 `ForceDeteriorationTimer <= 0f` 时缩放 `deltaTime`**；同时拉长故障冷却并减缓自然老化，**不削弱战斗/进水/过载/破坏伤害** |
| 航行节奏 | `eo_cruise_speed_mult` | **`1.25×`** | `1.00 – 2.00` (`0.05`) | 运行期动态修饰引擎推进力，**绝不修改 `Engine.MaxForce` 序列化字段** |
| 航行节奏 | `eo_ambient_monster_density` | **`0.50×`** | `0.10 – 2.00` (`0.10`) | 仅压低常规航道巡逻刷怪密度；**POI 据点与 Boss 盆地强度独立不受稀释** |
| 海域探测 | `eo_sector_scale_mult` | **`2.00×`** | `1.00 – 3.00` (`0.25`) | 锁死上限 `3.0×` 守住 Box2D 与性能黄金区间 |
| 海域探测 | `eo_sonar_range_mult` | **`2.00×`** | `1.00 – 3.50` (`0.25`) | 同步放大三档声呐量程与地形扫描 Cell 半径 |
| 经济平衡 | `eo_routine_loot_mult` | **`0.75×`** | `0.25 – 2.00` (`0.05`) | 抑制多 POI 基础物资通胀；Boss 与遗迹稀有掉落保持 `1.00×` |

#### 预设与平衡硬规则
- **顶部一键预设**：
  1. `深海生活（默认）`：上表默认值；
  2. `原版硬核`：消耗/劣化/怪密度全 `1.00×`，仅保留大海域与远距探测；
  3. `悠闲漫游`：燃料 `0.30×`、劣化 `0.30×`、航道怪 `0.30×`。
- **不默认打折的短周期消耗**：氧气罐、手持电池、炮弹、医疗品默认保持 **`1.00×`**（大海域拉长的是航行与艇内生活时长，而非单次 EVA 或单场战斗时长；如确有需要再放折叠高级项）。
- **防误触下限**：消耗滑块最低保留 `0.10× / 0.20×`，避免拉到 `0` 让玩家误以为出 Bug。

---

## 4. 兼容性设计原则与社区参考矩阵

### 4.1 兼容性铁律
1. **零 XML `<Override>`**：所有内容与参数修饰尽量在运行期通过 C# / Harmony 动态生效。
2. **四大模块化总开关**：`[大海域生成]`、`[长距声呐与潜望镜]`、`[平衡滑块]`、`[锚泊存档与多出口]` 均提供独立开关，方便玩家与 `Real Sonar`、`DynamicEuropa` 等重度大改按需混装。
3. **不重复造潜艇日常轮子**：与 `Hungry Europans`（烹饪/饥饿）、`Neurotrauma`（拟真医疗）、`XenoEnergistics`（AE2 物流）、各类潜艇包与巨怪包（`Barotraumatic` / `Gargantuan Leviathan`）天然互补。

### 4.2 社区同类参考项（可作为调研对照，绝不照抄其缺陷）
| 社区模组 | 参考价值 | 已知局限 / 避坑点 |
| :--- | :--- | :--- |
| **DynamicEuropa** ([GitHub](https://github.com/UnhappyWithMyUsername/DynamicEuropa)) | 战役地图扩张、丰富站点与经济体系 | 仍是单线走廊且未修大地图底层生成/渲染性能 |
| **More Level Content [Swan Song]** (MIT) | 途中海盗前哨、支线事件与自定义结构注入 | 联机容易 `Level equality check failed` → 强警示必须确保生成纯确定性 |
| **DEEP** | 打通海床边界的深海空间压迫感 | 偏极端高压恐怖而非生活向 |
| **Extended Sonar Range (ESR)** | 按终端分级量程、动态量程标尺、同步适配轨道炮远程阻力 | 需自证突破 `GetCells(..., 7)` 140m 地形硬顶与休眠怪盲区 |
| **Tactical Sonar** | 频谱图、分脉宽模式、矿物分类扫描 | 交互偏硬核，我们保持简洁三档更易上手 |
| **Immersive Periscope** | 潜望镜变焦动态清晰度、激光测距、弹道遥测 | 可借鉴轻量化光学变焦与测距标尺 |
| **Real Sonar** | 强声学策略代价 | 与声呐模块重叠，必须给开关让位 |
| **Performance Fix / ProjectEP** | 实体分级降频更新（Item Priority List）与多核实践 | 优化船内实体 Tick，与我们的“地形生成/渲染/声呐优化”互补 |
| **MoreOutpostMissions** | 折返任务与大任务池注入 | 仍绑定原版单回合结束流程 |

---

## 5. 分阶段开发路线图（Roadmap）

### Phase 0：工程脚手架与基础设施
- 确认最终模组名与命名空间；参照 `XenoEnergistics` 搭建 `.sln`、`SharedSource`、`ClientSource`、`ServerSource`、`Tests`、`PluginInfo.xml`、`filelist.xml`、`build.ps1`。
- 落地 `ISettingsService` 完整滑块配置系统 + 预设切换 + 中英文 `Content/Texts/` 双语词条（严格 `KEY_DIFF = 0`）。
- 跑通 `./build.ps1` 及空壳插件进游戏无红字加载验证。

### Phase 1：大海域底层性能优化 + 核心消耗滑块（首个可玩闭环）
- 修复 `Level.Generate` 的 3 处 $O(N^2)$ 循环（先做基准耗时对比日志）。
- 实现 `LevelRenderer.RenderWalls` `16,000 × 16,000` 分块视锥剔除（实测大地图帧率与 DrawCall）。
- 动态缩放扇区尺寸（`1.0× – 3.0×`）+ 落地燃料消耗（`0.50×`）、自然劣化（`0.50×`）、航速补偿（`1.25×`）、常规刷怪密度（`0.50×`）与物资倍率滑块。
- **里程碑验收**：单人/联机进 `2.0×` 扇区，载入不卡死、稳帧航行、燃料/劣化/航速符合滑块预期、退出保存后 `.sub` 无属性污染。

### Phase 2：分级远距声呐 + 光学变焦潜望镜 + A-Life 宏观回波
- 突破 `Sonar.Ping` 的 `GetCells(..., 7)` 硬顶 + 距离自适应回波 LOD + 探测距离/噪音半径解耦 + 三档量程切换 UI。
- 实现潜望镜/炮台滚轮平滑光学变焦与测距标尺。
- 落地 A-Life 宏观游弋代理层（休眠态巨怪/Boss 声学回波）与深渊开阔 Boss 盆地生成。

### Phase 3：单扇区多 POI、母港折返、多出口与投机异步预生成
- 单扇区稳定生成 4~6 个独立 POI（沉船/遗迹/巢穴/矿脉/信号塔）。
- 支持返航母港休整卸货而不强制切图；支持扇区边界多出口按星图拓扑跳转。
- 实现接近出口后台投机预生成纯数据几何 + 轻量巡航过渡遮罩。

### Phase 4：安全锚泊点中途存档与生态兼容打磨
- 实现安全锚泊点 Sidecar JSON 存读（种子 + 坐标 + POI/Boss/任务差分恢复）。
- DedicatedServer 多人联机同步压测（含确定性种子哈希校验、客户端热同步滑块）。
- 与 `Hungry Europans`、`XenoEnergistics`、`Real Sonar`、`DynamicEuropa` 混装兼容性回归测试。

---

## 6. 新对话接手 Checklist（给下一个 Agent）

1. **先读 `AGENTS.md` 与本文件**，不要重新发散推翻已验证的引擎结论。
2. **第一步与用户确认 2 件事即可动工**：
   - 最终模组名称/目录名（当前暂定 `EuropaOdyssey`，若用户改名同步调整目录与 `.csproj`）；
   - 是否立即按 **Phase 0 + Phase 1** 搭建 `IBarotraumaPlugin` 双端工程脚手架。
3. **动手写任何 Harmony Patch 前**：务必用隔离 `AssemblyLoadContext` + `ICSharpCode.Decompiler.dll` 反编译核验 `Barotrauma.dll` 目标方法的精确签名、局部逻辑与联机 Client/Server 分支，严禁盲猜。
4. **每次构建必验**：关闭 `Barotrauma.exe` 后运行 `./build.ps1`；确认零 `<Override>`、中英文词条键 100% 一致、`Server.dll` 零客户端渲染/UI 引用。
