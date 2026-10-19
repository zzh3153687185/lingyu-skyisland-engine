# 加载与发布可靠性记录（2026-10-20）

范围为资源加载、初始化错误传播及 Windows x64 发布；不代表展示级玩法、场景或美术验收。

## 已修复

- 删除运行时全局 mgfxc 探测和自动安装路径；匹配缓存优先，无缓存仅接受显式 AURA_MGFXC_DLL 且程序集版本为 3.8.4 的开发编译器。
- 每个 FX 缓存校验编译器／OpenGL profile、源文件名、着色器源码与 include 指纹及字节码 SHA-256。失败保留源文件、缓存位置和原始异常。
- 必需资源缺失不再仅警告后继续；SharedAssets 的 ContentManager 根目录在 finally 中复原，含失败路径。
- initializer 反射异常保留原始内部异常并中止依赖链；未解析的依赖也明确失败。普通玩家 LoadingScene 同样主动观察后台初始化任务故障，避免后续空引用掩盖首个错误。
- 移除用于演示加载动画的每容器 500ms 人工等待。缺失启动音乐同样进入可定位失败。
- 程序集扫描先用 PE 元数据区分原生库与托管库，正常的 SDL2、OpenAL、运行时原生 DLL 不再产生误报。实际损坏或无法加载的引擎／Mod DLL 保留完整路径和原始异常并停止初始化。

## 构建与静态包检查

首次完整 Debug 构建通过，新增 5 项加载可靠性 CI 测试与当前其余用例合计 106/106 通过。测试包括匹配缓存、源与 include 改动、错误编译器／篡改字节码／损坏元数据、资源失败根目录复原和初始化原始异常。

随后修正 nullable 提示并加入缓存源文件名身份校验；Release publish 已包含这两项。最终集成 Debug 构建 0 错误、20 个其他既有／并行模块警告，本轮加载及测试文件无编译警告；最终 CI 108/108 通过，包含新增域层接口与本轮加载回归。日志为 `%TEMP%/dawn-chain-final-build.log`、`dawn-chain-final-tests.log`。

命令：`scripts/package-dawn.ps1 -Version dawn-packaging-smoke-20261020`。

首轮产物：`artifacts/dawn/dawn-packaging-smoke-20261020-win-x64`，约 152.3 MiB。来源包含正在开发的未提交改动；Root 同期仍在完善 UI 与资源，因此本轮为启动诊断包，不能作为最终交付版本。

静态检查实际从发布包加载 AuraEngine 程序集，调用同一缓存校验器，31 / 31 FX 缓存通过，0 个无效。包内包含 coreclr.dll、hostpolicy.dll、SDL2.dll，runtimeconfig 使用 includedFrameworks 的 Microsoft.NETCore.App 10.0.9；自包含发布配置无需目标机器 SDK。Profiles 仅包含 ConfigurationTables/table_item.csv，没有开发存档。

打包日志保留于本机 `%TEMP%/dawn-package.log`；首轮 Debug 与 CI 日志为 `%TEMP%/dawn-loading-build.log`、`dawn-loading-tests.log`。新增打包入口拒绝覆盖旧输出目录，生成 package-info.json 及启动说明。

普通构建与打包现已复用 `scripts/compile-shaders.ps1`。Debug 游戏构建成功（0 错误、6 个并行模块警告），在运行前生成 31 个缓存；立即再次调用共用脚本，31 个全部命中、0 个重新编译。随后从该 Debug 输出加载实际 AuraEngine 程序集调用运行时校验器，31/31 缓存有效，指纹与脚本一致。记录位于 `%TEMP%/dawn-shader-prebuild.log`。共用脚本接入后的最终发布包须随源码冻结重新生成，未覆盖首轮运行诊断包。

原生 DLL 分类修复后，再次完整 Debug 构建通过（0 错误、20 个其他模块警告），缓存 31 个全部命中。新增实际 MonoGame SDL2 原生库跳过／托管 AuraEngine 库正常返回，以及损坏 DLL 保留路径和 BadImageFormatException 的 2 项回归；最终 CI 110/110 通过。日志为 `%TEMP%/dawn-loader-final-build.log` 与 `dawn-loader-final-tests.log`。

## 仍需真实运行验证

Root 已从首轮包清除 AURA_MGFXC_DLL 实际启动，31 个预编译着色器和初始化通过并到达 DawnTitle。随后命中 UI 把已编译 XNB 资源当原始 PNG 读取的问题；Root 已在自己的 UI 文件修复，尚需重新打包复测。此结果验证无需显式编译器即可完成着色器加载，不代表已在卸载 SDK 的独立机器验证。

最终包需要在源码与素材冻结后重新生成，再在独立解压目录完成完整游戏流程、重开存档、分辨率、声音及结束反馈 QA。当前没有把首轮 smoke 包标成最终版，没有上传或公开发布。
