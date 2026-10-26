# 晨岛候选：放置拒绝说明（2026-10-26）

依据：本轮已批准的Demo局部说明改善。起始HEAD `72c14a0`，修改前工作树干净。仅细分说明，不改变有效放置条件或正式玩法。原`PlacementInvalid`已经写了“四格”，本次不是补一个此前不存在的距离规则，而是说明该距离以建筑中心计算。

## 原判断与本次做法

按实际`InspectPlacement`的顺序，显示最先不满足的一项：

1. `placement_center_distance`：建筑中心与角色距离须`<=4`；中心仍为`x+width*.5, y+height*.5`，继续用原Distance计算，不取整、不加容差。
2. `placement_ground_incomplete`：占地每格仍逐一检查`DawnMap.Walkable(px+.5,py+.5,SealOpen)`，未完整落在可走地面则说明避开虚空、障碍或未解封区域。
3. `placement_player_occupied`：人物仍不能位于原扩大0.3格矩形内部，保留四个严格`>`/`<`不等号以及float人物坐标的原比较方式。

只有三项全部通过才调用原`_sim.CheckPlaceDevice`；重叠、物品、矿床、科技等检查和原错误保持不变。原逐项合并布尔值改为返回首个失败项；地图判断无副作用，有效放置集合不变。

预览和点击都通过同一`InspectPlacement`取得诊断，并共用本地化文案函数。几何拒绝点击继续仅Toast，保留原来没有Error声音/错误日志的反馈；其余CheckPlaceDevice失败继续原Result，不扩展音效或提交行为。

## 测试与未测

使用已有InternalsVisibleTo供internal纯几何查询的小测试，不实例化GL、不增加公开API。覆盖2/3格建筑恰好4格及下一float超距、真实岛缘完整占地、封门开关、0.3边缘两侧的原float比较、错误优先级。既有放置物品/设备事务测试仍执行。

## 本轮实际结果

收到根任务只读诊断源码完成通知后，顺序各执行一次：

| 检查 | 结果 |
| --- | --- |
| `git diff --check`、resx XML/重复键 | 通过，328键无重复 |
| `verify-build.ps1 -Configuration Debug` | 通过，0错误、20个其他既有文件警告，31个有效shader |
| `verify-tests.ps1 -Configuration Debug`（CI分类） | 229/229通过，含本次新增6例 |
| `verify-build.ps1 -Configuration Release` | 通过，0错误、20个其他既有文件警告，31个有效shader |
| `verify-tests.ps1 -Configuration Release`（CI分类） | 229/229通过，含本次新增6例 |

日志在Git忽略目录`.dev-studio/qa/placement-feedback-20261026/`（`debug-build.log`、`debug-ci.log`、`release-build.log`、`release-ci.log`）。修改的放置实现、测试和本轮根任务追加的只读诊断文件无编译警告；既有放置物品/设备事务测试也在上述CI分类内通过。

本任务实际5文件：`DawnSession.PlacementPreview.cs`、`DawnSession.Actions.cs`的一行错误分支、`DawnStrings.resx`的3个键、新`DawnPlacementGeometryFeedbackTests.cs`及本说明。根任务的诊断源码/说明未由本任务改写；统一构建包含这些已完成的独立改动，不将其另计为本任务新增测试。

GUI仍需根任务在菜单包隔离接续后验证预览文案、点击一致性、换行与原静音Toast。自动测试不等于GUI验收；本任务没有操作GUI或普通存档，没有提交、推送、封包或自动续跑。
