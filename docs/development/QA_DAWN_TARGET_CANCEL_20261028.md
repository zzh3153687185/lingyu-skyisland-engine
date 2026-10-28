# 取消锁定按钮局部实测

2026-10-28，Issue #11 / Draft PR #12。仅Debug开发`dawn.guardian`新夹具，显式`AURA_QA_AUTOPAUSE=1`，观察辅助改变时间推进；不能替代普通Release守卫战或连续体验。本轮没有改产品代码、赠普通物品或动当前普通源。

使用已有干净11d0be4 Debug构建（studio-build.json为03:56:27 UTC，不是当前源码HEAD重建），实际AuraEngine.dll SHA256 `D534A729C1F29A2169AE009A0E2D56EA2C45298312A3A9F01CA4304EF8375F66`。新运行目录`.dev-studio/qa/target-cancel-20261028/runtime`，只复制Content及ConfigurationTables，不复制bin中旧Dawn/Worlds。SaveId `bc36617f2d1d4b6a81dddcc5b852264d`、developer/fixture，实际Inspect确认Debug、观察enabled=true/paused=true；保存路径在该次runtime的developer目录。

| 阶段 | 实际观察 |
| --- | --- |
| 初次受击断点 | HP78、守卫180、目标null、手持木；[状态](evidence/20261028/target-cancel/before-lock-state.json) |
| 点击固定附近目标，推进到下次受击 | HP56、守卫150、目标为guardian，观察再次暂停；[画面](evidence/20261028/target-cancel/locked-paused.png)、[状态](evidence/20261028/target-cancel/locked-paused-state.json) |
| 点击明确“取消锁定”按钮，推进到下次受击 | HP34、目标null、守卫仍150，固定入口重新显示；[画面](evidence/20261028/target-cancel/cancelled-paused.png)、[状态](evidence/20261028/target-cancel/cancelled-paused-state.json) |

取消后敌人仍攻击，说明没有把敌人全局暂停当成取消效果；守卫HP未再减少和目标字段清空一起支持取消了自动追击/攻击。取消不是撤销敌人的威胁，也不是脱战无敌。没有将fixture原木5伤当铜刃结算故障。

[6条观察/输入日志](evidence/20261028/target-cancel/input-timing.jsonl)使用记录器保留真实时序。原生X关闭，[实际ExitCode0、非强停、守护自然退出0](evidence/20261028/target-cancel/cancel-exit.json)；末状态exited，无游戏/构建残留。普通e70bb…档不是此测试的输入。

本条只补Q18明确取消按钮。右键移动/空地攻击/多目标切换/遮挡全部组合、其他尺寸与默认Release实时战斗仍待，不以一次局部结果把Q04/Q18全置通过。
