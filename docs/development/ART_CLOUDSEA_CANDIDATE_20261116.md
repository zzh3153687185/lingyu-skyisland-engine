# 晨岛俯视云海：独立美术候选（待审阅）

本候选响应主策对 2D 俯视游戏中素材透视一致性的反馈，仅供比较和审阅。**未接入游戏运行资源，未修改玩法，不代表主策美术验收或展会质量验收。**

## 来源与文件

- 候选图：[cloudsea-overhead-flat-candidate.png](art-candidates/20261116/cloudsea-overhead-flat-candidate.png)，在本轮会话中使用内置图像生成工具分两次生成，来自本机 `D:\pythonProject\LingyuRecovery-20261109\Art-Research\cloudsea-overhead-flat-candidate-20261116.png`；工具未提供种子，不能保证逐像素复现。
- SHA-256：`03c176f74d3c4528dd454c1b5987bd7a12b8cd95e42a7df7b7f367fa8ebbda2a`；尺寸 1774 × 887，宽高比 2:1。
- 当前运行素材：`AuraEngine/Content/Demo/Dawn/Art/cloudsea-overhead-v2.png`，SHA-256 `5c42f9ee80be0183e26b83f759465b6bde42cb7b5da8a4351d79ce4cbfd32382`；尺寸 1672 × 941，宽高比约 1.777:1。本次未替换或修改。
- 对比依据之一为仓内 [既有场景截图](evidence/20261029/perspective/after-cloudsea-rim.png)。这是一张既有开发画面，不证明候选已接入，也不证明普通玩家路线通过。

生成时第一步使用本机 `Guardian-AB-Sessions-20261113/original/qa-original.jpg` 仅作截图参考，要求俯视薄层云、灰蓝色系、无地平线；第二步以第一步图像为输入，要求尽可能保持该纹理和色调。第二步的文字指令为：

> Preserve the supplied pixel-art overhead cloud texture as closely as possible. Keep the flat down-facing cloud-sheet geometry, muted palette, landscape aspect, and visual balance. No text, no horizon, no scene objects. Produce a standalone candidate background texture.

输入截图、第一步输出及工具内部参数未作为本候选提交，需保留现有本机资料；此记录用于追踪生成意图，而非保证可复现。

## 静态观察

候选缺少明显的地平线和横向云层剖面，视觉方向较偏向俯视；其色调比旧图更冷更深，云纹颗粒更密、斜向重复更明显。与人物、岛缘和建筑同时出现时，实际比例、云纹移动、对比度和视觉干扰仍需同屏检查。单图观感无法确认与项目现有像素尺度一致。

当前绘制路径将云海绘制为 1320 × 756（约 1.746:1）。若直接将 2:1 候选强拉伸到此矩形，水平与垂直缩放比约 0.873，存在形变；裁切、铺放或其他处理须在实际画面评估，当前不预设采用哪一种。

## 复用与待验证事项

`DawnSession.Presentation.cs` 中天空背景、门扉转场、结尾画面均引用当前运行素材；`CloudPreviewFile.cs` 的预览路径也针对该素材。即使某一处视觉合适，替换后也必须分别检查背景运动、门扉转场、结尾、预览与不同分辨率的裁切和对比。还需在真实画面中与岛屿、角色、建筑、UI 一同确认俯视关系、像素尺度及清晰度，并交主策审阅。

本次仅进行了图片与代码静态检查；未运行游戏、构建或执行 GUI 测试，未验证透明叠加、动画、性能及 Release 普通游玩。建议后续在隔离副本先做同场比较，再决定是否进一步调整或采用。

## 基线和对象依赖

候选分支基于 `078cbde1eb8567cd3c2a57d833d1a414a14db86e`，对应 Demo 候选草稿 PR #58，故审阅应以该分支为基线；该基线本身尚未合入正式主线。本次新建的是 D 盘独立克隆；对象通过 Git 传输复制，未配置 `objects/info/alternates`，不依赖本地其他克隆的共享 Git 对象。源检出本身有对另一检出的对象依赖，本候选不改动或清理源检出。
