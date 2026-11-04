# 2026-10-29 俯视美术与独立包复核

主策指出的地图投影问题见 [整改记录](ART_DAWN_PROJECTION_20261029.md)；完整内置ImageGen提示和采用/退回记录见 [提示清单](ART_DAWN_PROJECTION_PROMPTS_20261029.json)。当前是待主策观感验收的晨岛候选，未合主线。

## 场景与代码

新屋顶/设备顶面、低洞口、地面阵/泉/起飞台、脚下云海和贴真实地块的岩缘已接入。产线、洞口、古阵均有1280×720及1920×1080原生图；最终工棚v3有白天1920近景，夜间整场同档图另记。放置预览使用同一图源和等比契约，最新批次预览GUI仍待，不能据公共函数测试替代。

顺带修复E最近设备筛选/排序混用中心与左上角：保留原严格3格，6回归覆盖实机坐标和边界；同SaveId/位置修前开炉、修后开矿机。Release280/280通过，CI准确head fa90463的 [40861709031](https://github.com/zzh3153687185/lingyu-skyisland-engine/actions/runs/40861709031) success，实际checkout `76bfc3ebe2c30617467821c7e18ffa9f6dbce912`，并非直接运行PR head。267既有+7投影/古阵+6设备选择；这些数字不证明美术或展示体验已通过。

## QA15干净包

- 源 `fa90463a877a25d19c0ec7fb248cde4dcace3c16`，dirtySource=false；自包含win-x64，31个锁定3.8.4着色器。
- `artifacts/dawn/dawn-qa15-art-20261029.zip`，86,580,448字节，SHA256 `ED12FAB478A0EA771A797F46F2173C86D3CD2A8316F497E93D669B0CFB4CF216`。426载荷压缩/解压哈希零差异，普通运行后原解压目录复查亦零差异。
- `qa15-extracted-20261029` 的exe配合独立正常工作目录 `.dev-studio/qa/qa15-normal-20261029`，仅复制源普通Profiles29文件；无development参数/观察辅助。真实标题Continue进入新洞口，生命100/电90/槽3铜刃，保存X关闭ExitCode0，stderr空。hostfxr/coreclr/clrjit均实际来自解压包；全局DOTNET_ROOT指向不存在目录。
- SaveId仍 `e70bb22c0d2942738f0132eaa6ad77b1`、normal/IsFixture=false、位置(-18,-12)/HP100/槽3。受保护普通源29文件运行前后零差异。此为本机自包含冒烟，不等于真实无SDK异机或普通完整路线验收。

QA15标题实机显示俯视设备/阵盘悬浮拼贴在远景上，观感未通过自检。后续最小修正只去掉两张标题装饰，保留标题远景和菜单；地图/规则/存档不受影响。新的包与回归在下方补记，不将QA15冒称包含该修正。

## QA16标题修正与普通包补验

源 `8d6d3e5ce3315d065cbb15149159cefe5fd35c82`，只移除标题两张俯视地面装饰，地图/规则/存档沿用QA15。`artifacts/dawn/dawn-qa16-art-20261029.zip` 为最新干净新玩家包，86,580,362字节，SHA256 `7E5A4385793E67A7309C5C8381BE06B4A0F74C5A836D292A36B0DE423C67ACF3`；426载荷解压与运行后原解压目录哈希均零差异、31锁定着色器。准确head的 [40863710789](https://github.com/zzh3153687185/lingyu-skyisland-engine/actions/runs/40863710789) success，稳定检查280/280；实际PR merge checkout为9d56494（完整值见最终检查点），不是直接checkout PR head。

实际QA目录 `.dev-studio/qa/qa16-normal-20261029` 从已正常关闭的QA15普通副本复制完整29文件，使用QA16解压exe与Content、包内CLR，虚假的全局DOTNET_ROOT。真实标题→Continue→新洞口→原生X保存退出0，stderr0，守护自然退出0；`qa16-title-vista.png` / `qa16-normal-continue.png`。SaveId e70bb22c0d2942738f0132eaa6ad77b1、normal/非fixture、(-18,-12)/100HP/90电/槽3铜刃保持。QA15源及QA14受保护源各29文件再次哈希零差异。

该普通测试目录不带exe，exe在 `artifacts/dawn/qa16-extracted-20261029`；新zip是无玩家档包，不是新的普通接力包。旧QA14接力zip仍是旧美术，不能混称最新交付。实际无SDK异机和普通守卫至结局仍待。

## 未测与下一步

主策审阅新画面；当前批次建造预览GUI、角色/敌人/飞行的整体投影与动画、全部缩放/光照、声音实听、异机DPI/GPU/实体键盘、实际参与者复现和人工Review。普通守卫→结局完整Release体验仍待，旧观察辅助通关不替代。没有新赠物、改档、改战斗平衡或自动合主线。

首次审图因磁盘低于5GiB被守护停止，非温度触发；之后本任务生成产物作NTFS无损压缩并复核字节，未降低安全阈值。删除重复目录的命令被自动审批以策略限制拒绝，未执行；源存档和证据保留。CPU/核显/SSD温度仍未知，不以独显读数保证整机安全。
