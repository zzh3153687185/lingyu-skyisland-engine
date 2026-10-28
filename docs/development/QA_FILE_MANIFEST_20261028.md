# 只读文件清单门禁

2026-10-28，Issue #9 / Draft PR #10的INFRA / RESEARCH候选。本轮曾在Studio工作目录读取Dawn相对路径，读取失败后临时命令仍打印“文件0、差异0”；该输出已作废。随后以正确绝对路径核真实29文件通过。不能把空循环或命令退出0当成资料受保护的证据。

新增`scripts/qa/Test-FileManifest.ps1`，不写文件、不复制/修复资料、不调用游戏或网络。要求绝对Root/ManifestPath和独立预期文件数，清单必须是非空数组；行包含`Relative`和64位十六进制`SHA256`。拒绝重复/越界/绝对行路径、无效SHA、drive root、junction与子reparse point；实际多出、缺少、隐藏或哈希变化均失败。最多打印32项差异并给总数，不把截断当全部。

```powershell
pwsh -NoProfile -File scripts/qa/Test-FileManifest.ps1 `
  -Root C:\AuraEngineDawn\artifacts\dawn\qa13-normal-player-20261028\Profiles `
  -ManifestPath C:\AuraEngineStudio\docs\development\evidence\20261028\file-manifest\qa13-source-manifest.json `
  -ExpectedFileCount 29
```

结果包含实际路径、时点、预期/清单/实际数、Passed及差异。成功显式exit0，差异exit1，参数/读取错误非零；调用者还要检查Passed=true。不要绕过错误继续造“零差异”。格式不兼容其他字段名的清单时应明确转换副本或另写适配，不悄悄猜字段。

## 验证

本机`pwsh -NoProfile -File scripts/qa/Test-FileManifest.Tests.ps1`：16项断言通过，全部写操作只在`.dev-studio/qa/manifest-<GUID>`测试自有目录，真实source不写。覆盖准确复制/只读、改字节/缺文件/额外隐藏文件、空清单/重复/越界/绝对行路径/相对Root/错误预期数/不存在或空实际目录、单文件数组、坏SHA、成功清除前次失败状态。CI另增加此入口，远端结果另核。

真实只读复核结果：

| 对象 | 预期=清单=实际 | 差异 | 证据 |
| --- | ---: | ---: | --- |
| QA13普通源Profiles | 29 | 0 | [结果](evidence/20261028/file-manifest/qa13-source.json) |
| QA14最新普通源Profiles | 29 | 0 | [结果](evidence/20261028/file-manifest/qa14-source.json) |
| Release开发恢复测试源Profiles | 27 | 0 | [结果](evidence/20261028/file-manifest/geometry-source.json) |
| QA14解压清洁载荷 | 411 | 0 | [结果](evidence/20261028/file-manifest/qa14-extracted.json) |
| 故意选择存在但空的错误目录 | 预期2、实际0 | 2，失败exit1 | [反例](evidence/20261028/file-manifest/empty-root-rejected.json) |

这只证明所选清单与该时点文件集合一致，不验证清单来源合法、Git版本、游戏功能或存档语义，也不是签名认证或原子快照。必须先停止写入者，来源与预期数另有依据；检查后又修改文件仍需重查。上述四份输入清单已随本QA共享（同目录*-manifest.json）；来源目录/包仍需由操作者提供，不随代码仓自动生成相同游玩存档。人工Review及跨机复现仍待。
