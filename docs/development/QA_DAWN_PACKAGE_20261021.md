# QA04/QA05 独立包实测边界

QA04为干净ebae599，QA05为干净4022f39，均由scripts/package-dawn.ps1生成self-contained win-x64、31固定着色器，源包无玩家资料或编译器。源包和实际运行QA副本分开。

QA04实际压缩为dawn-qa04-20261021-smoke.zip（84574388字节）、解压至qa04-extracted。执行原Start-Dawn.cmd，PATH仅Windows目录、DOTNET_ROOT指向不存在的测试路径、禁全局多层查找、清空AURA_MGFXC_DLL和观察器。实际hostfxr/coreclr模块位于解压包；菜单、新游戏、对白、拾书、X正常保存、再启动继续均成功，退出0/stderr空。新档ed66f6a770eb4fd299e31bff9e4a315b、normal非fixture，书保留，18世界文件。证明本机不需全局工具启动，不宣称另一台无SDK电脑通过。

QA05源包未运行，保持清洁。独立复制qa05-real-resume中放入上午普通档92b2ae3c9d76487d81fd87db97ad5767及对应世界，只复制不改值。哈希记录qa05-resume-source.json；原档未变。实际默认Release继续玄黄、步行回渡口、互动结局及家园回顾、背包图标子集目检通过；0,0/HP19、完成和消费标志保持，正常X退出0/stderr空。未启用Debug观察器、开发节点或赠品；但这是完成档继续，不能声称Release从开场通关。

新物品图标的背包实际子集含铜板、石料、工具、木、铜刃、矿、电池、翼、石刃、书/钥，文字计数与按钮可见。24个全部种类、1920、配方图标、灵泉/起飞台、木箱按钮修正仍待GUI；有限批次/修理/调校/背压也仍待。只有对应范围可记通过。完整体验、独立机器/GPU/DPI、展示终稿与人工Review未完成。

构建日志qa-presentation-debug/release-build/tests-20261021.log，各203/203。package-info保存实际提交/dirtySource=false。QA包/运行资料/日志位于忽略的artifacts/dawn，不提交或自动发布。
