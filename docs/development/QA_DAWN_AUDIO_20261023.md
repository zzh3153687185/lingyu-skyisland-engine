# 晨岛声音候选 · 2026-10-23

本项对应 Demo Issue #11 的展示反馈与音效候选。仅影响 `Dawn` 表现层；不改变伤害、采集、生产、科技、飞行、电量、掉落或存档规则。用户已批准 Demo 候选自主设计与实现。本轮桌面是否空闲尚未确认，全部工作为后台编译和无声算法检查，没有运行游戏、播放音频或修改系统声音设置。

## 来源与设计

音色由本项目代码原创程序合成，没有下载录音、商业素材、调用付费 API 或添加包依赖。主题是轻柔玉磬、木击和空气声；使用既有 C# 与 MonoGame `SoundEffect` 的非压缩 16-bit PCM 构造方法。参考的是本机固定版本 `MonoGame.Framework.DesktopGL/3.8.4.1` 的 XML 文档，实际编译验证了接口。

这是一组可替换的展示音效候选，不等同于经过试听的最终配乐。主音色有意保持同一组柔和泛音，不使用突然的高强度警报或持续生产提示。

| 事件枚举 | 候选反馈 | 触发依据 |
| --- | --- | --- |
| Harvest | 木击与短玉音 | 实际采集交易成功并扣减节点后，一次采集一次 |
| Attack | 轻空气挥击 | 真正通过攻击冷却开始一次攻击，不按帧、不按绘制触发 |
| Hit | 低沉短击 | 玩家实际扣血，不能在无敌拒绝时触发 |
| EnemyDefeated | 简短上行玉音 | 敌人由存活转为击败，不能每帧读取 `Defeated` 重播 |
| Craft | 木击与双玉音 | 手工制作成功 |
| Research | 较完整上行玉音 | 新科技研究交易成功 |
| Device | 短木铜提示 | 附近8格内装置的实际生产批次增加；仅在变化后触发，受0.35秒声音冷却及并发上限限制，不按绘制帧循环 |
| Death | 轻柔下行音 | 单次实际死亡处理，不在死亡面板绘制时反复触发 |
| FlightTakeoff / FlightLand | 上升空气音 / 落地短玉音 | 起飞预留成功 / 真正落地 |
| Portal | 延展和声与空气音 | 已真实提交跨界后的视觉转场开始 |
| Interact / Error | 轻玉音 / 低双音 | 其他实际交互成功 / 已拒绝的操作提示 |

## 代码及生命周期

- `AuraEngine/Demo/Dawn/Runtime/DawnAudioSynthesis.cs`：纯 PCM 合成与公开事件枚举，不触碰硬件。22050 Hz，单声道，little-endian signed 16-bit；短音 0.22–1.55 秒，循环底音 8 秒。
- `AuraEngine/Demo/Dawn/Runtime/DawnAudio.cs`：一个 Session 一个所有者，懒初始化；最多 4 个短音实例和 1 个循环底音，停止实例及时释放，Session 销毁时全部释放。死亡和门户可替换当前短音，普通事件满员直接略过。
- `AuraEngine.Test/DawnAudioSynthesisTests.cs`：4 项无硬件测试，检查全部事件的真实 PCM、循环接缝和保守混音峰值。

构造 `new DawnAudio()` 本身不初始化音频。根任务接线时应在游戏线程：

1. Session 初始化创建所有者，销毁事件调用 `Dispose()`。
2. 每帧早处调用 `Update(seconds)`，包括转场提前返回的帧。失焦或显式暂停先 `Pause()`，恢复调用 `Resume()`。制作、背包等暂停模拟的面板仍应允许操作音，不宜把所有模拟暂停都等同于音频暂停。
3. 仅在上表的实际事件后调用 `Play(DawnAudioCue.XXX)`；调用返回 `false` 表示静音、暂停、硬件不可用、冷却或容量限制，不影响实际交易结果。
4. `Volume` 为本地 0–1 总增益；`Muted` 控制本地静音，可用于 Demo 设置。它们没有增加存档字段。音效/底音额外遵守现有 `GlobalSettings` 的主音量与 SFX/环境音量，绝不改共享的 `SoundEffect.MasterVolume`。
5. 世界原本有 `AmbientMusicPlayer`，根任务须确认 Dawn 不会同时运行它与候选底音；仅针对 Dawn 处理，其他原引擎音乐不在本项范围。

实际接线文件由根任务拥有，本子任务没有修改 `DawnSession*.cs`、UI、resx 或共享音乐模块。建议接线位置：`DawnSession.cs` 的 Initialize/Destroy/Update/Gather/Result；`DawnSession.Combat.cs` 的 AttackAt/Damage/Die；`DawnSession.Actions.cs` 的 StartFlight/UpdateFlight；`DawnSession.Presentation.cs` 的 BeginPortalPresentation；制作和科技按钮的成功回调。任何音频失败不得修改对应玩法结果。

## 防爆音、重复和失败边界

每个短音都有 12 ms 起始包络、45 ms 结束包络；延迟音符自身另有 9 ms 起始包络，首尾样本为零。音频只衰减超限峰值，不将安静素材一律抬满。单素材峰值不超过 0.5，效果实例最高 gain=0.22，底音 gain=0.12；4 个最坏同相短音加底音的上界小于 0.60，留有后续混音余量。此上界只覆盖 Dawn 自有音轨，不能替外部同时播放的轨道背书。

底音用恰好整周期的泛音构造，接缝不增加异常样本跳变；首次起播通过实例音量进行 0.8 秒淡入，不在每次循环中插入静音。暂停和停止最终仍受真实声卡驱动影响，必须另行试听是否存在点击噪声。

每类事件有 0.10–0.45 秒声音冷却，不改变玩法冷却。全局声道不足时，底音每 0.5 秒最多重试一次，短音按本事件声音冷却限制重试；诊断限一次。已知 `NoAudioHardwareException` 会关闭该 Session 的候选音频并记录 `dawn.audio.unavailable`、Trace 警告和 `FailureReason`，不会每帧报错；`InstancePlayLimitException` 记录一次 `dawn.audio.voice_limit`。其他编程或资源异常清理后继续抛出，没有空 catch 或静默伪造成功。设备恢复后需重建 Session，不自动无限重试。

## 本轮实际验证

命令使用本机已存在的固定 `dotnet-mgcb/3.8.4` 路径，与仓库构建脚本一致；没有升级工具或新加依赖。

```powershell
dotnet test AuraEngine.Test/AuraEngine.Test.csproj --no-restore -c Debug `
  --filter FullyQualifiedName~DawnAudioSynthesisTests `
  -p:AutoRestoreMGCBTool=false "-p:MGCBCommand=<已存在的3.8.4包内mgcb.dll>"
```

最终限定检查 **4/4 通过，0 错误**。本轮引擎重新编译显示 6 条既有模块警告，音频新文件无警告；较早的测试项目重编另显示其原有 12 条警告。这里没有声称全解决方案或 Release 已重新通过。

- 所有 13 个音效：合法 PCM 长度、非静音、首尾零样本、peak≤0.5001、相邻样本步进<0.16。
- 8 秒底音：低 DC 偏移、最大相邻步进<0.08、首尾循环接缝不大于内部最大步进、peak≤0.5001。
- 全部素材按最大 4 短音+1底音的最坏同相叠加，保守峰值<0.60。
- 确定性合成复现，以及未知事件显式拒绝。

证据：`artifacts/dawn/qa-audio-synthesis-20261023.log`、`artifacts/dawn/audio-tests-20261023/dawn-audio-synthesis-20261023.trx`。这两个目录为本地忽略的 QA 产物。

首次裸 `dotnet test --no-restore` 仍触发仓库已有 MGCB 自动工具恢复，再因裸 `dotnet mgcb` 解析路径退出 1；改用仓库既有脚本的固定工具 DLL 方式后编译继续。第一次编译还发现本机 MSTest 不支持 `Assert.ThrowsExactly`，已改为项目支持的 `Assert.ThrowsException`，最终上述 4 项通过。没有为了绕过问题更改工具清单或工程文件。

## 待验证，不得宣传为已通过

- 根任务实际接线后的 Debug/Release 构建、既有 CI 分类及源代码审阅。
- 真实设备试听：所有声音是否舒适、没有过亮高频、音色统一；循环边界/暂停/恢复/静音是否听到杂音。
- 真实场景逐项触发，验证一次实际事件一次声、操作失败不播成功声、长时间采集/战斗/设备面板不叠加到刺耳。
- 暂停/失焦/再聚焦、退出/换节点多次，声音停止和 native 资源释放，无原背景音乐叠加。
- 现有全局 0/25/50/75/100% 设置及 Demo 静音控件实际有效；声卡不可用及播放源上限的真实后端行为。
- 打包后的原生依赖、另一台设备、无 SDK 环境。程序合成不需要额外媒体文件，但不能据此宣称上述机器已经验证。

目前仅可标记为“无声算法检查通过、待接线和试听的音效候选”，不能以数字峰值合格替代主观音质或展会验收。

## 根任务整合补记

根任务已在 `DawnSession.Audio.cs` 实现 Session 音频所有者、暂停处理及逐设备生产批次观察；读档时记录既有批次而不补播历史生产。采集、攻击开始、实际扣血、敌人击败、死亡、手工制作、研究、起降和跨界已接线。普通成功/失败操作使用 Interact/Error，结束页复用上行玉音；声音不参与事务结果或模拟推进。暂停页新增“静音本次旅程／恢复本次旅程声音”，仅本 Session 生效，不写新存档字段。运行查看器新增 initialized/available/paused/muted/failureReason；未初始化时 available 不能证明硬件可用。

`AmbientMusicPlayer.Update` 仅在世界 DemoId 为 dawn 时跳过原曲，避免与独立底音重叠；其他世界保持原逻辑。源码审查指出 QA 观察暂停在同帧真实输入恢复时可能仍保持音频暂停，根任务已在清除 `_qaPaused` 后立即恢复音频，不改变输入或模拟的处理。此项为静态顺序检查及修正，未做实际声音复现。

整合后 Debug/Release 各构建0错误、20条既有警告，CI筛选各207/207通过（包括4项新增PCM检查）。最后观察暂停顺序修正后，两种配置再编译各0错误、6条既有引擎警告（其他项目为增量复用），各207/207再次通过；最终记录为 `qa-audio-final-debug/release-build/tests-20261023.log`。没有 GUI 或真实声卡试听：音色舒适性、静音按钮布局、失焦/循环/切节点资源释放、生产提示频率及新包运行仍待，不将接线与编译通过当作展示终验。

无硬件退化仅限 DawnAudio 模块，原引擎 SharedAssets 仍会加载共享 SoundEffect；本次没有证明整个引擎可在完全无音频设备下启动。
