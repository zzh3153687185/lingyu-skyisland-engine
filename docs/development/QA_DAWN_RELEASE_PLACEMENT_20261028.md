# Release身份、恢复与放置输入回归

2026-10-28 17:05–17:15，Issue #11 / Draft PR #12。用户亲自要求继续，允许电脑屏幕测试；本轮起实际五小时额度已用24%。本条只验Release开发夹具，不替代普通玩家流程或展会终验。

## 版本、输入和身份

源码干净`67a296b`，功能修复为`11d0be4`。12时段启动的Release构建已正常完成，20条既有警告、0错误、31个有效shader；恢复时无游戏/构建残留，没有重复构建。实际运行的`AuraEngine.dll` SHA256为`1476B32D189F1D4FB72C09963ED0C4B8A296D95F92A6554F69D884A2A2CFA158`。

从已停止Debug会话`20261028-035628-801bda5be37c4072b1683672b7d06e5d/runtime/Profiles`完整复制27文件到忽略QA目录，使用现有`snapshot-resume-v1`协议恢复，不创建新节点初态。普通`qa13-normal-player-20261028`没有作为输入。

实际会话`289b3fed7ae84311b046abf7adb8c761`、PID29980，SaveId仍`580530fa26a744acaf64730d5cea9192`，位置(33.249977,-0.375)、HP100、木3。诊断实际报告`Release / developer / isFixture=true`、观察暂停关闭，手持原木槽0、首库存铜翼实例尾部`packed:4`；[运行状态](evidence/20261028/placement-release/release-running-state.json)。Release构建与开发运行模式是两个独立维度。

## 实际操作与判据

| 条件 | 点击与结果 | 证据 |
| --- | --- | --- |
| Release、1280×720 | 先真实拆回同一木箱`dawn.chest/5`；点击说明板(435,416)，仍Placement、5装置、箱1 | [画面](evidence/20261028/placement-release/panel-blocked-release1280.png)、[状态](evidence/20261028/placement-release/panel-blocked-release1280-state.json) |
| 同一1280档正常地面 | 点击(309,264)真实放(30,-1)，6装置、箱0，设备页打开 | [画面](evidence/20261028/placement-release/valid-placement-release1280.png)、[状态](evidence/20261028/placement-release/valid-placement-release1280-state.json) |
| Release、1920×1080 | 拆回后从暂停页真实切1920；最初板下超距，不能据此证明消费输入。滚轮调近镜头后，同板坐标(650,598)的世界(33,3)为绿色可放预览；点击仍Placement、5装置、箱1 | [绿色预览且未放](evidence/20261028/placement-release/panel-valid-ground-blocked-release1920-zoom.png)、[状态](evidence/20261028/placement-release/panel-valid-ground-blocked-release1920-zoom-state.json) |
| 同一1920档正常地面 | 点击(480,380)成功放(30,-1)，6装置、箱0，同一装备实例，世界ID为`dawn.placed.2` | [画面](evidence/20261028/placement-release/valid-placement-release1920.png)、[状态](evidence/20261028/placement-release/valid-placement-release1920-state.json) |

坐标均为该次sky捕获的窗口相对坐标，不能跨尺寸复用。通过暂停页截图按钮另取得[游戏原生PNG](evidence/20261028/placement-release/native1920.png)，PNG头实际1920×1080；sky桌面缩放图不是原生像素证据。该PNG仍为带开发标记的WIP测试图，不作宣传图。

## 失败、退出和保护

首次人工准备的`--dev-session`多了一层`session`，程序准确拒绝缺少`runtime/Content`，[原始错误](evidence/20261028/placement-release/attempt1-stderr.log)。只纠正启动参数，没有改程序来绕过目录校验。首次进程未形成运行会话，不算成功启动。

17:14原生X关闭，末状态[exited](evidence/20261028/placement-release/exited-state.json)、日志`session.exited`、stderr空。该次启动未持有跨调用Process句柄保存实际ExitCode，因此只记录正常关闭及状态，不补写“实测ExitCode=0”。结束时无游戏或构建进程。

临时清理命令把JSON反序列化的DateTime与格式化字符串比较，第一次没有停止守护；不能把执行完命令当作清理成功。随后复用现有UTC ticks身份核验函数：首守护已自然到期，第二守护明确返回`stopped`。[最终清理回执](evidence/20261028/placement-release/cleanup.json)记录修正过程；两者均无残留。源27文件再算SHA256零差异。未请求关机、未改风扇/电源/启动项。

预检独显40°C、可用RAM约3.88GiB、C盘约14GiB，limited-coverage；CPU/Intel核显/SSD温度未知。此数据不保证整机或后续运行安全。将进一步补守护在任务全退出时自行结束的生命周期行为，避免反复手写清理；其验证另记，不能倒填本次守护版本。

## 边界

本次支持Q24的Release双尺寸输入修复，以及Q22的Release开发模式实际身份；没有新玩法代码。普通normal模式没有启动development协议，不会产生该Inspector快照，不能把此处developer字段倒填为普通GUI已测。默认Release普通完整路线、复杂拖动、其他DPI/GPU、无SDK异机、声音实听、实体键盘和人工Review仍待。其他UI说明区域是否穿透亦未据此全验。
