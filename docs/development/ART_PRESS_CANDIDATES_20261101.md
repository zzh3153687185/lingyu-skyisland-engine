# 压机俯视可读性：三张候选（2026-11-01）

主策指出素材放进游戏后有侧视感。现有 [1920 生产区画面](evidence/20261029/perspective/final-production-native-1920.png) 中，压机相邻熔炉和树木时，小尺寸的台面、纵深不易辨认。原始压机大图包含双辊和台面，不能仅凭画面认定几何错误。本轮生成单件候选来尝试改善可读性，不涉及设备玩法或尺寸参数。

参考：1920 场景 `9C54C9568F49718CF375C1DC9C0101619E9F2BAB2812D98F3F8F509E48F03A1D`；原压机 `624421571AAC2B07F3DB0715E037A43FAD0940984D57B647DB6D3C258280ECBC`；相邻熔炉 `E0D31D4AB7321F4C253AB9872109AC752F21DBAA27F9E7E65A78DFA31742CA90`；原树 `313F107FB086992FA5759CC0C4163D30BDFD7B1D9E450CD98A3D3DE109F9F50F`。均为 SHA-256。采用内置 imagegen 透明背景，不调用付费 API。

| 样张 | SHA-256 | 初步判断，仅看单图 |
| --- | --- | --- |
| [1](evidence/20261101/projection/press-oblique-candidate-1.png) | `EB2920AABCC0BFDFA292C53A596DCD910820FE0384E2CEF73D23CE394631624A` | 与原图极其相似，俯视改进不明显，不作为替换。 |
| [2](evidence/20261101/projection/press-oblique-candidate-2.png) | `E6781EDADE6FD1C8D946AEBBF8AE97FBF485F8CBC2F8A6C1B3AB18CD86821CBC` | 仍接近正视，且铜板不见，不作为替换。 |
| [3](evidence/20261101/projection/press-oblique-candidate-3.png) | `CBF2C2A3B42B9D6B86F6838E8AB4D7AC397064044F6D3D2940E44ECD01C61D85` | 顶面更突出，原压机齿轮外形有所变化；仅列为待同场景比较候选，不能断言在实际比例下更协调。 |

三张均有 alpha；它们是独立单图，不代表在游戏里的最终观感。尚未替换 Content，尚未生成一致变量的实机场景截图，也未经过人工验收。比较时应采用同版本、同位置、同镜头与时间光照，在 1280 和 1920 下与角色、原树及炉同屏，观察相同脚点、前后遮挡、预览/实物等比以及画面层级。若安全条件不满足，保持待测，不为追求证据强行运行。

## 生成提示与参考顺序

1. 参考顺序：实际场景、原压机、原熔炉、原树。提示词：

> Use case: precise-object-edit. Asset type: one isolated transparent sprite candidate for a 2D game crafting press. Image 1 is the actual in-game camera, pixel density and character/tree scene; image 2 is the existing copper plate press and must retain its identity and four-corner roughly square footprint; image 3 is its adjacent existing stone furnace for material, scale and viewpoint; image 4 is the original tree to match palette and pixel cluster weight. In the actual scene the press can read too much like a front elevation at small size. Carefully improve readability of its upper working surface and front/back depth under the SAME high oblique top-down north-up, world grid orthographic camera in image 1. Flat top surfaces recede vertically into the screen and remain aligned to horizontal and vertical grid axes; show a SHORT south-facing front edge, not a tall front panel. Retain recognizable paired copper rollers, copper plate, dark timber frame, teal accents and stone corner supports, restrained colors matching furnace and original tree. Keep compact low machinery proportions and small-size silhouette clear; don't add new components, symbols, labels or interaction rules. One complete object centered with transparent background and no ground, no scene, no UI, no text. Clean deliberate pixel-art clusters with consistent outline and no photoreal or glossy painting, no isometric diamond, no vanishing point, no side-scrolling platformer view. Candidate only.

2. 参考顺序：实际场景、原熔炉、原压机、原树。提示词：

> Use case: stylized-concept. Create a NEW isolated game sprite candidate, not a nearly identical edit. Image 1 supplies actual in-game camera and pixel density, image 2 is the adjacent furnace and image 4 is the original tree for visual vocabulary. Image 3 identifies the current copper press, which reads as a tall frontal panel when displayed small. Draw the same functional copper plate press at image 1's high oblique top-down camera, visibly restructuring the silhouette into a squat machine with a broad clearly horizontal tabletop as seen from above, two copper rollers sunk into that top plane, and a very short lower south face; make that top plane dominate the visible body, clearly different from image 3. Retain familiar four dark wood and stone corner supports, compact square footprint, two copper rollers, restrained teal-brass details. Align all axes horizontally/vertically like image 1, no isometric diamonds or vanishing point. Single object on transparent background without text, UI, scenery or ground. Match the relatively simple pixel clusters and muted palette of image 1 and image 4, readable at 70–100 pixels wide. Do not add new gameplay or symbols; show complete object and preserve a clean bottom-center contact anchor.

3. 参考顺序：实际场景、原树，不直接喂原压机大图。提示词：

> Use case: stylized-concept. Asset type: a single isolated sprite for the same 2D game shown in reference 1, matching the camera in the screenshot and the simplified pixel style of reference 2. Design a compact low-height copper sheet-rolling press occupying a square ground footprint, made of dark wood, weathered stone feet, brass and small muted teal accents. Crucial geometry: the player is looking DOWN at a workbench, not looking straight at a facade. The large rectangular working surface is HORIZONTAL like the ground, fully visible from above. Two small parallel copper rollers and a flat copper plate sit inset INTO that tabletop, their layout receding toward the north/top of the screen. The tabletop takes up at least 70 percent of the visible object's height; only a short edge strip and short legs are seen on the south/bottom face. Four squat stone corner feet anchor it. Same north-up camera as reference 1, axes horizontal/vertical on screen, no isometric diamond and no vanishing point. Thick readable clusters at actual 80-pixel display size, modest saturation, simple shapes consistent with the original tree; transparent background, no ground, no shadow beyond footprint, no text, no characters, no UI, no border. Entire object centered, clean contact anchor at bottom. Do not imitate a side-view game or draw a tall vertical face.
## 独立只读视觉复核

1 与原图太接近，2 缺少铜板；3 保留四角、双辊、铜板，轮廓更紧凑、前缘较短，但滚筒和铜板仍可能被读作正面，中央齿轮及螺杆也消失，设备辨识度尚需比较。按 alpha≥220 的实际内容范围只读估算，旧图宽高比约 0.887、3 号约 1.078；运行时透明裁剪后等比贴合并以底部锚定，同宽度下 3 号视觉高度约矮 18%。该比例为图像几何估算，不是实机量测，需检查标签、前后遮挡及预览与实物一致性。优先保留 3 号作隔离对照，不接入正式运行素材。
