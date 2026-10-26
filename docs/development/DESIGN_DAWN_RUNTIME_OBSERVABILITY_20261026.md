# 晨岛只读运行状态补充 · 2026-10-26

关联已批准的开发工作台任务与Issue #11的Demo QA；仅补充诊断输出，不改玩法、输入、暂停控制、存档或既有字段。

## 实际问题与最小改动

返航边界实测中，飞行状态打开flight_abort确认页后，既有inputMode仍显示Flight；它优先描述飞行，不能单独说明当前面板或世界是否正在推进。Debug观察模式也可能使用normal档，runKind不能证明未使用观察暂停。两种含义混用会使检查记录不准确。

保留inputMode和flight原义，另追加ui对象：

- overlay：当前面板原始ID，空字符串表示没有面板。
- hasFocus：实际GameOnFocus；awaitingInputRelease：焦点恢复后的输入释放等待标志。
- worldTimeFlow：直接读取当前世界TimeFlow，不根据“有无面板”推测。设备、仓储和生产面板本来实时运行，其他面板与失焦等会暂停，不能把所有面板一概当暂停。
- qaObservation.enabled / paused / pauseReason：实际观察模式字段；未处于观察断点时reason为null，避免残留上一条受伤原因造成误读。Release代码仍把该观察开关编译为false。

所有字段均取自既有运行状态，不赋值、不触发恢复或保存、不输出协议令牌。它们只说明采样当时的状态；不是暂停/运行指令。enabled=true的记录必须标明观察节奏，不能当作默认Release连续体验。

## 验证与限制

本改动是匿名只读诊断字段追加，不新增公开控制API或依赖。与本轮放置说明改善一并进行Debug/Release构建与既有CI检查；实际结果在本轮进度记录中填写。窗口自动激活故障尚待恢复，因此新字段的工作台GUI采样与跨焦点实测暂未完成，不能沿用旧版state.json冒充新输出。

本地整合结果：Debug、Release全构建均0错误，CI分类均229/229（原223加放置6例），31有效shader；诊断文件本身无编译警告。日志复用`.dev-studio/qa/placement-feedback-20261026/`。这些检查确认编译整合，未实际运行新诊断输出或验证字段跨焦点变化，不把旧采样当本次通过。
