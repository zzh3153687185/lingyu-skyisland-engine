# Windows 构建与验证

## 前提

- .NET 10 SDK。
- 将仓库 clone 到纯英文路径。当前原版的字体内容管线在中文路径下出现 FreeType 错误；同一提交通过英文路径联接可成功构建。这是已复现的工程限制，不要求所有人创建固定的 `C:\AuraEngineDev` 联接。
- 可访问 NuGet；首次恢复 MonoGame 内容工具会耗时。工具版本来自 `AuraEngine/.config/dotnet-tools.json`，不依赖全局安装的 `mgcb.exe`。

## 构建

在仓库根目录运行：

```powershell
.\scripts\verify-build.ps1 -Configuration Release
```

脚本依次恢复解决方案、恢复清单固定版本的 MGCB，并构建五个工程；任何一步失败都会返回错误。`Debug` 可用作本机调试配置。桌面程序位于 `AuraEngine.DesktopGL/bin/<配置>/net10.0/`，但“构建成功”不等于界面、存档或玩法验收成功。

CI 在 Windows 上运行同一脚本并将构建作为 PR 检查。CI 尚未执行全量 `AuraEngine.Test`：现有测试包含图形初始化、文件写入和性能循环，且至少一处把一维数组按二维读取。先另立测试基线任务，逐项修复和验证，再加入可靠的自动测试门禁。

## 人工检查记录

每次需记录 Git 提交、系统与 SDK、使用的配置、构建结果及警告。涉及界面时，另在目标机器启动构建产物，检查目标分辨率、文本可读性、输入和退出。发布包应从干净 clone 构建，在解压后的目录再次运行；不要直接把 `bin` 目录存在当成发布验收。
