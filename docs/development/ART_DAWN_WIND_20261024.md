# 晨岛侧风带候选美术与来源记录（2026-10-24）

状态：**静态候选；未实机验收；不是展示终稿。**

整合补记：C#已以固定source(65,171,1879,542)读取主体边界，Canvas只做alpha预乘，不能说导入应用了220硬阈值。风带仍按原progress .40..55、lane±.7投影；针对独立复核指出的斜返航拉伸，改为在投影包围框内等比居中适配，并跳过零尺寸。判伤/扣费未改。最终Debug/Release构建各0错误、20既有警告，CI分类各207/207通过；实机横段/斜返航、双分辨率和人类验收仍待。

## 任务与范围

- 项目：《灵域天空岛》《晨岛》独立 Demo，运行仓工作树 `C:/AuraEngineDawn`，分支 `codex/demo-dawn-island`。
- 授权：沿用主任务已获用户批准的展示美术补齐范围，生成一张真实 PNG 供现有飞行侧风障碍替代白短线阵列；正式 Issue/批准请求关联由主集成人沿用主任务记录，本文件不虚构链接。
- 性质：纯美术候选与来源记录，不新增玩法、数值、判伤区域、碰撞、飞行控制或存档行为。
- 依据：已读取 `C:/Users/97216/.codex/worktrees/dawn-island-docs/修仙项目/正式版/03_美术/Demo_晨岛/00_风格与样张验收.md`；该规范本身为 dawn-0.1 候选。已完整读取 `C:/Users/97216/.codex/skills/.system/imagegen/SKILL.md`。
- 本子任务仅新增 `AuraEngine/Content/Demo/Dawn/Art/wind-gust-v1.png` 与本记录。原始生成文件和静态预览留在 Codex 默认生成目录；没有修改既有美术、C#、工程、依赖或文档，没有提交、构建、运行游戏或操作桌面。
- 现状理解：白色短线在浅云上辨识不足；已有铜翼和起飞台采用深轮廓、青玉/青绿、旧铜暖色、整像素簇。最小方案为单张横向透明侧风带，交由主任务接入，保持原有判伤和玩法逻辑。
- 依赖与停止条件：主任务完成 C# 接入、原生双分辨率实机核对和人工验收后才能决定是否采用。生成工具可用；本轮无阻塞、未走 CLI/API fallback。

## 交付与选型

最终候选：`AuraEngine/Content/Demo/Dawn/Art/wind-gust-v1.png`，从第二轮内置 ImageGen 原始输出逐字节复制，没有裁切、缩放、调色、重绘或改写 alpha。

第一轮有三段卷曲、较大片金色，观感偏海浪；第二轮针对性减少金色，改为两处较大的开放旋流和小尾卷，保持深青灰轮廓、低饱和灰玉主体和浅玉内侧亮带。选用第二轮作为接入候选。仍保留风卷/水纹共用的曲线观感，是否与飞行场景一致须人工实机判断，不能以生成成功等同验收。

| 项 | 数值 |
| --- | --- |
| 最终完整画布 | 1983×793 RGBA PNG，689863 字节 |
| alpha≥220 主体边界 | 左65、上171、右1944、下713；右/下不含端点 |
| 主体裁剪尺寸 | 1879×542，宽高比约3.4668∶1 |
| 主体离画布边缘 | 左65、上171、右39、下80像素 |
| SHA-256 | `47cd75c2033ebef3863f6e598ce06f15281179b9bcaba5ecf78a9ecabc2e37dc` |
| 推荐显示尺寸 | 主体等比约4.5×1.30格，32px/格基准约144×42px |
| 允许的候选视觉范围 | 宽3–5格时，等比高度约0.865–1.442格；约96×28至160×46px |

尺寸仅为美术适配建议，不是玩法占地、判伤或交互规格。不要按完整画布宽高比2.5006∶1直接拉伸主体；应采用现有透明主体裁剪逻辑，再等比适配。侧风图仍应放在原视觉/判伤位置附近，具体位置与渲染层由主集成人依据现有实现核对。

## 输入参考与实际传图

三张实际工程 PNG 都先用 `view_image` 目检，然后通过内置工具的 `referenced_image_paths` 参数传入，不只是提示词提及文件名。

| 顺序 | 完整路径 | 尺寸 | SHA-256 | 用途 |
| --- | --- | --- | --- | --- |
| 1 | `C:/AuraEngineDawn/AuraEngine/Content/Demo/Dawn/Art/glider-v1.png` | 1774×887 | `2bd99df563ac7e43bd45342d671397fcd8b863f93adae46e362f3c3e690c7989` | 主像素簇、深轮廓与青绿配色参考 |
| 2 | `C:/AuraEngineDawn/AuraEngine/Content/Demo/Dawn/Art/sky-v1.png` | 1672×941 | `ccbdba6fe907181b7d6b85c5c471b7392c3ccd0aa5c6c166c61b904ad73b7abc` | 实际浅云天空，用于对比辨识度，不复制背景 |
| 3 | `C:/AuraEngineDawn/AuraEngine/Content/Demo/Dawn/Art/takeoff-platform-v1.png` | 1536×1024 | `1ab9758d7a41723cea8b4c4640c9cd9373caeeb368d00ef445fb8556dea30be0` | 青玉/旧铜色与阶梯像素边缘参考 |

第二轮以第一轮输出为编辑目标，并再次传入上面三张工程参考图。实际参数顺序为第一轮输出、glider、sky、takeoff-platform；第一轮输出在编辑前也再次用 `view_image` 查看。

## 生成工具与原始文件

仅使用 ImageGen 技能的默认内置 `image_gen`，总计两次调用；两次 `transparent_background=true`。没有使用收费 API、密钥、CLI、外部生成服务或付费 fallback。

原始目录：`C:/Users/97216/.codex/generated_images/01a169fa-a73c-7313-978e-6ba4d24256bb/`。

| 轮次 | 原始 PNG 文件名 | 尺寸 | 字节 | SHA-256 | 结果 |
| --- | --- | --- | --- | --- | --- |
| 第一轮 | `exec-722bb17b-e53d-4469-bdaa-30386bf6e6e9.png` | 1903×826 | 753962 | `fc530e964ad083f941b8ee1de324fca58e8371f27cebb6c9a40fb3ea72ac8a50` | 保留，未选用 |
| 第二轮 | `exec-1c94f41e-597e-4d0f-9e8a-aeaa5288e198.png` | 1983×793 | 689863 | `47cd75c2033ebef3863f6e598ce06f15281179b9bcaba5ecf78a9ecabc2e37dc` | 逐字节复制为最终候选 |

这两张原始输出均原地保留。预览 `wind-static-preview.png` 也位于该目录，仅作离线检查，不是游戏截图或交付素材。

## alpha与静态检查

读取 Pillow 统计原始 PNG 和参考图；未用 Python 修图。第二轮源 alpha 范围0–255，总像素1572519：

- 全透明1053548；部分透明516505；alpha255共2466。
- alpha≥220保留466180像素；0<alpha<220共52791像素。
- 非零 alpha 主要为253（348419像素）、254（39012）、252（36747）、251（14415），不能因主体未全255就误判缺失。
- 画布最外沿只有2像素 alpha1；不是主体截断。现有 DawnWorldArt 的 alpha220 导入会去掉这些微弱边缘像素。
- 第一轮 alpha≥220 主体边界为[32,142,1866,693)，保留511292像素；边沿56像素 alpha1。第一轮未作为最终素材。
- 源 PNG 不含绘制棋盘格、文字或 UI。主体完整，保留透明卷曲开口；源存在低 alpha 杂点/边缘，不能声称原始每个边缘像素都完全干净。现有导入阈值处理后的静态预览未见外部软光晕。

离线预览用 System.Drawing 在独立检查图内模拟 `alpha<220→透明、alpha≥220→不透明`，裁剪主体，再最近邻缩至96×28、128×37、160×46，并附4倍最近邻放大。背景分别使用米色和实际 sky-v1 局部；最终 PNG 未被这套预览处理改写。上述检查图已用 `view_image` 实际查看。

三档原尺寸中，深青灰轮廓、两处大旋流与横向尾部仍能区别于浅云，少量金点在最小档会合并，不能依赖金点表达唯一信息。3格宽细节较密，4–5格宽更适合作为候选起点。此离线对比不能证明世界层级、运动、镜头缩放、真实光照、遮挡或受击反馈通过。

## 接入后待验收

1. 主任务采用真实 PNG 替代白短线阵列，保留原有飞行进度、航道和判伤逻辑；确认PNG随现有Content复制机制可读。
2. 核对 alpha220导入、主体裁剪、等比尺寸、锚点与世界坐标，不因素材透明边距产生位置漂移。
3. 在原生1280×720、1920×1080分别观察亮云、蓝天、角色/铜翼重叠与飞行运动，确认侧风仍可辨、不会冒充可走地面。
4. 核对风带视觉与既有判伤带一致、受击反馈清楚、没有重复白短线或未释放资源。本子任务没有运行这些检查。
5. 经人工美术 Review 与 QA 后再决定采用或返工；本文件不认定展示终稿、不声称正式主线完成。

## 第一轮完整提示词

参数：`transparent_background=true`；`referenced_image_paths` 为上表三张工程PNG，顺序glider、sky、takeoff-platform。

```text
Use case: stylized-concept.
Asset type: one standalone world-space sidewind obstacle sprite for the Chinese fantasy pixel-art RPG Dawn.
Primary request: create ONE coherent horizontally elongated gust band, a clearly readable rushing gray-jade wind vortex, for a 3 to 5 tile-wide airborne obstacle. This replaces faint white short streaks over a bright cloudy sky; readability at small game scale is the main requirement.
Input images: Image 1 glider-v1.png is the primary pixel cluster, dark-outline and desaturated teal palette reference; Image 2 sky-v1.png is the actual bright sky behind the sprite, supplied only to judge contrast, NEVER reproduce the scenery; Image 3 takeoff-platform-v1.png is the supporting jade/aged warm-gold and crisp stepped edge style reference, NEVER reproduce a platform, wings, flags, or objects.
Subject: a single broad flowing wind ribbon with three bold connected curl shapes and short swept tails, traveling left to right. It must read as turbulent AIR, not a solid carved ornament or an ocean wave. Bold gray-jade/teal masses and sparse pale jade inner highlight lines, with a continuous deep charcoal-teal edge around the main curls and a few restrained warm muted gold flecks at the curl tips. Keep the curls large and uncluttered, no tiny detached particles.
Style/medium: game sprite pixel art with hard square stepped pixel clusters; approximately 128 by 56 logical pixels across the visible gust, enlarged with nearest-neighbor style blocks. Broad simple color shapes, three-value shading, no smooth gradients, no painterly texture, no antialiasing or blurred external glow.
Composition/framing: one centered complete wide gust, about 2.3 to 1 visible width to height, horizontal silhouette, transparent negative space inside curl openings; sufficient clear transparent margin on every side, all tips fully within canvas. Read clearly at 96 to 160 game pixels wide.
Color palette: desaturated gray-jade and teal, deep charcoal-teal dark outline, small pale jade highlights; warm gold occupies only a few pixels. Most body pixels should be fully opaque for robust alpha-threshold game importing.
Scene/backdrop: genuinely transparent alpha background. This sprite floats in the world; no floor, shadow, background sky or surrounding scenery.
Constraints: ONLY the wind sprite. No text, letters, runes, arrows, UI, frame, icon badge, wings, machinery, platform, material items, character, island, extra objects, glow, soft halo, cast shadow or drop shadow. Do not paint a checkerboard. Preserve true transparent alpha. Match the actual reference artwork, while simplifying details enough for world-scale readability.
```

## 第二轮完整提示词

参数：`transparent_background=true`；`referenced_image_paths` 顺序为：
1. `C:/Users/97216/.codex/generated_images/01a169fa-a73c-7313-978e-6ba4d24256bb/exec-722bb17b-e53d-4469-bdaa-30386bf6e6e9.png`
2. `C:/AuraEngineDawn/AuraEngine/Content/Demo/Dawn/Art/glider-v1.png`
3. `C:/AuraEngineDawn/AuraEngine/Content/Demo/Dawn/Art/sky-v1.png`
4. `C:/AuraEngineDawn/AuraEngine/Content/Demo/Dawn/Art/takeoff-platform-v1.png`

```text
Use case: style-transfer.
Asset type: one transparent world-space sidewind gust sprite for the pixel-art game Dawn.
Input images: Image 1 is the edit target, the just-generated gray-jade gust band. Image 2 glider-v1.png is the primary actual game style reference. Image 3 sky-v1.png is only the actual bright-cloud backdrop for contrast, not a background to reproduce. Image 4 takeoff-platform-v1.png is the supporting palette/pixel-cluster reference.
Edit the first image to resolve two issues: it currently reads too much like three ocean-wave crests and its gold is too dominant. Keep its hard stepped pixel outline, deep charcoal-teal dark border, desaturated gray-jade body, transparent background and horizontal wind-band use. Change only the gust design to read as WIND: make one broad horizontal stream flowing through two large horizontal open spiral eddies and a small trailing curl, with tapered wind-ribbon ends and clear transparent gaps. Flatten the curl peaks; no repeated upward breaking-wave crests, no sea/water shape. Use long straight-to-curved flow ribbons with generous negative space inside the spiral eddies.
Remove almost all the gold bands: at most three tiny muted amber pixel accents total, less than one percent of the sprite. Keep broad three-value gray-jade teal body shading and restrained pale-jade highlight strips; keep the body opaque enough for alpha220 importing. The dark silhouette must remain clearly visible on the reference's bright clouds.
One centered complete horizontal gust, visible width about 2.6 times visible height. Design for about 128 by 48 logical pixels, readable when displayed only 96 to 160 game pixels wide, chunky square stepped pixel clusters and hard pixel edges. Keep all tips within the canvas with clear transparent margin on every side. No blur, glow, antialiased outline, soft halo, gradient or painterly texture.
Preserve actual transparent alpha, including transparent openings between the wind ribbons. No scenery, sky, ground, cast shadow, drop shadow, text, writing, runes, arrows, icon badge, UI, border, platform, wing, flag, machinery, character, island, material objects, extra particles, or painted checkerboard.
```
