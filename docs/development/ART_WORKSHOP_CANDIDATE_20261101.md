# 工棚视角候选 · 2026-11-01

背景：主策指出地图为斜俯视，人物、树木与生成建筑的相机角度要在真实画面中一致。10 月 29 日 v3 工棚以顶面为主，仍有视角混用风险。本轮以游戏实机截图及现有图为参考调用内置 imagegen，未使用外部付费 API。

- 样张 1：`C:\Users\97216\.codex\generated_images\01a0cc6d-a0bc-7331-81de-688eb9dbbb94\exec-ecc795a7-be9c-4bb4-99a4-8acc80849d7b.png`。参考当前实机、v3 工棚及原树，要求屋顶约 60–70%、短立面。结果仍以正顶面为主，视觉方向与 v3 近似，初审退回；未接入游戏。
- 样张 2：`evidence/20261101/projection/workshop-oblique-candidate.png`，SHA256 `A65B02D2C4583BDFC0C36D3FC13439CB197CBE311C2B331652248F213DC8E881`；对应原始输出见同目录 `workshop-candidate-source.json`。改以当前实机与历史 v1 工棚作为参考，要求屋顶约 65%、较短南向立面约 35%。图像中立面比 v3 明显，实际比例为视觉估计，仍须检查和原树/人物及其他设备的一致性、像素密度、脚点、昼夜光照和遮挡。仅在隔离运行副本中试用，尚未通过主策验收。

## 隔离同屏初查（2026-11-01）

使用 QA16 已解压发行包（源 `8d6d3e5`），复制其 Content 到隔离工作目录，仅将复制品内的工棚 v3 图片替换为[样张 2](evidence/20261101/projection/workshop-oblique-candidate.png)。复制旧开发节点的完整 29 个 Profiles，分别核对复制前后；没有修改引擎资源或普通存档。运行 `--development --dev-node dawn.first_ingot`，为开发会话，不能当普通玩家流程结果。新 GuardedProcess 入口显式开启经用户授权的紧急停机选项，游戏正常退出 0、守护自然退出 0，未发生停载或关机；普通存档源及开发节点源各 29 文件事后哈希零差异。

[原生截图](evidence/20261101/projection/workshop-candidate-native.png)为 2560×1494 实际画布，包含工棚、角色、原树和熔炉，白天单次观察；屋顶和前面均能看见，工棚饱和度和细节密度相对原树仍偏高。上轮 v3 旧图为 1920×1080、构图不同，不是严格同一镜头的量化对照。尚未检查夜间、1280×720、遮挡边缘或真实玩家游玩；是否替换由后续同条件比较和主策观感决定，样张尚未加入运行素材。

随后以同一 QA16 包、同一初始 Profiles 副本、相同开发节点和位置 `(0,0)` 另启动未替换的工棚 v3，按相同方式最大化并保存[旧工棚对照图](evidence/20261101/projection/workshop-baseline-native.png)，原生画布同为 2560×1494。两次会话各自生成开发夹具 SaveId（候选 `9c617e13ae7646f886c9964456eb6bde`、旧图 `9267ab7e09804228a3fb7aaadf3161c7`），截图时的游戏时间未锁定，不能当完全单变量或相同存档对比。候选可辨识前侧，旧图颜色更接近树木但前侧不明显；二者均需主策审阅，不能单凭此图确定整体美术已通过。旧图运行游戏与守护均正常退出0。

前两次启动分别因遗漏会话参数、会话目录未包含 `runtime/Content` 退出 1；错误及自然退出守护日志保留在 `.dev-studio/qa/perspective-oblique-20261101/guarded-run*`。第三次确认会话目录后才得到上述截图。这些错误是测试调用参数错误，不归因于硬件或游戏画面。

样张 2 的完整提示：

> Produce a single replacement game sprite for the workshop. Reference 1 shows the REAL GAME CAMERA and the original character and tree that the workshop must match. Reference 2 is the older too-frontal workshop: retain its warm wooden frame, stone footings, teal ceramic tiles and small crafting station identity, but rotate the camera higher to match the game. This is an orthographic 2D RPG camera looking diagonally down about 55 degrees, screen-horizontal roof eaves and vertical map axes, not isometric. Compose the BUILDING with its teal roof top visibly covering about the upper 65 percent of the building's total image height and its SHORT recognizable wooden front wall and workbench occupying about the lower 35 percent. Both roof surface and front face must be clearly readable in the sprite. Keep the front short, not the tall front in reference 2. No other angle, no second building. Single compact sprite on transparent background, pixel-art clusters with crisp edges and restrained shading like the existing game, no landscape, no interface, no text, no ground tile. Structure rests on stone feet at its bottom. Use reference 1 only for camera and style, not as background.

参照文件：`docs/development/evidence/20261029/perspective/roof-v3-day-native-1920.png` 与 `AuraEngine/Content/Demo/Dawn/Art/workshop-v1.png`，均来自目前晨岛开发目录。角度和尺寸提示是供试验的美术候选，并非经过测量的现有引擎相机参数。

样张 1 的完整提示（参照同一实机截图、`workshop-topdown-v3.png` 和 `Textures/over_oak_tree.png`）：

> Create ONE production-quality isolated sprite candidate for the existing 2D game workshop, transparent background. Reference 1 is the actual game camera and established character/tree proportions; reference 2 is the workshop to revise; reference 3 is the original tree. Keep the reference 2 blue-green tiled roof, warm wooden frame, stone feet and compact modest crafting shed identity. Correct the camera mismatch: fixed oblique top-down 2D RPG view, world axes screen-horizontal/vertical with NO isometric diamond or perspective vanishing point. Show a clear substantial roof top occupying about 60–70% of the building height and a short but legible south-facing workshop frontage beneath it, so the result harmonizes with upright character and tree visible in reference 1. Ground-contact feet at bottom edge, full structure unobstructed, single asset centered, no ground shadow extending beyond footprint, no other props outside footprint, no ground, no interface, no text or letters, no background. Pixel-art with discrete clean pixel clusters, nearest-neighbor readability, muted teal/ochre/stone palette matching reference 1; not painterly, not photorealistic, not a side-on platform-game elevation. Maintain a roughly square world footprint and preserve structural recognizability; do not change game mechanics.
