# 第五步 · Addressables（当前实现）

本节更新于 2026-12-29。下方第四步内容保留为历史记录；其中模拟延迟参数已被本阶段替换。

- ShopProduct 使用 AssetReferenceSprite iconReference，10 个商品配置已迁移。
- AddressableIconService 通过 LoadAssetAsync<Sprite> + UniTask 等待真实资源；IconLease 明确显示使用权。
- ProductCardView、ProductDetailView、InventoryCellView、InventoryView 详情统一异步绑定、占位、失败重试、独立取消和身份校验。
- 同次 OpenUI → CloseUI 共享已完成/未完成加载；切页不清缓存，整套 UI 关闭后清理。
- LocalQueryService 只读真实内存商品/库存，删除模拟 Delay 和失败计数；加载时间由图标及格子预制体实际读取决定。
- InventoryCell.prefab 通过 Addressables 加载一次，普通 Instantiate 建虚拟格子池；回收 Clear + 隐藏，整套 UI 关闭销毁克隆后释放预制体句柄。
- 本地组 Shop Icons Local / Shop UI Local，标签 shop-icons / shop-ui。保留原有实验组，DisableCatalogUpdateOnStartup=true。
- 本地内容构建成功，编辑器保留 Use Existing Build。Windows x64 Player 构建成功（0 errors / 0 warnings），位置 Builds/Stage5/BagSystem.exe。

实际包运行：商城 10 次加载供 11 处显示共享；背包切入后仍 10 次加载；格子预制体 1 次加载、25 个可见实例。8 轮切页和选择没有增加实际加载或格子数。整套 UI 关闭后图标 10/10 加载/释放，克隆归零后预制体 1/1。加载中关闭的后续检查累计 22/22 加载/释放，缓存与使用权归零。错误资源键显示占位/重试并释放失败句柄。

独立内存业务验证：充值 100 → 买 3 瓶 → 用 1 瓶，余额 70、药水 2、生命 70。未向正式进度注入验证数据。最终场景恢复 exchange-save.json、退出 Play、保存且未脏。10 个配置校验通过，Missing Script=0，UI 预制体商品图片直接引用=0，Catalog 商品图片直接依赖=0。

验证边界：Player 已启动并生成启动日志，独立 Player 的商城/背包可视交互未完成验收；Use Existing Build 实际包路径已验收。未采集 Addressables Profiler 模块，不以总内存变化判断泄漏。应用退出停止 PlayerLoop 时的未完成加载只能随进程终止回收；常规 CloseUI 的完成后显式释放已验证。

使用：SampleScene → Play → 商城/背包。改图标、分组或预制体后先重建 Addressables 内容。真实资源本地读取很快时，不会人为延长加载提示。

---

# 商城与背包系统 · 第四步（UniTask）

打开 `Assets/Scenes/SampleScene.unity`，点击 Play。场景默认显示主界面。

完整入口预制体：`Assets/UISystem/Prefabs/ExchangeApplication.prefab`。
背包格子预制体：`Assets/UISystem/Prefabs/Shop/InventoryCell.prefab`。
商品配置沿用：`Assets/UISystem/Data/ShopCatalog.asset`。
旧 `ShopScreen.prefab` 保留作历史界面参考；完整运行入口使用 ExchangeApplication，不再单独运行旧入口。

## 使用

- 顶栏切换主界面、商城、背包；余额旁的加号打开模拟充值。
- 充值支持 100、500、1,000 和自定义正整数，显示充值前后余额。
- 商城选择分类和商品，调整数量，确认购买后扣款并入包。
- 背包按分类统计非空格数；全部物品显示完整容量，包括不可选的空位。
- 背包按稳定 SlotId 选中、显示单格数量；生命药水可以使用，材料、装备及其他未配置效果的物品只展示详情。
- Esc 或顶栏关闭键：先关闭最上层弹窗，再返回主界面，最后保存并隐藏 UI。
- 应用节点保持存活。其他入口可调用 `ShopBootstrap.OpenUI()` 重新打开同一份状态。

首次无存档：余额 0、背包容量 40、空背包、生命值 50/100。概念图中的 1,280、10/40 等未写入玩家状态。

## 生命周期和数据

`Canvas/ExchangeApplication` 是常驻装配节点，挂载 ShopBootstrap、WindowManager、ConfirmDialogView。
`UIRoot/DesignRoot` 保存 1920×1080 的可编辑界面，各文字、图片、按钮分别制作。

ShopBootstrap 先通过 LocalSaveService 恢复数据，再创建唯一 EconomyService 与各 Presenter。
页面显示时订阅业务通知并发起异步只读查询；离开时解绑并取消页面会话。成功提交只触发一次 StateChanged。
应用层只有一个保存订阅者；各 Presenter 只负责更新对应 View。

充值层与确认层均有输入遮罩。CanvasGroup 禁用底层控件，并把 EventSystem 焦点移到最上层。
返回先关确认层，其次充值层；确认回调在执行前清除，结果弹窗不会再次提交。

## 存档

默认位置：`Application.persistentDataPath/exchange-save.json`。
当前 Windows 项目通常位于：`%USERPROFILE%/AppData/LocalLow/DefaultCompany/BagSystem/exchange-save.json`。

DTO 使用 JsonUtility 字段序列化，保存版本、long 余额、容量、生命值与上限、SlotId、ProductId 和数量。
恢复通过映射创建状态，不调用充值、购买、使用来重放数据。
保存使用同目录临时文件和原子替换；损坏格式、未知商品、重复 ID、非法数量等会报告失败并保留原文件。
恢复失败时停止开放业务页面，避免用初始进度覆盖旧档。
写入失败显示“进度未保存”，关闭 UI 时保存失败会保持界面打开，排除问题后可重试。

## 列表复用

商城保留 ProductCardView 实例，分类切换清除旧绑定和选中态后重新绑定。
背包固定 5 列，格子 150×150，横向间距 28、行间距 16。
VirtualGridView 用完整数据量计算内容高度，只创建可见行和缓冲行。
离屏格子进入内部 Stack 池，清除旧 SlotId、回调、图标、数量和选中态；再次显示时绑定当前索引。
分类切换返回顶部；归零删除后限制滚动位置，并优先保留原 SlotId 选中。

## 验证记录 · 2026-12-03

Unity 2022.3.46f1c1，Kitwright 编辑器装配与运行检查。

1. 隔离验证存档从 0 开始：充值 750 → 买 3 瓶药 → 余额 720 → 使用 1 瓶 → 余 2 瓶、生命 70/100。
2. 退出并重新进入 Play Mode，恢复余额 720、数量 2、生命 70/100、容量 40 和相同 SlotId。
3. 反复切换 8 轮页面与充值开关后确认一次，未重复提交；购买取消不改数据，结果弹窗确认不再扣款。
4. 空值、0、负数、非数字、小数、超出 int 范围的充值输入禁用确认。余额溢出返回 BalanceLimit；满血用药返回 FullHealth 且不扣物品。
5. 坏 JSON 和未知 ProductId 均拒绝恢复及覆盖，读回原文件保持不变。
6. 独占锁定隔离存档后提交，业务余额在内存增加，界面明确提示未保存，磁盘保留旧值；解除占用后关闭重试保存成功。隐藏再打开仍是同一 EconomyService。
7. 独立 1,000 格数据：顶部创建 25 格，滚动过程最多 35 格；完整高度 33,184；290 次图标、数量和点击对应检查错项 0。移除一格后 SlotId 选择保持，空位不可选，材料禁用使用，切类回顶部。该数据未注入正常背包，正常容量仍为 40。
8. 同样 32 次分类切换（8 轮 全部/消耗品/装备/材料）：按原 RenderProducts 算法在隔离对象上重放，创建 160 张、切换期间销毁 156 张、最终留 4 张；当前池额外创建 0 张，保留原 10 张。旧值是原算法重放计数，不是改造前历史 Profiler 抓取；未宣称 GC 或帧率收益。
9. 1920×1080、1600×1200、2560×1080：每种尺寸检查 35 个固定操作按钮，无屏外按钮；背包截图检查图标、详情、数量和使用按钮。滚动区离屏商品按裁剪和滚动处理，不算固定按钮越界。
10. 最终场景与预制体通过 Unity API 读回：无 Missing Script、项目脚本序列化对象引用无空值，正式存档文件名一致，场景已保存。

截图中的余额和库存来自独立开发验证档，正式入口没有预装这些示例数据。
未执行独立 Player 构建、真机、触屏或跨平台存档验证。弹窗使用深色遮罩，未添加实时模糊后处理。

## 界面与资源

复用现有 Texture 的背景、九宫格面板、按钮、图标和物品素材；新增单张白色圆角条 `05_decoration/health_fill.png` 用于生命条着色与宽度变化。
CanvasScaler 使用 Expand，中心设计区保持比例，4:3 和较宽画幅用深色外围留边，避免关键操作被裁掉。
沿用项目已有 `ShopChinese SDF` 字体，未新增字体来源。

## 收尾说明

正式场景和预制体已恢复 exchange-save.json，Unity 停在编辑模式，编译无错误或警告。正式入口已实际运行读回初始余额 0、空背包、生命 50/100。

临时坏档样本仍留在 Assets/UISystem/Stage3Verification~/（corrupt-save.json、unknown-product-save.json）。该目录以 ~ 结尾，Unity 忽略它，不参与运行或构建。文件工具在已有授权下仍返回 EPERM；Kitwright 删除工具也不接受这个忽略目录。本次未继续扩大权限。独立验证存档 exchange-development-validation.json 保留在 persistentDataPath，正式入口不读取它。


## 第四步实现与验证

已在 `D:\unity\BagSystem` 实现，入口为 `Assets/Scenes/SampleScene.unity`。

## 已完成

- 接入并固定 UniTask **2.5.10**，锁定提交 `7c0f199fe0d3fc528024488ccd671e6c7b27745b`。
- 新增 `LocalQueryService`，等待后读取真实商品配置和当前库存；图标延迟返回原有 Sprite。
- 商城、背包增加加载、成功、空结果、失败及页内重试；共用弹窗提供“重试 / 关闭”。
- Presenter 按页面会话取消，每次切类、刷新生成新请求版本；旧结果、旧错误、旧 finally 均不能覆盖新状态。
- 使用实时计时区分超时与主动取消；任务入口观察异常，重试创建新任务。
- 格子重新绑定、回收、隐藏和销毁时取消图标请求；同时核对绑定版本、SlotId 和 ProductId。
- 查询期间的业务变更使旧请求失效；购买、使用、充值仍通过原有同步 EconomyService 提交。
- 加载时禁止购买、使用和数量操作；导航、分类、关闭保持可用。CanvasGroup 仍由 WindowManager 管理。
- 保留列表池化、刷新滚动位置和同一格的使用数量；新请求会关闭自己旧的查询错误弹窗，保留交易和充值弹窗。

## 在 Unity 中试用

1. 打开 SampleScene，选中 `Canvas/ExchangeApplication`，查看 `ShopBootstrap > Query Simulation`。
2. 点击 Play，再打开商城或背包。
3. 默认全部分类等待 1500 ms，消耗品 200 ms，装备 400 ms，材料 600 ms；图标等待 200 ms，查询超时为 3000 ms。
4. 将 `Shop Failures Remaining` 或 `Inventory Failures Remaining` 设为 1，再切换分类，观察失败和重试。计数在请求发起时消耗，取消也不会返还该计数。
5. 将某分类延迟设为大于查询超时，切到该类，观察超时提示；调回延迟或提高超时后点击重试。
6. 关闭 `Enabled` 可去掉模拟延迟和失败；查询仍读取现有真实配置、余额和库存。

在 Play Mode 中调整这些值只影响当前运行。正式场景已经恢复 `exchange-save.json`，默认失败计数为 0。

## 验证记录 · 2026-12-12

环境：Unity 2022.3.46f1c1，通过已打开的 KitWright 实际执行页面和业务流程。所有交易验证使用独立存档，未把验证余额或物品写入正式进度。

| 检查 | 观察结果 |
|---|---|
| 全部 1500 ms 后立即切到消耗品 200 ms | 最终显示 4 件消耗品；旧全部请求不会覆盖它 |
| 旧请求取消，新请求仍等待 2000 ms | 新页面保持加载，购买仍不可用 |
| 商城、背包切页并重新打开 | 新会话显示当前分类；旧查询及其错误不更新页面 |
| 模拟失败 | 两个页面显示失败及重试；弹窗重试、页内重试均恢复 |
| 实时超时 | 商城和背包显示独立超时提示；Time.timeScale=0 时商城超时仍生效 |
| 主动关闭带失败标记的查询 | 取消静默，主界面不出现过期错误 |
| 查询与充值层、结果弹窗叠加 | 查询完成后页面输入组仍为不可交互；关闭顶层后恢复 |
| 空库存 | 全部分类显示 Empty 和 40 格容量；空分类不允许使用 |
| 购买、使用和状态刷新 | 买 3 瓶药后使用 2 瓶，生命由 50 到 90、剩 1 瓶；同一 SlotId 保持 |
| 同格数量与滚动保持 | 选用 2 件后充值刷新仍为 2；背包偏移 662、商城偏移 100 在刷新后保持 |
| 旧错误弹窗后发生 StateChanged | 旧查询错误弹窗关闭，新请求正常恢复 |
| 快速滚动复用 | 40 格中填入 31 个真实业务生成的非空格，反复跳转后检查 25 个可见格，图标、数量、SlotId 错配 0；累计创建 35 个格子 |
| 同一格慢剑图标后绑定快盾图标 | 最终 SlotId 为新格，Sprite 为盾；Clear 后图标为空且关闭 |
| 关闭模拟开关 | 查询同步完成，仍显示真实库存并能提交购买 |
| 存档恢复 | 重进 Play Mode 后读回余额 94624、药水 6、生命 90、31 个非空格和原 SlotId |
| 控制台 | 本次运行检查末尾的错误和警告缓存均为空 |

截图中的余额、物品来自独立验证进度：

- 商城加载状态：随本次聊天交付的 shop-loading.png。
- 商城失败与页内重试：随本次聊天交付的 shop-failed.png。
- 背包滚动列表：随本次聊天交付的 inventory.png。

验证过程中，隔离存档的原子替换有时返回“文件正由其他进程使用”。既有保存逻辑显示“进度未保存”，保存失败时保持 UI 打开。后续保存及退出时成功写入，重进 Play Mode 已读回最新验证进度。没有修改 LocalSaveService，也没有据此宣称文件占用原因已经定位或修复。

本次没有新增测试文件，没有执行独立 Player 构建、真机或跨平台验证。截图检查覆盖当前 16:9 编辑器画面。

## 代码入口

- `Services/LocalQueryService.cs`：模拟参数、商品/库存查询和图标读取。
- `Presentation/ShopPresenter.cs`、`InventoryPresenter.cs`：页面会话、请求版本、异常和重试。
- `Views/ShopView.cs`、`InventoryView.cs`：查询状态和操作按钮。
- `Views/InventoryCellView.cs`：图标取消和绑定身份。
- `Views/VirtualGridView.cs`：保持池化，支持刷新恢复滚动偏移。
- `Views/ConfirmDialogView.cs`：重试标签和查询弹窗归属。
- `ShopBootstrap.cs`：装配唯一查询服务，与现有业务服务共享同一 PlayerState。

取消令牌用来停止等待。请求版本防止旧请求更新界面。格子绑定版本防止复用后串图。购买已经同步提交后，取消读取不能撤回扣款或入库。

最终读回：正式 exchange-save.json 的余额为 480、非空格 4、生命 100；查询状态和重试引用有效，Missing Script 为 0。Unity 已退出 Play Mode。本次 Stage4Verification~ 临时目录已清理，截图随聊天交付。
