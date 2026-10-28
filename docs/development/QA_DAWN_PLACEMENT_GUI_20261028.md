# 放置反馈与说明板点击穿透回归

2026-10-28，关联Issue #11 / Draft PR #12。用户追加授权使用本窗口剩余额度，电脑仍空闲。本次不继续盲跑普通战斗；使用独立`dawn.flight_ready`开发夹具，Debug、观察暂停关闭。普通e70bb…存档未作为输入，不合正式主线。

## 实际初态及几何反馈

工具为自包含Studio QA03。初始游戏输出为66ce587旧Debug构建，stamp明确显示该版本；本条不把当前源码HEAD当初始二进制身份。会话`20261028-034911-5fdd0536509a4fb6bbc7f229dd0a2c79`，PID4576，SaveId `580530fa26a744acaf64730d5cea9192`，位置(27,0)/HP100、5装置、原木8。

真实制作一木箱，木8→3，新增实例`dawn.chest/5`；没有改档或通过命令赠物。以下每个拒绝后箱1/同实例、装置5保持：

| 操作 | 实际结果与证据 |
| --- | --- |
| 点击约(31,0)占地 | 预览与Toast均说明建筑中心距离不得超4格；[画面](evidence/20261028/placement/distance-rejected.png)、[状态](evidence/20261028/placement/distance-rejected-state.json) |
| 点击人物当前附近占地 | 预览与Toast均提示人物挡住占地/周边；[画面](evidence/20261028/placement/player-rejected.png)、[状态](evidence/20261028/placement/player-rejected-state.json) |
| 右键取消 | 回World、木箱实例仍在，没有顺带移动 |
| 真正右键走到岛缘(33.249977,-0.375)，点击(35,-1) | 距离内但占地不完整，提示避开虚空/障碍/未解封区域；[画面](evidence/20261028/placement/ground-rejected.png)、[状态](evidence/20261028/placement/ground-rejected-state.json) |
| 点击合法(30,-1) | 装置5→6，背包箱1→0；世界ID`dawn.placed.1`、EquipmentInstanceId仍`dawn.chest/5`，真实打开设备面板；[画面](evidence/20261028/placement/placed-device.png)、[状态](evidence/20261028/placement/placed-state.json) |
| 拆回 | 装置回5，原实例返包，没有复制实例 |

这是三类说明的GUI验收，不替代既有6项精确几何边界测试；没有用桌面缩放图宣称原生字体或不同DPI通过。

## 新发现：说明板会把点击交给世界

同位置再次摆放，真实点击说明板内的窗口相对坐标(435,416)，竟在文字背后的世界(33,3)放下木箱：装置5→6、箱1→0、进入设备页。[复现画面](evidence/20261028/placement/panel-click-through-before.png)与[状态](evidence/20261028/placement/panel-click-state.json)保留。说明板只有绘制Box，没有对应输入HitArea；不是放置几何、库存或伤害错误。

最小候选修复`11d0be4a0bb356e8007b0e7046bab9153c26f08b`：`DawnSession.PlacementPreview.cs`为同一350/565/660/60说明矩形注册空动作HitArea，消费输入；不改4格、地图、占地、材料、实例或其余操作规则。UI改动以真实输入回归为主，未新增镜像实现的单元测试。

## 真实重建、恢复与对照

先拆回误放箱，随后在QA03启用增量构建，点击保存并快速重启。旧会话退出0，新stamp为干净11d0be4、03:56:27 UTC构建。新会话`20261028-035628-801bda5be37c4072b1683672b7d06e5d`、PID12192，仍同SaveId、原位置、木3、同一箱/5和5装置；[恢复状态](evidence/20261028/placement/restored-state.json)。没有回到flight_ready初态或补回8木。

- 再进入摆放，在同(435,416)点击说明板：仍Placement、装置5、箱1/同实例，[画面](evidence/20261028/placement/panel-blocked-after.png)、[状态](evidence/20261028/placement/panel-blocked-state.json)。
- 再点正常世界(30,-1)：真实放置成功，装置6、箱0，实例/5保持；[画面](evidence/20261028/placement/valid-after-fix.png)、[状态](evidence/20261028/placement/valid-after-fix-state.json)。这是避免“禁掉全部点击也算修好”的反例检查。
- 最后保存并停止退出0，[画面](evidence/20261028/placement/exit-summary.png)、[末帧](evidence/20261028/placement/exited-state.json)。工具随后X关闭；本任务游戏/工具/构建节点与准确登记守护均清理。守护由协调者在目标退出后关闭，没有冒记自然结束。

## 方法观察与未测

首次按所有会话目录名字排序取“最新”误选runtime-qa前缀目录，字段为null；未据此修改产品。改按实际PID、报告时间不早于进程启动时间核唯一会话，再读取状态。静态阅读也曾因PlacementView中InstanceId命名怀疑世界ID串错；追查构造链和真实设备页证明它在该记录中承载世界ID，没有为命名疑虑改正确逻辑。

纯领域测试通过不覆盖UI说明区域点击穿透。改进应把说明区/空操作区列入负向输入测试，用同一SaveId、实例与位置做修复前后对照，并保留正常操作反例；本轮仅一个案例，不计算效率提高或错误率。

本机工作台Debug构建成功并启动修复版，远端代码11d0be4的检查为40629609243，完成状态另见最新检查点。不得沿用78a9f82旧CI结果证明修复通过。此时未重新封普通游戏包，QA13不含该修复；Release实机/1920同板点击、右键/拖动全组合、其他尺寸/DPI及人工Review仍待。预检独显41°C、RAM约4.21GiB；CPU/Intel/SSD温度未知，无关机/风扇/电源/启动项修改。
