# 晨岛候选：返航确认防困档（2026-10-26）

依据：本轮已批准的Demo候选修复。起始HEAD为`be7d1e1`，修改前工作树干净。本任务未修改Studio、存档结构、能量数值或地图；不自动折回、不退款、不送物。

## 缺陷与最小规则

旧流程允许主岛最低60（火调校72）出发，风脊剩30（36），开始返家后为0；此时再确认“返回最初起飞点”会落回无塔风脊且无再次返家的电量。此前未落地退出会退预留，但正常完成这次折回会清预留，因此不能靠原中断恢复消除此缺陷。

本次仅增加确认前检查：若本航程最初从风脊出发，折回后必须保留一份当前`FlightEnergyCost`（30或36）供再次返家；不足则禁确认，并明确提示点右上角“返回”继续现有回主岛航程。主岛出发仍可正常折回；保留确认入口与原扣费、落地和退出恢复逻辑。

领域层`CheckFlightAbortReturn`只读，不扣费、不退款。UI预检和`ConfirmFlightReturn`执行入口都检查同一规则，拒绝发生在改写目标、原点、进度之前。重复请求始终使用最初`_flightDeparture`，不把途中的`_flightOrigin`当陆地目的地。

## 实现与自动检查

- `DawnSimulation.Production.cs`：可测试的只读检查，沿用现有费用与浮点容差。
- `DawnSession.Actions.cs`／`.UI.cs`／`DawnStrings.resx`：重复校验、禁确认、解释及继续当前航程路径。
- `DawnSession.Inspect()`：新增只读`flight`诊断，含flying/returning/progress/lane/departure/origin/target/reservedEnergy；不改变保存格式。
- `DawnFlightEnergyTests`：新增普通/火调校共8例，覆盖最低往返→末次返程0电拒绝、风脊返程仍余一份费用允许、差0.001拒绝、主岛0余电允许、重复检查不变状态、未落地快照仍退本次预留。
- `.github/workflows/build.yml`：仅新增`workflow_dispatch`入口；原PR与main push触发、步骤和权限不变。手动运行后须核对运行自身`head_sha`，不能把旧`6da837c`运行关联的动态PR头字段当作新头通过证据。

本轮实际检查（收到根任务确认旧Debug已关闭后顺序执行）：

| 检查 | 结果 | 本地日志 |
| --- | --- | --- |
| `git diff --check`、resx XML/重复键 | 通过；321个键，无重复 | 工具输出 |
| `verify-build.ps1 -Configuration Debug` | 通过；0错误，20警告；31个有效shader | `.dev-studio/qa/return-stranding-20261026/debug-build.log` |
| `verify-tests.ps1 -Configuration Debug`（既有CI分类） | 215/215通过，含新增8例 | `.dev-studio/qa/return-stranding-20261026/debug-ci.log` |
| `verify-build.ps1 -Configuration Release` | 通过；0错误，20警告；31个有效shader | `.dev-studio/qa/return-stranding-20261026/release-build.log` |
| `verify-tests.ps1 -Configuration Release`（既有CI分类） | 215/215通过，含新增8例 | `.dev-studio/qa/return-stranding-20261026/release-ci.log` |

构建警告来自其他既有GLShader、EscapeMenu、ExampleMod、TypeLoading与TestSerialize等文件，本次修改的Dawn运行时/领域层/测试文件无编译警告。日志位于Git忽略目录，不包含玩家存档。本任务未进行GUI、提交、推送、关闭/重开PR或触发远端工作流；本地通过不代表新头已获远端CI验证。

## 根任务实机待验

1. 最低60/72主岛起飞，抵达风脊，再起飞回家至0电：请求返航后确认禁用，显示剩余电量/所需费用；点“返回”后沿原目标主岛继续，不能偷偷改线或耗电。
2. 风脊起飞后仍余30/36：允许确认折回，落地保留这些余电，能够再次起飞返家。期间多次打开/关闭请求窗口不变电量。
3. 主岛去程折回照旧，仍扣既有一份费用。观察诊断departure始终是最初陆地点。
4. 末次返家途中及已确认折回途中保存退出，继续时仍回最初陆地点并恢复本次预留；无二次退款、空中出生或重复到岛奖励。

本说明不把领域测试视为GUI验收；候选仍需人工Review及实机QA。

## 整合补记

整合人已复核检查和确认入口：拒绝先于目标/原点改写，使用最初陆地departure，不对实时电量做二次扣费或退款。另由正常生产路线复核发现旧机巧提示遗漏“先制成1块铜板”的研究前置；仅将 `Hint_automation` 文案补为先造压机并供灵、压首板、再学机巧和连接矿炉压，不改配方、前置或目标数量。该字符串调整后 Debug/Release 又各构建成功，0错误、6条既有引擎警告、31有效shader，日志 `artifacts/dawn/qa-return-integrated-*-build-20261026.log`。215项领域/CI检查记录仍见上表，文案实际显示待新运行。
