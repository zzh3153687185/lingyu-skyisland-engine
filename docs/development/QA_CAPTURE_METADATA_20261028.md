# 捕获尺寸记录与真实切窗采样

2026-10-28，Issue #9 / Draft PR #10的INFRA / RESEARCH候选。R20此前发现手填resolution标签在切窗后失效；本次只为记录器补官方sky返回的尺寸元数据，不自动判断玩法、不加速输入、不增加依赖或改变游戏。

`scripts/qa/sky-session-recorder.mjs`采用schemaVersion=2，分别记录输入所依据的`observationCapture`、具体坐标截图`inputFrame`和刷新后的`capture`。仍执行一个输入立即刷新，失败不重发；旧schema1日志不改。尺寸是捕获图边界，不能当原生backbuffer或DPI。缺失保持null，刷新失败不沿用旧尺寸，输入内容、截图ID/URL/像素和其他私密字段不入日志。

## 自动检查

本机`node --test scripts/qa/sky-session-recorder.test.mjs`14/14通过，退出0；原8项保留，新增6项覆盖切窗前后、相关弹窗截图选择、无效/缺尺寸、纯文本观察、刷新失败和元数据大小/隐私边界。Node不启动GUI或.NET、不安装npm包。远端结果另核，不能用原8项结果证明新字段。

## 实际GUI

游戏是干净QA14自包含Release，源码`4eaa9f2`；另开完整开发资料副本，`developer/isFixture=true`、观察暂停关闭，SaveId仍`580530fa26a744acaf64730d5cea9192`。本轮实际从sky返回对象唯一选中包内exe，再由记录器包装每次观察/输入；原普通玩家档未输入。

| 顺序 | 动作 | 观察结束→输入ms | 输入API ms | 刷新ms | 旧输入图→新捕获图 |
| --- | --- | ---: | ---: | ---: | --- |
| 2 | 打开暂停页 | 11419 | 122 | 694 | 856×511→856×511 |
| 3 | 游戏内切1920 | 9381 | 109 | 1631 | 856×511→1283×751 |
| 4 | 游戏内切1280 | 11187 | 119 | 1501 | 1283×751→856×511 |
| 5 | 原生X关闭 | 18255 | 120 | 3044失败 | 856×511→null |

[原始5条JSONL](evidence/20261028/capture-metadata/input-timing.jsonl)包含首条observe和上述4次输入。调用者故意保持“仅声明初始1280”的标签，实际capture仍逐次变化；[大窗口](evidence/20261028/capture-metadata/resized1920.png)和[切回画面](evidence/20261028/capture-metadata/restored1280.png)保留。捕获图尺寸与API显示缩放、窗口边框有关，不以它们证明原生1920；原生PNG证明见Dawn独立放置QA。

关闭刷新失败记录`api-acknowledged / outcome=unknown / capture=null / retrySafe=false`，没有重发X。随后独立监督器持有真实Process句柄，[实际ExitCode=0、非强停](evidence/20261028/capture-metadata/geometry-exit.json)；守护自然退出0。源27Profiles SHA256[零差异](evidence/20261028/capture-metadata/source-after.json)，末状态exited，未留游戏/编译负载。

这4次输入是一次描述性样本，不是人/AI效率对照。观察—输入间隔包含模型、传输、日志和外部等待，不能叫纯推理时间；也不能回填为未采样的普通守卫战延迟。它证明字段能区分旧输入图与新尺寸，不能证明UI元素布局始终有效或自动化已能处理实时战斗。版本、模式仍需其他证据；其他机器/DPI、真实人员复现、效率与误判率改进仍待。
