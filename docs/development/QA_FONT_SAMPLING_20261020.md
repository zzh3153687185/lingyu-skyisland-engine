# Dawn 小字号中文采样修复（2026-10-20）

已查看原生 1280×720 截图 `Screenshots/dawn-20261020-064959-9747.png`：任务提示、快捷栏等小文字缺笔画，默认按钮较完整。离线读取当前发布内容 ft_unifont.xnb，确认字体 LineSpacing=32、22357 个 glyph、8192×4096 的 DXT3 atlas；典型中文 glyph 为 30×32，完整单字单元 32×32。字体源为 Unifont OTF（原生 16 格像素形状），spritefont Size=24pt 构建成 32px。

DawnCanvas 用 `size * 16 / LineSpacing` 缩放。size=1 恰好约 2:1 缩小，size=.9 为 32→14.4px，快捷栏还会更小。默认 Surface PointClamp 只选一个源像素，非整数缩小时会跳过细笔画；这与截图中按钮尚可而提示缺笔画一致。字符本身已在 atlas，问题不等于缺字。

修复保持原字号及布局：为 DrawString 新增文字项 sampler 重载；现有三个签名仍保留并传 null，维护源码与已有编译调用的入口兼容。DawnCanvas 仅文字选择 LinearClamp 并将最终起点对齐屏幕像素。绘制时先应用原 Effect，再临时设置单项 sampler，在 finally 恢复此前 sampler，避免像素美术随文字变模糊。

Root 整合选择：保留原 Compressed/DXT3 字库，不采用曾提出的全字库 Color 格式，以免无必要增加约96 MiB显存和包体。本轮先验证单项线性采样；若仍不足，可后续评估Dawn独立字符集Color字体。未删减全引擎字库或引入新字体。非常小的中文仍受实际屏幕像素限制，不能仅靠过滤保证可读，需逐项画面验收。

本 Agent 没有构建、GUI 或新截图，未声称视觉修复已通过。Root 需重新构建字体并核对 atlas 格式，比较同一 1280×720 原生截图中的任务提示／资源数／快捷栏与按钮，再检查较大和较小分辨率、文本旁的像素图、文本→贴图→文本顺序、默认菜单文本，确认 sampler 恢复和缩放清晰度。

Root实机补记：最终中文文本设置最低16逻辑像素，并保留局部LinearClamp；原生QA_GROUND_DEPTH_FONT_1280_20261020.png已生成。普通HUD与暂停可操作；其他面板布局、1920和DPI仍待继续核查。完整Debug和144检查通过。
