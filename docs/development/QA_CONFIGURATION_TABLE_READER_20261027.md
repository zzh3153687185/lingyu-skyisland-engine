# Profiles 配置表读取修复候选 · 2026-10-27

状态：工程候选，远端构建与新增11例通过。根任务明确批准本次解析与刷新范围；本轮不在本机 restore、build、test 或启动 GUI，实际验证在远端执行。先在Studio任务分支验证，再由根整合Demo候选；正式主线保留人工验收。

## 依据与范围

只读基线 Studio `a170c25`、Dawn `d14cac9`。两树 `ConfigurationTableServices.cs` 与 `table_item.csv` 相同。原入口在 `using StreamReader` 作用域内返回 `CsvReader`，导致返回时底层流已关闭；配置使用竖线，源表实际使用 TAB。原初始化只创建 reader，没有读取数据。

原始表 6383 字节、SHA256 `76E8AF0C05256CC22E4329FFD2A4E484FC552149FACFE23DBA4A314FF7B2D05E`，表头加 77 条记录，每行 15 列；UTF-8 无 BOM、CRLF、1092 个 TAB、0 个竖线、0 个引号，8 个逗号属于字段内容。77/15 是当前数据集回归基准，不是玩法或通用 loader 的行列要求。表中空字段、`[material]`标识及中文配方文本`[材料]*2`等内容保持字符串，不翻译或转换。

允许文件：`AuraEngine.ConfigurationTable/ConfigurationTableServices.cs`、新 `AuraEngine.Test/ConfigurationTableReaderTests.cs`、测试 csproj 中已有 ConfigurationTable 项目的引用与真实源表 fixture 复制、本说明。保留原表字节；不改全局初始化错误处理、不加包依赖、不映射物品系统或补造玩法。

## 接口与格式契约

- 保持 `public static object GetRecordFromTable(string)`，成功仍返回真实 `CsvReader`，且处于第一条记录读取前。调用方必须将返回值转为 `CsvReader` 并使用 `using`/`Dispose`；没有改成已读完的数据集合。
- 返回 reader 拥有底层 `StreamReader`（`leaveOpen:false`）；成功构造后 loader 不提前关闭流，构造失败时 loader 释放已打开的流。
- 文件路径仍相对当前工作目录的 `Profiles/ConfigurationTables`；沿用 UTF-8 与 BOM 自动识别、表头模式，分隔符明确为 TAB。保留字符串、空字段、引号中的 TAB/换行、转义双引号以及字段内逗号/竖线。
- 开启 CsvHelper 行间列数变化检测，恢复默认坏数据处理。通用入口仍是惰性 reader：格式错误在实际读行/访问字段时暴露。既有调用者若自行更改 reader 配置，须自行负责其结果。
- 初始化使用 `using` 读取表头并访问所有记录的所有字段，确保真实扫描并触发惰性字段的格式检查。空表缺表头、列数变化及坏引号不可作为成功初始化；不固定通用表为 15 列，不校验字段业务类型、ID、名字或数值。
- 初始化对 CsvHelper 格式异常附加文件名并保留原异常及上下文；不改变 Studio 全局初始化原有的记录并继续行为，也不改变 Dawn 的失败中止行为。

修复只使此读取入口可被正确使用并让初始化实际检查文件；目前没有把读取结果发布给物品模板。Dawn 玩法继续使用独立的 `Content/Demo/Dawn/Config` 与 `DawnCatalog`，不能据此宣称 Profiles 表的中文名字已在游戏中生效。

## 测试隔离与计划

新增测试直接调用真实入口与初始化函数，不复制解析逻辑。测试项目引用仓库内既有 ConfigurationTable 项目，并从原始 `table_item.csv` 复制 fixture；不新增 NuGet 包。

类标记 `DoNotParallelize`：入口依赖进程当前目录，测试逐项在 GUID 临时目录建立 `Profiles/ConfigurationTables` 后切换 CWD；失败及清理路径恢复原 CWD。临时目录路径在递归清理前核验，不访问、改写或迁移玩家 Profiles。

覆盖计划：

1. 真实表的 77 条、15 列、中文、空字段、字段内逗号和模板字符串；读取发生在入口返回后。
2. 调用方持有与释放 reader 的生命周期；释放后能独占打开文件。Windows 下额外验证 reader 存活时文件仍被只读持有。
3. BOM 有/无、LF/CRLF、带引号 TAB、跨行字段及转义双引号，经同一入口得到原始字符串。
4. 初始化实际读完整表，并在成功和解析失败后释放文件；列数变化、坏引号、空文件及缺文件的结果明确。

## 验证记录

- 本轮静态检查：两份 C# 经本机已有 Roslyn 仅语法解析，无语法错误；测试 csproj XML 可读取，fixture 源路径存在；自有 tracked 差异 `git diff --check` 通过。以上不属于编译或测试执行。
- 原表 SHA256 仍为 `76E8AF0C05256CC22E4329FFD2A4E484FC552149FACFE23DBA4A314FF7B2D05E`，无表内容差异。自有改动仅本说明、reader 源码、新测试文件及测试项目引用/fixture 链接；根任务与其他代理的安全脚本、CI、HOST_SAFETY 文档改动未触碰。
- 新增 7 个测试方法、按 DataRow 展开 11 个 CI 用例，均尚未运行。构造失败释放分支本轮只做代码检查，未通过修改私有配置或新增公共注入 API 强行触发；成功读表、调用方 Dispose 与解析失败释放均已编写真实文件回归等待 CI。
- 本机 C# 构建/测试/GUI：**未执行**。提交、推送和远端 CI 由根任务统一处理；CI 通过之前不能写为测试已通过。
- 资源刷新 A/B 的既有文件复制/副本保留证据仍见 `QA_REFRESH_MATRIX_20261024.md`；本修复尚未做新的 GUI 刷新验收，且未建立 Profiles 表到物品玩法的映射。

首轮远端CI 40357648983（PR head e420f20）在还原阶段以NU1605拒绝：测试项目直接引用MonoGame 3.8.4，新增的既有ConfigurationTable项目引用要求3.8.4.1。引擎及该模块原本已经使用3.8.4.1；后续只将测试项目对齐到这一既有版本，不添加包或压制门禁。此轮安全28/11检查通过，C#测试尚未运行。实际checkout为ab2584ae9967d3fe978313232afb329e86a51827，是PR合并候选，不能与head混记。

第二轮40358556255（PR head92ad40e、checkout030a1d8432774ab6e49c528881a9af6c4f1257a0）构建通过，68项C#中67通过、1失败：测试误将第58号记录的中文模板`[材料]*2`写成了英文期望`[material]*2`。根重新读取原始列并核对原表SHA256不变，仅改错误期望；不修改数据来迎合测试。此轮运行摘要13项及其他10项配置读取用例通过，整体仍待修正后完整复测。

最终复测40359298810成功：PR head25596632dff5ac2094c7d96495fe14e9ee72ed25，实际checkoute0070418d98f5c1c6a730e565fe4fa5b436f882d。远端Release构建通过、68/68（原44+配置11+运行摘要13）；安全28项模拟及11项生命周期另行通过，不合并计数。没有GUI、玩家配置生效或物品映射验收。
