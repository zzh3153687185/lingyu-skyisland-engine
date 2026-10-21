# 晨岛工作台节点与完整资料恢复实测

2026-10-21，隔离Dawn树；Issue #9/#11，Draft PR #10/#12。先使用Debug工作台，后使用新构建Release工作台；游戏均是工作台默认Debug产物，无QA自动暂停环境变量。开发节点始终`RunKind=developer`，不是普通路线通过的证据。

## 八节点GUI

工作台实际选择晨岛版本、构建并启动，然后通过下拉选择和“进入所选测试节点”在同一进程切换全部8个入口。会话`20261021-042224-5fc04c882b564d97b2a5cb4a6eaf72d1`，原PID35880，正常保存停止退出0。

| 节点 | 实际核对 |
| --- | --- |
| dawn.new_game | (-18,-12)，空包、开场对白、WorldScene |
| dawn.first_ingot | (0,0)，书/工具、木石矿、木燃料炉；回执complete |
| dawn.automation | (10,-2)，4设备、0预接链接；回执complete |
| dawn.flight_ready | (27,0)，电池/翼/铜刃、120电；回执complete |
| dawn.guardian | (60,0)，100HP，守卫(67,0)/180HP/未死；回执complete |
| dawn.talisman | (-23,-12)，钥匙/古代科技及实际侧门；回执complete |
| dawn.crossing | (18,-18)，真实开发初态一护符；回执complete |
| dawn.ending | (150,0)，无护符，章节完成页，5科技/9目标/5设备；回执complete |

切换工作台导致游戏失焦进入既有暂停；继续可回到原覆盖页，包括ending，不会将结尾页丢失。实时世界/物品/电量/回执同时由本地state核对。自动化工具UIA曾返回旧starting文本，而实际截图和磁盘均持续更新；这是本次工具观察限制，不能写为产品卡住或timer修复。

## 副本不是初态重置

在ending页实际点击“Demo回顾·返回晨岛”，角色变为(0,0)，产线继续推进约97游戏秒。正常停止后捕获`qa_dawn_home_20261021`，SaveId`3345741d7fbb45b8b18249aa7f4ced7b`。含178个Profiles文件，其中173个世界文件。不是手动编辑的JSON初态。

新Release工作台中选择该副本，故意保留启动节点`dawn.new_game`，实际点击构建并启动两次：

- 第一次：`20261021-052917-006f63ee2e8c44669e33f21c7a3e5d15`，PID37436。
- 第二次：`20261021-053359-8f91ee8ac9de450db1cf763836eec2f5`，初态检查完成后另用于遗迹美术检查。

两次实际均在家园(0,0)，100HP，SaveId一致，`checkpointId=dawn.ending`、`ChapterComplete/TalismanConsumed=true`，书/钥保留、护符已无；并非(-18,-12)空包新游戏，也非(150,0)重建ending初态。resume标记消费后未残留重置。实际游戏推进会使会话时间/设备/SessionId等变化，不宣称全部会话文件永久与副本字节相同。

源副本的178文件逐项SHA-256在两次运行后仍全部一致（0变化）。哈希底稿`artifacts/dawn/qa-home-snapshot-before-20261021.json`。所有操作发生在`.dev-studio`，正常玩家已完成档不作测试输入、不被覆盖。

## 新读写组件

八节点旧会话有实际`state.write AccessDenied`历史记录。新原子Replace/共享读取修正后，以上两次恢复与前台后台切换暂未出现该错误；这不是长期压力已通过。Debug/Release各0错误20既有警告、31shader核验、各203 CI分类成功，包括4个真正并发文件检查。详细`QA_STUDIO_SHARED_IO_20261021.md`。

## 仍待

默认Release完整游玩、清洁clone/独立包/无SDK机器、另一GPU/DPI、坏档GUI、磁盘满/长期压力、人工Review。当前工作台是Release，游戏仍是其默认Debug构建，不能混称Release游戏全流程。
