# 晨岛物品图标候选接入检查（2026-10-21）

本轮基于 QA04 封包后的 ebae599 工作树，仅修改 DawnItemIcons.cs、DawnCanvas.cs、DawnSession.UI.cs，新增一张候选图集及独立来源/QA说明。未修改 WorldArt、Presentation、主 resx、配置表、领域库存、命中范围或任何玩法数量。未构建、运行、操作 GUI、提交或推送。

## 素材与覆盖

24个现行物品ID均有显式映射：15种复用现有素材，9种使用唯一一次内置 image_gen 生成的3×3候选图集。完整提示词、实际 referenced_image_paths、来源和输出路径、参照哈希、PNG哈希、每格边界与主体边界见 DAWN_ITEM_ICON_PROVENANCE_20261021.json。

| 物品ID | 来源（相对 Content） |
| --- | --- |
| dawn.wood | Textures/item_oak_log.png |
| dawn.stone | Textures/item_gravel.png |
| dawn.herb | Textures/item_flower_blue.png；与现有药草节点一致 |
| dawn.copper_ore | Demo/Dawn/Art/copper-ore-v1.png |
| dawn.spirit_crystal | Demo/Dawn/Art/spirit-crystal-v1.png |
| dawn.glider | Demo/Dawn/Art/glider-v1.png |
| dawn.book | Demo/Dawn/Art/book-v1.png |
| dawn.polyhedron_key | Demo/Dawn/Art/ancient-key-v1.png |
| dawn.ancient_talisman | Demo/Dawn/Art/ancient-talisman-v1.png |
| dawn.furnace | Demo/Dawn/Art/furnace-v1.png |
| dawn.spirit_collector | Demo/Dawn/Art/collector-sample-v2.png |
| dawn.miner | Demo/Dawn/Art/miner-v1.png |
| dawn.press | Demo/Dawn/Art/press-v1.png |
| dawn.assembler | Demo/Dawn/Art/assembler-v1.png |
| dawn.chest | Demo/Dawn/Art/chest-v1.png |

新图集为1254×1254的 items-atlas-v1.png，实际顺序如下，零起始行列：

| 行 | 列0 | 列1 | 列2 |
| --- | --- | --- | --- |
| 0 | 铜锭 dawn.copper_ingot | 铜板 dawn.copper_plate | 机巧零件 dawn.machine_part |
| 1 | 浆果 dawn.berry | 回春膏 dawn.healing_paste | 粗制工具 dawn.crude_tool |
| 2 | 石刃 dawn.stone_blade | 铜刃 dawn.copper_blade | 电池 dawn.spirit_battery |

普通格按418像素等分。右列电池顶端位于y831，略越过数学分界836；y799–830存在完整透明带。代码把粗制工具格限定为[836,418,1254,815)，电池格限定为[836,815,1254,1254)，切在透明带内，避免电池顶部串进工具。其他七格不调整。没有修图或生成第二次。原始PNG按字节复制并保留工具原文件。

## 实际实现边界

- DawnItemIcons集中映射，不读取或修改库存。每个源路径只加载一次；图集九格一次加载。生成图alpha<220透明、其他像素不透明；旧像素图保留原alpha并预乘。裁掉主体外留白后只缓存最大边64px的小纹理，原大纹理在读入后释放。绘制使用原始主体宽高比，护符不会拉成方形。
- 缺文件、未知ID、空格、尺寸不符的图集或触碰裁格外边的未隔离格不借用其他图标，继续保留原物品文字；已尝试路径不会每帧重复加载。异常素材提示使用Trace，不把绘图失败改成物品成功或库存变化。
- DawnCanvas新增独立ItemIcon/HasItemIcon入口。现有Texture、Picture、文本与结束画面的导入行为保持原样。图标没有HitArea，不处理点击。场景销毁时随Canvas.Dispose释放。
- UiItemButton复用38px按钮高度及原action/enabled，禁用按钮仍占原矩形。只给文字预留图标空间；不改制作条件、扣料、设备配方或数量。
- 手工制作与设备配方的输出有图标。材料需求、设备库存、物流列表、仓库行仍保留原来的文字布局，本轮没有扩展这些页面，也没有改木箱TakeOutput的逻辑。

## 新布局与具体截图位置

| 页面/位置 | 逻辑1280×720中的图标位置 | 保持内容 |
| --- | --- | --- |
| 背包卡片 | 每卡左上(x+8,y+8)，40×40；名称移至x+56、宽136 | 名称最多2行、数量仍(x+8,y+50)、放置/装备按钮原坐标与动作、每页12格 |
| 背包关键物品 | y569的28×28，间隔34；名称行紧随图标、y574 | 原有关键物品全名、关键物专门库存、不新增格数或点击 |
| 快捷栏 | 每格上部(x+24,y+1)，22×18等比容器 | 键号、数量、底部名称与70×45点击区域、8格到背包格的对应 |
| 手工制作 | 原按钮内(x+8,y+5)，28×28；文字从x+46开始 | 390×38原按钮、原输出数量、需求/状态、每页6配方 |
| 设备配方 | 同上，显示该配方输出物 | 原选配方动作、禁用状态、配方/投料分页及所有生产逻辑 |

建议根任务保存以下**新实景截图**（本任务没有伪造或代存）：

1. 背包1280原生图：第一页同时有原木、铜锭、铜板、粗工具、装备和建筑；检查图标与全名、数量和放置/装备按钮不相互覆盖。翻至第二页，核对空格不出现前页残图，页数与库存数量不变。
2. 背包关键物品1280原生图：已有书、钥和未消耗护符，检查高窄护符保持比例；消耗后护符图标及名称一起消失。可用独立开发检查点观察，不作为普通档通关证据。
3. 制作1280原生图：拍有炉/箱/工具的一页及锁定配方页，核对铜锭不是铜板、石刃不是铜刃，禁用文字/图标颜色可区分；点击图标位置仍只执行同一个原按钮动作。
4. 设备配方1280原生图：矿机/炉/压机/总装台各选配方，确认输出图标正确、选配方/翻页/投料仍有效；不把图标出现当作真实产出。
5. HUD1920原生图及1280原生图：快捷栏顶行图标不碰数字、底部名称；选中框和点击区域不变，格内数量随真实制作或食用更新；弹窗打开时不穿透点击。
6. 缺图/未知ID的隔离验证：图标应缺省而名称仍在，不显示另一个物品。不要删改用户存档或正式资源做此检查；可用隔离副本或代码审阅验证。
7. 重开场景后核对无ObjectDisposed错误；离开图标界面再看结局图，确认本次独立导入没有改变此前PresentationArt的效果。

## 已核查与限制

- 只读CSV/代码比对：24配置ID与24映射ID完全一致，缺失和未知清单均为空。
- 九格内容、顺序和轮廓已查看原始返回图；修正裁界后每格alpha220主体非空，裁格外边均无alpha220像素。
- 内存32px及2倍最近邻预览中，铜锭/铜板、浆果/药膏、石刃/铜刃可区分；没有写回或裁出新的素材文件。Python/Pillow只用于读取统计，预览由System.Drawing在内存绘制。
- 快捷栏最多18px高，只是辅助辨识；现有名称继续承担准确识别。复杂设备细部在此尺寸会合并，需要原生截图验收。
- 本轮没有构建、游戏实景、点击回归或独立包验证，因此以上待测项不得标记通过。QA04已封存包也不含本次新图标，后续需单独构建候选验证。

