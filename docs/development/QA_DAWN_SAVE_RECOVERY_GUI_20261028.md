# 普通Release坏档拒绝与显式备份恢复

2026-10-28，Issue #11 / Draft PR #12的QA。使用干净4eaa9f2自包含QA14，均为普通normal/非fixture路径，没有开发协议或观察暂停。本次故障只写入新建测试副本；当前普通QA14和原脏树没有被损坏或回写。

## 坏主档、好备份

将已停止QA14的完整29Profiles复制到`artifacts/dawn/qa14-corrupt-recovery-20261028`，保留真实`.bak`，只把该副本主档写成不完整JSON。初始[身份与哈希](evidence/20261028/corrupt-recovery/initial.json)：备份仍SaveId `e70bb22c0d2942738f0132eaa6ad77b1`、normal/false、(-18,-12)/HP100。

1. 实际点击“继续旅程”，最终界面显示“未能读取旅程：原文件已保留”与显式恢复按钮；[画面](evidence/20261028/corrupt-recovery/rejected-main-visible.png)。首次点击未见变化，另一次新观察确认后再次点击才出现错误；原因未知，没有把API返回当作游戏采纳。
2. 在选择恢复前，主档仍原损坏哈希、备份未变、没有生成恢复归档；[校验](evidence/20261028/corrupt-recovery/after-rejection.json)。没有自动用备份替换或开新档。
3. 点击“明确选择：恢复上一份备份”，真实进入[原世界画面](evidence/20261028/corrupt-recovery/recovered-world.png)。同SaveId/模式/位置/HP保持，恢复主档可解析；只生成一份corrupt归档，其SHA256与损坏字节一致；[恢复校验](evidence/20261028/corrupt-recovery/after-recovery.json)。
4. 原生X关闭，[真实ExitCode=0](evidence/20261028/corrupt-recovery/recovery-exit.json)、非监督器强停、守护自然退出0。源29文件[零差异](evidence/20261028/corrupt-recovery/source-after.json)。stderr有此次故意触发的InvalidDataException，属于已捕获的预期拒绝，不记为意外崩溃。

## 主档和备份都损坏

另建`artifacts/dawn/qa14-corrupt-backup-20261028`完整副本，两文件分别写入不同不完整JSON；[初始哈希](evidence/20261028/corrupt-backup/initial.json)。实际先点继续，再点备份，仍留在[错误界面](evidence/20261028/corrupt-backup/backup-rejected.png)，没有进入新游戏。

[检查结果](evidence/20261028/corrupt-backup/after-rejection.json)为两份损坏文件哈希均不变、corrupt归档0；其余27资料文件哈希不变、总文件29不增加，源29文件亦零差异。[退出后校验](evidence/20261028/corrupt-backup/source-after.json)核stderr恰有两次预期InvalidDataException，第二次包含LoadBackup调用栈，证明点击走过备份拒绝路径；不能只看相同错误文字推断代码执行过。X关闭，[ExitCode=0且守护自然结束](evidence/20261028/corrupt-backup/bad-backup-exit.json)。

两例操作均使用记录器一次观察→一次输入立即刷新，原始[恢复JSONL](evidence/20261028/corrupt-recovery/input-timing.jsonl)、[拒绝JSONL](evidence/20261028/corrupt-backup/input-timing.jsonl)保留。关闭后刷新未知，没有重发X，另以真实进程回执确认。两例没有改产品代码；现有领域与磁盘检查之外，补上了真实可达的GUI恢复链。

## 未测

磁盘满、权限拒绝、恢复写入中断、跨版本迁移、备份模式不符的GUI、新游戏显式归档坏档、异机及人工Review仍待。本次没有制造磁盘不足、硬件过热或动普通源。恢复测试副本不是下一普通游玩入口；保持QA14-normal-player作为普通恢复点。
