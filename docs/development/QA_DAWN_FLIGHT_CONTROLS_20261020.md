# 飞行鼠标操纵与窗口尺寸入口（2026-10-20）

新增 DawnSession.FlightControls.cs。起飞后世界 HUD 提供左避／居中／右避与减速／巡航／加速，使用真实 Canvas 点击分发；其矩形吸收点击。暂停／对话等 overlay 时不呈现飞行按钮。

横移目标为现有范围 -3／0／3，实际每秒最多移动3单位，不瞬移；速度倍率仅0.85／1／1.15，火性调校原有1.1倍率继续相乘。A/D即时控制优先并清除鼠标航道目标，W/S按原顺序优先，松开后恢复所选鼠标速度。不改航线、能量预扣、风障范围、碰撞伤害、无敌期或着陆处理。起飞、返航段起终点／flag改变后的首个物理更新、落地均重置鼠标目标／速度；实际lane保持原返航语义。字段不进入存档，重新启动不会继承鼠标意图。

暂停页新增1280×720与1920×1080窗口按钮，调用既有GraphicsDeviceManager service，仅Dawn模式生效。保持暂停，重置旧点击区域；ApplyChanges失败尝试恢复原值并记录异常，恢复失败向上报告。大窗口可能超出小显示器，按钮有对应说明。这不是无边框全屏或操作系统分辨率切换。

Root需合入 DAWN_FLIGHT_CONTROL_KEYS_20261020.resx 的14个键。未改CrossPortal或其他飞行规则，UI.cs本轮只在FlightProgress后调用DrawFlightControls、暂停页调用DrawWindowSizeControls。未构建、未GUI、未commit。

待真实QA：正常起飞时鼠标左避／右避持续趋近，居中会穿过原风障危险航道；速度切换实际改变进度，能量只在起飞预扣一次；键盘输入覆盖与解除覆盖、返航重置、落地后无悬留按钮。检查暂停切两种尺寸、字体／控件点击坐标、截图像素尺寸和窗口重开。静态已提醒Root：WorldSurface在BeginDraw重建lightmap而PostEffectManager此前Update保留旧引用的resize风险，须结合renderer修复并实机复测，不能把按钮存在当作分辨率QA通过。
