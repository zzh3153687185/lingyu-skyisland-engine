# 帧间短按输入契约（2026-10-20）

适用工程修复：qa-03 中 E、Space、Escape 短按不稳定。未改玩法、按键绑定、DawnSession 或文本输入规则。

原 Windows 路径只读取 GetAsyncKeyState 高位；按下与松开若都发生在两次 Update 之间，两个采样都为松开，OnPress 就丢失。现在在 GameStates.Initialize 为 KeyInput 绑定本地 MonoGame GameWindow.KeyDown/KeyUp，并缓存按下边沿。下一次 BeforeUpdate 暴露一次 OnPress；同帧查询不消费，下一帧清除。同一帧多次同键短按合并成一次。没有全局键盘 Hook 或新增依赖。

Hold 仍取本帧 Keyboard.GetState 的真实按住状态，完整短按不会被伪装成一帧 Hold。自动重复 KeyDown 在对应 KeyUp 前不制造第二个边沿。键盘状态差分仍作为无窗口事件平台的后备；已有 KeyIdentity 保持多键聚合语义，某个身份已被按住时按下其另一绑定键不会再次触发该身份。原有调用方继续用 OnPress/Hold，无需更改。

失焦清空待处理边沿、按住状态和身份，忽略后台按下；重新激活时已经按住的键不触发新动作，释放后恢复。重新绑定和游戏退出解除旧窗口事件订阅。事件写入和帧快照以同一锁协调，游戏逻辑在 Update 后读取本帧结果。

本轮静态检查了实际 MonoGame 程序集的 KeyDown/KeyUp 事件签名与本地 XML 的 buffered event 说明，git diff --check 无空白错误。新增 KeyManagerTests 的 10 个 CI 用例覆盖帧间 E/Space/Escape、重复、真实 Hold、同键重新按下、身份聚合、失焦及重新激活、状态后备。按与 Root 的构建互斥约定，本 Agent 未构建或运行这些新测试，须由 Root 统一构建并记录实际结果。

仍需 Root 实机验证：短按对话推进、交互与暂停；长按不重复触发；Alt+Tab 前后不残留操作；普通菜单身份绑定；中文输入法激活状态下的物理按键。此修复不关闭系统输入法，不声称已解决操作系统快捷键或输入法本身的行为。
