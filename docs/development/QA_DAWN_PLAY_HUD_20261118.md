# 晨岛游玩主画面 HUD 验收记录

本轮由 Cursor 默认模型实现，不是另一套模型的独立跑分。方案见 `DESIGN_DAWN_PLAY_HUD_20261118.md`。没有参考 `cursor/dawn-studio-ui-polish-8766` 或 PR #67，也没有用网页原型或绘制图冒充游戏画面。

## 基线

选用 `codex/studio-preview-status-20261116`，提交 `5957c6b3b546391b761d03d65196d2170d19ea32`（2026-11-16 02:24 +0800，Cover failure status replacement）。本地与 `origin/codex/studio-preview-status-20261116` 一致。

没有并入其他分支。核对结果：

- `origin/main` 是 `29f15d2`（2026-02-04，chore: build up csv helper），是这条线的祖先，不是更新的游戏集成，未使用。
- `origin/codex/dawn-collector-confirm-1116`（`9c80a27`）、`origin/codex/dawn-overhead-cloud-art-candidate-20261116`（`1d5b700`）、`origin/codex/qa-window-evidence-1116`（`e0516e9`）与 `5957c6b` 互不包含。它们是分叉试验，不是这条集成链的后继。

## 布局变化

游玩 HUD 从「左上两张状态卡 + 顶部横排按钮 + 右上任务卡 + 底行挤在一起的快捷栏」改成两块：

- 底坞 y=642、高 78：生命（主）、储能与装置池（次）、8 格快捷栏、浆果 Q / 药膏 R、任务或短暂反馈。
- 右上架 x=848：互动、背包、制作、暂停、书册、地图、物流、操作 F1。左上只留「晨岛」和一行开发检查点文字。

血量 60 以上玉色，30 以上至 60 琥珀，30 及以下红色并写「危急」，血槽变短，外框呼吸。快捷格分键号、图标、名称、数量；选中是亮底加玉框，空槽只有键号和四角。数量为 0 或飞行中，食用格变暗且点击不触发。暂停、背包打开时不登记这些点击，关闭后按当前浮层重建，不保留旧命中区。

键位未改。Q/R 仍走原来的 `Eat`。鼠标点空的食用格不再弹出材料不足，因为该格已标成不可用；这是相对旧按钮的唯一输入差异。标题、世界选择、工作台、数值、存档和世界生成未改。背包浮层本身未改，底坞留在浮层下沿之外。

## 构建与测试

环境：Linux，.NET SDK 10.0.404。内容管线未跑通，下面的编译使用 `-p:EnableMGCBItems=false`，因此没有生成着色器和 xnb，不能据此声称游戏可启动。

- `DawnHudLayoutTests`：9/9 通过。覆盖中心留白、底坞与飞行/放置矩形不相交、八格与右上架互不重叠、血量三档和填充宽度、空储能、食用可用条件、暂停/背包不接收 HUD 点击、1280×720 与 1920×1080 的等比缩放（1 与 1.5）。
- `AuraEngine.Test` 全量：428 项，通过 418，失败 5，跳过 5。失败与本次 HUD 无关：
  - `ChunkGenerating.WorldCreate`、`TestRenderManager.TestRenderProductionPool`：找不到 MonoGame 自带的 `SDL2.so`。
  - `SlotTest.Test`：图形设备不在 UI 线程。
  - `DawnPackageBoundaryTests` 两项：机器上没有 PowerShell 7。未改打包脚本。
- 跳过的 5 项是原有的 Windows 锁文件 / 管道测试。

没有 Windows CI 结果。PR 打开后由原有 Windows 构建异步编译内容，本轮不等待队列。

## 实机截图：未取得

修改前尝试按原版启动开发检查点并抓渲染目标 PNG，没有进入可画帧。

1. 安装 .NET 10 SDK 后，`dotnet build AuraEngine.DesktopGL` 在 MGCB 编译 `eff_col_transform.fx` 失败。MonoGame 3.8.4 的效果编译器在 Linux 上要求 Wine 前缀、`d3dcompiler_47`、Wine 内的 .NET 8，以及 `MGFXC_WINE_PATH`。
2. 已安装 Wine 9.0，建了 64 位前缀，`d3dcompiler_47.dll` 已在 `system32`。Windows .NET SDK 8.0.417 解压到该前缀后，`wine dotnet --version` 报 `System.Runtime.dll` Module not found（文件在磁盘上存在）。到此停止，不再继续 Wine / 跨平台环境排查。

因此没有修改前原版 PNG，没有修改后实机 PNG，也没有前后对比图。不使用绘制、Pillow 或网页图代替。低血量、空槽、选中切换、暂停/背包点击的画面没有实机验证；上述状态只由单元测试锁定规则，不能写成已经在游戏窗口里看过。

## 本地复核（Windows，内容管线可用时）

1. 从本分支构建 `AuraEngine.DesktopGL`。
2. 按 `docs/development/RUNTIME_PROTOCOL.md` 准备新的 `--dev-session`，`--dev-node dawn.automation`。该检查点 HP 100、储能为 0、快捷栏 7 格有数量、第 8 格为空，适合看空槽和次级资源。
3. 出生点站定，F12 存 1280×720 渲染目标。再在暂停里切到 1920×1080 后另存一张。
4. 按 8 选中空槽，按 1 回到有物品的格子。若要看低血量，需真实受伤或另备标明的存档，不能把满血图说成低血。
5. 打开再关闭背包（I）和暂停，确认快捷栏点击没有留在浮层关闭之后。
