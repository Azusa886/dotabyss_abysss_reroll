# dotabyss_abysss_reroll

🐻8fq g🐻🐎 一款帮助你轻松重刷🐻➗的sm深渊的插件

- 出了问题建议去找：龙娘、猫娘、大肥鱼
- 支援：PC-X 版（已适配 2026-12-26 游戏更新：常规深渊 150 层 / 特殊深渊 30 层）
- 当前版本：**v1.12**（基于原仓库 [DotGoodGirl114514/dotabyss-remaster](https://github.com/DotGoodGirl114514/dotabyss-remaster) 的 **v1.6.4** 修改；原版功能介绍、截图等请见原仓库）

## 相较原版 v1.6.4 的改动

### 适配 2026-12-26 游戏更新
- 特殊深渊（禁踏領域）战斗响应的 `quest_type=111` 也识别为 NETHER(深淵)，修复「特殊深渊重刷设置未生效」。
- 常规深渊上限 150 层 / 特殊深渊上限 30 层；特殊深渊 1–30 層規則（`nether_type=2`）参与匹配，`FindNetherRule` 按 `nether_type` 过滤。
- 常规深渊 91–150 层規則重做：普通戰鬥 金≥1 或 紅≥1；強敵/Boss 金≥2 或 紅≥1；上限 50。
- カオスコード（`level>=2`）评分：8 个负面 ID（味方全体攻撃/防御/会心/最大HP ↓、敌全体攻撃/防御↑ 部分）最低优先，其他カオスコード低优先（避开己方生命/防御）。
- 特殊深渊选卡颜色优先级：**紫 > 红 > 黄 > 蓝**；常规深渊未开「Code 紫優先」时 **蓝优先**。
- 「Code 紫優先」仍为 OFF 默认；侵蚀门槛 `nether_buff_purple_first_until_erosion=50`。

### 修复
- **侵蚀率 ≥80 警告弹窗导致「エラーが発生しました」**：AutoPath 检测到弹窗（`浸食率が80%以上です`）时暂停移动、不发 `start-battle`；选卡/Buff 流程结束后重计 settle（3.5s）；AutoPlayer 自动点击弹窗的 `#FullScreenCloseButton` 关闭弹窗。
- **编队界面确认后无法直接进入深渊**：移除 `NetherApiDataStore.RequestNetherStartAsync` 的 Harmony 前缀（检查点跳层改写功能因此停用，`nether_checkpoint_override_floor=10` 与原生一致）。
- 适配 12/26 新 API 签名（Checkpoint、NetherRoute 读取 `m_nether_id`、`NetherRule.nether_type`、`NetherBuffPicker` 的 `_nameTexts` / array 读取、TransitionNetherFloorSelectionScene 参数等，细节见 `src/` 与 `tools/patches/`）。

### 配置说明
- `reroll_config.json` 的 `auto_click_labels` 加入 `確認して次へ`、`FullScreenCloseButton`；`center_click_labels` 加入 `確認して次へ`（改用指针事件 center-click，等同手动点击）。
- 随包 `nether_rules` 7 条：

| 楼层 | 类型 | 保留条件（OR） | 上限 |
| --- | --- | --- | --- |
| 1–30 特殊深渊 | 強敵/Boss（3,2） | 金≥1 或 紅≥1 | 50 |
| 1–30 特殊深渊 | 普通戰鬥（1） | 金≥1 或 紅≥1 | 50 |
| 1–40 常规 | 1/2/3 | 紅≥1 或 鑑定石 `110001` | 40 |
| 41–90 常规 | 普通戰鬥（1） | 金/紅/鑑定石 `110001` | 100 |
| 41–90 常规 | 強敵/Boss（3,2） | 金≥2 或 紅≥1 或 鑑定石 | 0（无限） |
| 91–150 常规 | 普通戰鬥（1） | 金≥1 或 紅≥1 | 50 |
| 91–150 常规 | 強敵/Boss（3,2） | 金≥2 或 紅≥1 | 50 |

- 規則中的保留條件是 **OR**，任一項達標即保留該場；`reroll_attempt_cap=0` 表示無上限。
- 同包附帶 `AbyssSniffFix` v1.3.10：深淵入口自動交互（消耗/消費→確定→出撃→行わない→挑む）、檢查點三次確認（続行する→行わない→送らない）、結算畫面1自動點「確認後繼續」、結算畫面2全量統計寫入 `BepInEx/plugins/abyss.txt`、右上角面板「深淵刷取次數」(- / + 按鈕，進入結算畫面1 時 -1，0 次不再進深淵)。

## v1.12 更新自述（2026-12-31）

- **普通深渊自动选择最大楼层 + 自动确认改为仅总开关 ON 时运行（AbyssSniff）**：`NetherFloorAutoSelector.Tick()` 与 `ShouldHoldConfirm()` 均检查 `RerollToggles.Master`；总开关 OFF 时不执行楼层选择/确认并重置内部状态，AbyssSniffFix 原有的「确定/確定」点击不会被等待逻辑阻挡。总开关 ON 时行为同 v1.11（切检查点模式 → 选右侧最大楼层 → 点击 `_confirmButton` 确认）。
- 版本号：AbyssSniff 1.11 → 1.12；AbyssSniffFix 仍为 1.3.11。

## v1.11 更新自述（2026-12-31）

- **普通深渊自动选择最大楼层后自动完成确认（AbyssSniff）**：进入普通深渊（`NetherType.Nether1`）的楼层/難易度选择界面（`Project.Nether.Party.FloorLevelSelect.SubViewController`）时，自动切到「检查点」模式并选中右侧最大楼层；选好后自动点击界面确认按钮（`_confirmButton`，AppButton）完成确认，不再依赖「確定」文本匹配。
  - 确认按钮不可交互时等待重试；点击成功后不重复点击；5 秒超时放行，由 AbyssSniffFix 1.3.11 的「确定/確定」点击兜底。
- 其余同 v1.10：仅普通深渊生效；不依赖界面语言（日语原版 / 中文翻译补丁均可）；不影响特殊深渊、探索、災厄。
- 版本号：AbyssSniff 1.10 → 1.11。

## v1.10 更新自述（2026-12-31）

- **新增：普通深渊入口自动选择最大楼层数（AbyssSniff + AbyssSniffFix）**：进入普通深渊（`NetherType.Nether1`）的楼层/難易度选择界面（`Project.Nether.Party.FloorLevelSelect.SubViewController`）时，自动切换为「检查点」模式并选中楼层标签列表最右侧最大楼层（取 `_checkPointFloorLevels` / `_floorLevels` 最大值；点击 `NetherFloorLevelLabelView.Button`；标签未实例化时设置 `CurrentLabelIndexRP` 并 `JumpToDataIndexAsync` 滚动后点击）。
- AbyssSniffFix **1.3.11**：点 `确定/確定` 前检查主插件 `NetherFloorAutoSelector.ShouldHoldConfirm()`，等最大楼层选好再确认；5 秒超时自动放行。仅普通深渊生效，不影响特殊深渊/探索/災厄。
- 不依赖界面文本，日语原版与叠加中文翻译补丁（AbyssMod）均可使用。
- 版本号：AbyssSniff 1.9 → 1.10；AbyssSniffFix 1.3.10 → 1.3.11。

## v1.9 更新自述（2026-12-30）

- **新增：两种深渊中角色死亡自动重开（AbyssSniff）**：仅对普通深渊、特殊深渊（禁踏領域，`quest_type=110/111`）启用；战斗中任意我方原场角色（`InstanceType=OriginalUnit`，不含召唤物）阵亡时，自动执行**与重刷相同的操作**（沿用 `mode` 配置，默认 `nether_reload` → 返回楼层选择并重新进入；受「总开关」「深淵」开关控制）。
- 检测：Harmony postfix `UnitHpStatus.Damage` → 解析 `DamageAttribute.Target` 得到 `CharacterStatus`（`Side=Player`、`InstanceType=OriginalUnit`、`IsDead/IsDeadEnd`，并补查 `NormalHp.IsDead`）；若死亡状态当帧未更新，1.5s 内每 0.3s 补检。一场战斗只触发一次，收到新的战斗响应后自动重置。
- 不依赖界面语言：日语原版与叠加中文翻译补丁（AbyssMod）均可使用；不影响探索、災厄。
- 版本号 1.8 → 1.9；`src/AbyssSniff` 反编译源码已修复编译错误并可重新编译；AbyssSniffFix 仍为 v1.3.10。

## v1.8 更新自述（2026-12-30）

- **深渊入口自动交互**：深淵TOP 自动点 `消耗`/`消費`（Button_Start）→ 難易度選択 `确定`/`確定` → 編成 `出撃` → スキップ確認 `行わない` → 挑む `挑む`；`決定`/`OK` 由 AutoPlayer 原有目标处理。
- **每 10 层检查点自动确认**：探索続行確認 `続行する` → スキップ確認 `行わない` → 拠点に送るアイテム（送道具画面）`送らない`。
- **深渊结算**：结算画面1 自动点「确认后继续」（修正 AbyssMod 翻译后 AutoPlayer 匹配不到而卡住）；结算画面2 读取结算数据全量统计带回的道具（金色5阶/红色5阶/金色6阶/红色6阶），追加写入 `BepInEx\plugins\abyss.txt`（格式：`深渊通过时间--金色 5阶数量  红色 5阶数量  金色 6阶数量  红色 6阶数量`），统计后自动点「下一步」离开结算并继续下一轮。
- **控制面板「深淵刷取次數」**：右上角面板新增一行 `深淵刷取次數 [-] N [+]`（15 号加粗白字）；进入结算画面1 时剩余次数 -1 并立即保存/刷新面板（`BepInEx\plugins\AbyssSniff\data\run_limit.txt`）；次数为 0 时不再自动进入深渊。交互等待 5s，第二次→第三次确认间隔 3s。
- **配置**：`force_chain_allow_names` 增加中文名 `热情能量水晶`、`冲击能量水晶`（AbyssMod 翻译后名字匹配，水晶自动施放生效）。
- **版本号** 1.7 → 1.8。

## LV5 金／紅裝袋子 ID

將想要的袋子 ID 填入 `pass_requirements[].content_ids`。91–100F 使用 `ナゾの袋ランク5`（`2102xx`），101–150F 使用 `浸食ナゾの袋ランク5`（`2103xx`，101–130F 與 131–150F 共用同一組 ID），兩組 ID 不可混用。

> 90F 仍屬於 41–90F；`ナゾの袋ランク5` 從 91F 開始。131–150F 觀測到的掉落袋均為 `浸食ナゾの袋ランク5`（`2103xx`）。

| 武器種類 | 91–100F 金 | 91–100F 紅 | 101–130F 金 | 101–130F 紅 | 131–150F 金 | 131–150F 紅 |
| :---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 片手剣 | `210221` | `210231` | `210321` | `210331` | `210321` | `210331` |
| 両手剣 | `210222` | `210232` | `210322` | `210332` | `210322` | `210332` |
| 拳 | `210223` | `210233` | `210323` | `210333` | `210323` | `210333` |
| 弓 | `210224` | `210234` | `210324` | `210334` | `210324` | `210334` |
| 銃 | `210225` | `210235` | `210325` | `210335` | `210325` | `210335` |
| 杖 | `210226` | `210236` | `210326` | `210336` | `210326` | `210336` |
| 魔導書 | `210227` | `210237` | `210327` | `210337` | `210327` | `210337` |
| ピッケル | `210228` | `210238` | `210328` | `210338` | `210328` | `210338` |

## 仓库内容 / 安装

- `你需要先下载https://github.com/DotGoodGirl114514/dotabyss-remaster的1.6.4版本再使用本项目的releases进行替换`.
- `v1.12/`：发布包（`BepInEx/plugins/AbyssSniff/AbyssSniff.dll`、`reroll_config.json`、`BepInEx/plugins/AbyssSniffFix/AbyssSniffFix.dll`、`更新说明.md`、`SHA256SUMS.txt`）。关闭游戏与 DMM 后把 `BepInEx` 覆盖到游戏根目录即可；安装/升级细节见原仓库 README 或 `更新说明.md`。
- `src/AbyssSniff/`：stage14 反编译 C# 源码（含 `AbyssSniff.csproj`；v1.12 已修复反编译语法/类型歧义并加入角色死亡重开、普通深渊自动选最大楼层及自动确认（仅总开关 ON 时运行）功能，编译需自行提供 .NET 6 参考程序集与 BepInEx/Project/Il2CppInterop 等引用）。
- `src/AbyssSniffFix/`：AbyssSniffFix v1.3.10 源码（`Plugin.cs`）。
- `tools/patches/`：`patch_stage5..14.ps1` IL 补丁脚本（Mono.Cecil）。
- `更新说明.md`：本次修改说明与 SHA-256。

## 鸣谢

- 原版 Dot Abyss Remaster 作者：[DotGoodGirl114514](https://github.com/DotGoodGirl114514)
