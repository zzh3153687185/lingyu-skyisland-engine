# 这轮交付与下一步验收

2026-10-29更新：主策指出地图建筑偏立面、背景地平线与俯视不协调后，已整改主要设备/工棚/洞口、地面阵/泉/起飞台、脚下云海及岩缘；新画面等待主策观感验收。入口见[美术及QA16包复核](QA_DAWN_ART_20261029.md)、[白天工棚原生图](evidence/20261029/perspective/roof-v3-day-native-1920.png)、[产线原生图](evidence/20261029/perspective/final-production-native-1920.png)、[古阵原生图](evidence/20261029/perspective/portal-native-1920.png)。最新干净新玩家包是 `artifacts/dawn/dawn-qa16-art-20261029.zip`，源码8d6d3e5，已本机普通继续/退出0；下方旧QA14接力包保留作旧版本材料，未替换成新美术接力包。普通完整路线和展示终验仍未完成。

当前已经有可运行、经过多项实测的开发工作台和《晨岛》候选。**普通Release守卫至结局尚未通过，展会展示版仍未完成。** 本轮主要补恢复、输入核实和可接力的证据；正式主线保留人工Review。

## 可以直接使用的入口

| 用途 | 本机入口 | 如何使用 |
| --- | --- | --- |
| 可视化开发、切节点、保存快速重启和看数据 | `C:\AuraEngineStudio\artifacts\studio\qa03-extracted-20261028\Start-DevStudio.cmd` | 将`C:\AuraEngineStudio`文件夹拖到cmd上，或用下方命令；选择晨岛及测试点。开发资料与普通档隔离 |
| 从空普通旅程体验 | `C:\AuraEngineDawn\artifacts\dawn\dawn-qa14-20261028.zip` | 解压新目录，双击`Start-Dawn.cmd`，新游戏；这是清洁自包含候选 |
| 接着现有进度做真实普通QA | `C:\AuraEngineDawn\artifacts\dawn\dawn-qa14-resume-20261028.zip` | 解压新目录，双击`Start-Dawn.cmd`，选择**继续旅程**；先读包内“接力测试说明.md” |

```text
C:\AuraEngineStudio\artifacts\studio\qa03-extracted-20261028\Start-DevStudio.cmd "C:\AuraEngineStudio"
```

QA03工作台包本体与此前已测版本一致；本轮新守护、记录器和清单工具在代码仓。游戏修改通过按资源分类的保存/构建重启和完整资料恢复，不承诺任意代码热替换。查看[开发工作台说明](DEV_STUDIO.md)和[协调仓AI验证与人工交接](https://github.com/zzh3153687185/lingyu-skyisland-team/blob/a6fb49a/团队/正式开发/07_AI实机验证与人工交接.md)。

## 本轮具体补齐了什么

- **放置说明板**：同档、同箱实例在Release 1280/1920均不会误放；正常地面仍可放，[证据](QA_DAWN_RELEASE_PLACEMENT_20261028.md)。
- **坏档处理**：坏主档保留，显式选备份后恢复同旅程并归档损坏字节；两份都坏时拒绝恢复、文件不变，[证据](QA_DAWN_SAVE_RECOVERY_GUI_20261028.md)。
- **锁定取消**：明确取消按钮实际清空目标并停止自动攻击；使用Debug观察断点，普通战斗另验，[证据](QA_DAWN_TARGET_CANCEL_20261028.md)。
- **人工核实工具**：守护随任务自然结束，清单拒绝“0文件零差异”，记录器区分实际图尺寸、输入与刷新，并保留显式失效，[清单](QA_FILE_MANIFEST_20261028.md)、[失效回归](QA_CAPTURE_INVALIDATION_20261028.md)。
- **协作方法**：22个可定位案例继续补证据，新增实机任务卡、交接要求和模板；没有把这些案例当效率提升的统计结论。

## 普通接力包的状态与证明范围

这是普通QA08新档一路接续而来，SaveId `e70bb22c0d2942738f0132eaa6ad77b1`、normal/非fixture。当前旧洞前100HP、90电，第四快捷槽为铜刃；已搭产线、研究乘风并制成翼/电池，4科技、6目标、5设施。此前普通再飞后死亡，守卫仍180HP、钥匙未领；风脊(60,0)有坟包。[本轮普通记录](QA_DAWN_QA14_20261028.md)。

空档包来自干净4eaa9f2，411载荷/31shader；ZIP 72,299,557字节，SHA256 `538E68FB27C229C5D0C8285B6938B58FDC4DF37E511A847164E20941A2A7B9C9`。

接力包为72,328,062字节，SHA256 `21FA4796118B0F517B2AB3F459648C898A9190C7AC9471212FEE02C9A1F1EC8C`，442文件实际解压零差异，源29Profiles保持不变；[核验](evidence/20261028/handoff-resume/handoff-verification.json)、[共享载荷清单](evidence/20261028/handoff-resume/payload-manifest.json)。封包时只做复制/解压核验；随后另复制冒烟目录，实际启动、Continue及X正常退出0，观察到hostfxr/coreclr/clrjit均来自该副本。封包元数据和包内说明保留静态核验时点，后续结果见下方追加，不倒改原始记录。它包含进度，不能当空档发行包，不覆盖现有玩家资料。

## 下一步需要怎样验

让能连续实时操作的执行者从接力包Continue，确认铜刃手持、塔边充满、飞行避风、落地及时应战与按需治疗，再验守卫/钥匙、古代研究、封门护符和跨界结尾。可以用游戏自带暂停，但须记录；不加Debug观察、改档或赠物。保存实际失败及复现，不要求为了“通过”隐藏问题。

声音实听、实体键盘、异机无SDK/DPI/GPU、整体美术/演出/引导体验及人类代码Review仍有缺项；[完整待办](DAWN_QA_BOARD.md)。慢速AI反复错过同一实时段已记录，不继续用重复死亡代替验证进展。下一轮先按最新授权和检查点选择适合AI的局部边界，或由实际QA人员接力。

本轮所有游戏、工作台及构建负载已停止，未安排自动唤醒。代码和证据在隔离候选分支，正式主线没有自动合入；当前成果可供复核，尚不作展会终验完成声明。

## 接力包后续冒烟追加

2026-10-28 18:49起，以新独立qa14-resume-smoke-20261028副本、普通参数启动；限制全局runtime，实际[CLR模块](evidence/20261028/handoff-resume/smoke-runtime-modules.json)来自该包副本。首次捕获失败未输入，按规则一次重新选窗恢复；真正Continue后[画面](evidence/20261028/handoff-resume/smoke-continued-world.png)与[保存身份](evidence/20261028/handoff-resume/smoke-saved-identity.json)均为同SaveId、normal/非fixture、(-18,-12)/100HP/90电/槽3铜刃。没有进入战斗。

[监督器退出](evidence/20261028/handoff-resume/smoke-smoke-exit.json)为实际ExitCode0、非强停、守护自然0；[4条操作记录](evidence/20261028/handoff-resume/smoke-input-timing.jsonl)保留首次捕获失败与关闭刷新未知。原解压版仍442文件[零差异](evidence/20261028/handoff-resume/after-smoke-source.json)。这补上本机启动/继续/关闭冒烟，仍不证明另一台无SDK机器、默认完整路线或展会体验。
