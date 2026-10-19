# 《晨岛》Windows 试玩包

解压整个文件夹后双击 `Start-Dawn.cmd`。保持文件目录完整。程序自带 .NET Windows x64 运行时及预编译着色器，无需安装 .NET SDK、MonoGame 工具或全局 mgfxc；运行时不下载工具。显卡需支持游戏使用的 OpenGL 功能。

启动器进入晨岛玩家模式，将输出写入 `Logs/latest.stdout.log` 和 `Logs/latest.stderr.log`。启动失败时保留完整错误，包括资源文件、初始化方法和内部异常链。不要仅截取最后一行空引用错误。

玩家进度在当前包目录的 `Profiles` 下。新发布包只包含必要配置表，不携带开发者存档、开发命令或测试会话。请在普通可写目录运行；不要直接在压缩包内启动。

`package-info.json` 记录版本、来源提交、是否包含未提交修改、编译器和资源指纹。构建成功只证明构建及静态检查通过；发布前仍需新游戏到结尾、存读档、多分辨率和解压后运行 QA。

开发者使用 .NET 10 SDK 和 PowerShell 7.2 或以上，在英文路径工作树执行：

```powershell
.\scripts\package-dawn.ps1 -Version dawn-preview-01
```

产物写入全新 `artifacts/dawn/<版本>-win-x64/`；已有目录拒绝覆盖。打包期间可恢复已声明的构建依赖；运行产物无须构建工具。每个 `.fx` 都由项目固定的 3.8.4 编译器预编译，运行先验证源码指纹和字节码 SHA-256。资源或缓存被改变时会明确失败；开发者可通过工作台显式提供固定编译器重新构建缓存，程序不会使用不明全局工具。

普通 `scripts/verify-build.ps1` 与发布共用 `scripts/compile-shaders.ps1`，在游戏启动前准备缓存；源码、include 和编译器身份均匹配时不重复编译。工作台的新会话直接使用构建输出中的缓存，减少进入场景前的等待。
