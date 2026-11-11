# 守卫高俯视样张 A：隔离候选

状态：仅为同场 A/B 建立候选，尚未实机运行或获主策验收；不代表正式素材、展会品质或普通玩家流程完成。该分支基于守卫点击候选 `69135b89c952376e56509aa13eb68a7b8177ec36`，保留现有素材作为对照。

## 来源与生成提示

2026-11-12 使用内置图像生成工具，参考同仓 `AuraEngine/Content/Demo/Dawn/Art/guardian-topdown-v2.png` 和实机图 `docs/development/evidence/20261109/guardian-scale-debug/guardian-scale-1920-debug.png`。输出的 `guardian-highview-candidate-a.png` 为原样复制，1536×1024 RGBA，SHA-256：`82DDDB8D7D7FE9FFB3CA515264C42F1035801C8A4A2466C86F8F77062043851A`。

完整提示：

> Produce a genuinely higher top-down redesign of the SAME moss-covered stone and antique-bronze guardian, one isolated game sprite for the exact gameplay view in reference 2. Reference 1 is only character identity and palette, NOT a camera-angle template: do not copy its front elevation. Camera looks steeply down about 65–75 degrees; the top of its head, upper back, shoulders, forearms and fists should occupy most visible area; only a narrow sliver of face is visible on the screen-down edge. Arms less widely spread to keep silhouette readable beside a human player, with separate foot contact points. Preserve the round bronze crown, grey-green stones and small jade accents; pixel-art with deliberate chunky clusters compatible with the existing 2D tile scene. Orthographic north-up, X horizontal, Y vertical, no isometric diamond, no scene or horizon, no front portrait. Show the complete single figure centered, transparent background only, clean alpha with NO black halo, no ground, no glow, no text. This is one isolated style candidate and must not change any gameplay.

## 接入和静态观察

仅在候选分支把守卫贴图引用由 `guardian-topdown-v2.png` 改为新图；旧素材保留。世界坐标、底部中心锚点、2.5×2.7 等比框、状态倍率、碰撞、选中范围、AI、伤害、存档和玩法逻辑均未修改。实际 Alpha 通道四角为 0，最大为 254；约 42,804 个像素 Alpha 为 1–219，源图周边可见棕黑半透明晕影。现有 `DawnWorldArt.GetTexture` 丢弃 Alpha<220，并把其余像素设为255；这会移除低透明度晕影，也可能让边缘硬截或丢细节，需真实渲染检查。不能把大图透明效果当作引擎表现。

按 Alpha≥220 的包围盒，新图约 994×689，旧图约 1187×679；同一 2.5×2.7 等比框的静态几何估算分别约 2.50×1.73 格和 2.50×1.43 格，高度约增加 21%。这是静态估算，不证明画面改善；更高图形可能增加角色、起飞台、预警线或血条遮挡，视觉边缘与可点击范围的关系也须实测。样张虽强调顶部，面部、胸饰和宽展手臂仍较明显，视角一致性待同场比较。

## 待验证

1. 独立开发副本中固定同一守卫/玩家位置、相机、光照及动作时刻，对旧新素材进行同场 A/B；原始截图要分别标识实际版本、分辨率和是否启用观察暂停。1280×720、1920×1080 分别检查静止、蓄力、受击及恢复阶段。
2. 检查轮廓、底部接点、Alpha 截断边缘、角色与起飞台遮挡、预警线和血条，以及两侧视觉边缘的点击表现。静态图不能证明运动阶段可读或实际点击有效。
3. Debug 开发节点及观察暂停仅用于局部对照，不替代默认 Release 连续游玩、人工 Review 或主策对视觉的最终确认；没有同场证据前不要宣称优于旧图。
