# STM32CubeMX 原地汉化架构重构计划方案

> **文档状态**：已评审待实施  
> **适用范围**：Java Agent 汉化内核（`agent/`）、翻译词典引擎（`translations.tsv`）、.NET 补丁管理器兼容性策略（`src/`）及自动化验证脚本（`scripts/`）

---

## 一、背景与重构目标

`STM32CubeMX-Chinese-Patcher` 已有稳定的用户群体，用户的核心体验预期是 **“一键打补丁后，打开 STM32CubeMX 即呈现直观、自然的中文界面，且随时可一键无损回退”**。

当前版本（v1.0.6）虽然在安装事务、文件冲突保护、UAC 提权和自动更新方面建立了扎实的外壳，但其内置 Java Agent 采用 **“双 1200ms 定时器轮询全窗口组件树 + 直接调用 `setText()` / `setTitle()` / `setHeaderValue()` 改写控件属性”** 的技术路线。由于 STM32CubeMX 内部没有统一的展示文本与业务数据隔离层，改写组件属性会持续触发业务逻辑耦合故障，迫使项目不断堆砌栈帧欺骗、按下瞬间切回英文、特定窗口黑名单和严格版本锁等脆弱补丁。

本次重构的目标是在**完全保留“一键原地中文界面”产品形态**的前提下，将 Java Agent 升级为 **“基于 Swing 原生扩展点的无损中文展示层架构”**，从根源上消除业务耦合缺陷与周期轮询闪烁，大幅降低后续适配新版 CubeMX 与扩充词库的维护成本。

### 核心设计铁律

1. **业务数据保留英文，中文仅参与展示与布局测量**：宿主控件的 `getText()`、`getActionCommand()`、`getTitleAt()`、`TableColumn.getHeaderValue()`、`TableColumn.getIdentifier()` 以及 `ComboBoxModel` / `TableModel` 始终保留原始英文值。
2. **每种控件选用最贴合的 Swing 原生展示扩展点**：标准标签、ST 按钮、菜单项走 `ComponentUI` 子类扩展（完整保留 `instanceof` 类型关系与浅色/深色主题配色）；表头与下拉列表走 `CellRenderer` 装饰。
3. **运行时能力检测与局部优雅降级**：任何单一适配器在未来新版 CubeMX 中若检测到目标类或方法签名变更，仅自动停用该局部适配器（回退显示英文），绝不阻塞 CubeMX 启动、绝不破坏工程配置与代码生成。

---

## 二、现架构病根与字节码实证诊断

通过对仓库代码及 STM32CubeMX（`STM32CubeMX.exe` 内嵌主包与 `plugins/*.jar` 共 18 个官方插件、内置 JRE 21）进行静态字节码分析与内存原型验证，已确认以下核心症结：

### 1. 宿主无统一国际化入口，且大量以 UI 文本充当业务键

- **缺乏全局 `ResourceBundle`**：主程序 `STM32CubeMX.exe` 的 `com/st/` 命名空间下 `.properties` 资源文件数量为 **0**；插件包内共 26 个 `.properties`，其中 24 个为 `Plugin.properties` 插件元数据、1 个为 `group.properties`，仅 `power.jar` 中的 `PCC.properties` 走 `ResourceBundle.getBundle()`。全量英文界面文案主要硬编码在字节码常量池中。
- **首页入口按钮直接对 `getText()` 做分支匹配**：`HomeNewTaskLinePanel.actionPerformed()` 与 `HomeUpdateMngrLinePanel` 并非读取 `ActionCommand`，而是直接对 `((JButton) event.getSource()).getText()` 执行 `switch` / 字符串比较（如 `"ACCESS TO MCU SELECTOR"`、`"CHECK FOR UPDATES"`、`"INSTALL / REMOVE"`）。因此单纯锁定 `setActionCommand()` 无法防故障，现版被迫在 `SwingTranslator.ButtonTranslation` 中监听按下状态临时切回英文，造成点击文字闪烁且在程序化 `doClick()` 或非按下态读取时仍有隐患。
- **主面板插件页签依赖子 `JLabel.getText()` 查找插件实例**：`MainPanel.updateViewsTabPane()` 使用 `new JLabel(pluginView.getName())` 构建页签头；`getSelectedPluginView()`、`getPluginView(int)`、`adjustPlacement()`、`getCurrentPluginName()` 及关闭工程事件链 `EventMxSystemCloseProject` 均通过读取该 `JLabel.getText()` 匹配插件名（失配返回 `null` 存在空指针风险），迫使现版注入隐藏 `OriginalPluginNameLabel` 并依赖 `StackWalker` 按调用栈返回不同文本。
- **表头文本与右键列显隐菜单双向耦合**：`com/st/` 下有 **259 个类**引用 `getColumn`。不仅 `TableColumn.getIdentifier()` 在未显式设置时会回退到 `headerValue`，`TableColumnManager` 与 `ExcelExport` 还直接读取 `getHeaderValue()`；更关键的是，`TableColumnManager.updatePopup()` 会读取右键菜单项 `checkBoxMenuItem.getText()` 并传入 `columnModel.getColumnIndex(name)`。无论直接改表头 `headerValue` 还是直接改菜单项 `text`，都会破坏列显隐管理或导出。
- **下拉框真实对象模型与现版兼容代码失配**：交叉选择器 `PriorMcuSearchUi` 实际使用的是 `JComboBox<McuVendor>`，默认首项为 `McuVendor(-1, "-- All vendors --")` 对象，而现版 `SelectorTextCompatibility` 用 `String` 比较 Model 元素且要求 `value instanceof String`，导致模拟单测通过但真机分支根本无法命中。

### 2. 双定时器全树轮询与黑盒二进制叠包构建

- **两套 1200ms EDT 周期扫描并存**：运行时 `CubeMxZhAgent`（120ms 事件防抖 + 1200ms 周期 Timer）与 `PluginTabCompatibility`（独立 1200ms 周期 Timer）同时在 AWT 事件派发线程（EDT）上递归遍历 `Window.getWindows()`，既导致新开窗口“先闪英文再跳中文”，也增加了与 `NewLibManagerDialog` 等同步持锁窗口的竞争风险。
- **Agent 核心类缺失源码**：`agent/src` 缺少 `CubeMxZhAgent.java` 与 `TranslationDictionary.java` 源码，`scripts/build-agent.ps1` 依赖先解包历史产物 `stm32cubemx-zh-agent.jar` 再覆盖新编译的 `.class`，存在严重的构建不可重现与维护黑盒问题。

### 3. 为何否决“全局拦截 `SwingUtilities2.drawString`”路线

经字节码核查，全局底层拦截 JDK `sun.swing.SwingUtilities2` 同样不可取：
- `STButtonUI.paintText()`、`STTabbedPaneUI`（经 `BasicGraphicsUtils`）以及 `clock.jar`（经 `SwingUtilities.computeStringWidth()`）调用 `SwingUtilities2` 时传入的 `JComponent` 参数均为 **`null`**，导致拦截层丧失区分普通控件与用户输入框的能力；
- 引脚封装图 `Package$GPin` 直接调用 `Graphics2D.drawString()` 绕过 `SwingUtilities2`；时钟树 `LabelUI` 存在测量宽度超过 `60` 后强制设为 `198` 的固定坐标逻辑；`<html>` 富文本走 `GlyphPainter` / `drawChars` 分词渲染，整句词典无法在底层绘图入口直接命中。

---

## 三、目标技术架构设计

新一代 Java Agent 采用 **“UI Delegate 子类适配 + 局部 CellRenderer 装饰 + 作用域词典引擎 + 事件驱动增量挂载”** 的混合展示层架构。

```mermaid
flowchart TD
    A["CubeMxZhAgent 启动入口 (premain)"] --> B["加载作用域词典 TranslationEngine"]
    A --> C["CubeMxCapabilities 运行时能力与主题检测"]
    C --> D["UiInstaller (L&F 监听 + 窗口/容器事件驱动)"]

    D --> E["ChineseLabelUI<br/>(继承 MetalLabelUI)"]
    D --> F["ChineseSTButtonUI / ChineseButtonUI<br/>(继承 STButtonUI / BasicButtonUI)"]
    D --> G["ChineseMenuItemUI 家族<br/>(菜单/复选菜单展示适配)"]
    D --> H["HeaderRendererAdapter<br/>(JTableHeader 渲染包装)"]
    D --> I["ListRendererAdapter<br/>(JComboBox / JList 渲染包装)"]
    D --> J["TabHeaderAdapter & BorderAdapter<br/>(普通页签头与 TitledBorder)"]

    E & F & G & H & I & J --> K["TranslationEngine.translate(TranslationContext, text)"]
    K --> L["1. 硬件标识符与可编辑控件保护"]
    L --> M["2. 作用域精确 / 规范化匹配"]
    M --> N["3. 预编译数字模板 {0} 与安全 HTML 节点替换"]
    N --> O["屏幕输出中文布局与像素<br/>宿主 Getter / Model 始终保持英文"]
```

### 1. 各控件展示层适配规范

| 控件类型 | 目标实现方式 | 保持不变的宿主业务属性 | 淘汰的旧补丁 / 解决的痛点 |
| :--- | :--- | :--- | :--- |
| 普通 `JLabel` | `ChineseLabelUI extends MetalLabelUI`，重写 `layoutCL()` 传入译文参与测量与绘制 | `label.getText()` | 零属性篡改；浅色/深色、启用/禁用像素与首选尺寸同原生中文标签完全一致 |
| 主界面插件页签 (`MainPanel`) | 直接复用页签头原有标题 `JLabel` 上的 `ChineseLabelUI` | `JLabel.getText()`、原容器子组件数量与结构 | **彻底删除** `OriginalPluginNameLabel`、隐藏零尺寸标签与 `StackWalker` |
| 选择器折叠栏 (`JXTaskPane`) | 复用 `STTaskPaneUI$STPaneBorder.configureLabel()` 内部展示 `JLabel` 的翻译能力（或专用 `TaskPaneAdapter`） | `taskPane.getTitle()` | **彻底删除** `CubeMxZhAgent` 中按类名反射调用 `JXTaskPane.setTitle` 的全树扫描 |
| ST 按钮与普通按钮 (`JButton` / `AbstractButton`) | `ChineseSTButtonUI extends STButtonUI`（回退为 `BasicButtonUI` 子类），重写 `paintText()` 用 `SwingUtilities.layoutCompoundLabel()` 重算中文文本矩形后交回 `super.paintText()` 绘制，并同步 `getPreferredSize()` | `getText()`、`getActionCommand()`、`ButtonModel` | **彻底删除** `ButtonTranslation` 按下切回英文机制；完美支持 `HomeNewTaskLinePanel` 的 `switch (button.getText())` 与 ST 深浅色状态配色 |
| 菜单与列显隐复选菜单 (`JMenu` / `JMenuItem` / `JCheckBoxMenuItem` / `JRadioButtonMenuItem`) | 对应 `MenuItemUI` 子类的文本测量与绘制适配 | `getText()`、`Action`、助记符键码 | 保证 `TableColumnManager.updatePopup()` 读取 `checkBoxMenuItem.getText()` 查找列索引 100% 正常 |
| 普通 `JTabbedPane`（无自定义 `tabComponent`） | `TabHeaderAdapter`：保留独立轻量中文标题展示组件，不改页签原始标题 | `tabs.getTitleAt(i)`、`tabs.indexOfTab(name)` | 保持按英文标题防重与查找兼容 |
| 表格表头 (`JTableHeader`) | `HeaderRendererAdapter`：包装实际生效的表头 `TableCellRenderer`；在渲染返回组件上设置当次绘制译文，严防共享 `JLabel` 实例译文残留、防递归重复包装、保留排序箭头图标 | `TableColumn.headerValue`、`TableColumn.identifier` | 保证 `getColumn("Name")`、`TableColumnManager` 列管理与 `ExcelExport` 导出全部正常 |
| 下拉框与列表 (`JComboBox` / `JList`) | `ListRendererAdapter`：包装 `ListCellRenderer`，在 `delegate.getListCellRendererComponent(...)` 完成对象格式化后翻译返回 `JLabel` 的展示文本 | `ComboBoxModel`、`ListModel`、选中业务对象（如 `McuVendor`） | 修复 `PriorMcuSearchUi` 厂商下拉框真机未命中问题，兼容任意对象模型 |
| HTML 富文本标签 (`<html>...</html>`) | 专用 HTML 展示适配（结合 `ChineseLabelUI` 维护与前景色/`updateUI` 同步的译文 `View` 缓存，不走全局通用替换） | `getText()` 原始 HTML 字符串 | 避免直接写 `BasicHTML.propertyKey` 在变色或 `updateUI()` 后丢失或破坏 ST 按钮配色 |
| 边框标题 (`TitledBorder`) | 局部边框标题适配（保留原引用或包装绘制，仅用于无业务读取的分组框） | 内部子组件状态 | 覆盖配置面板分组框标题 |
| 顶层窗口标题 (`JFrame` / `JDialog`) | 仅对安全白名单窗口设置标题，严格跳过 `NewLibManagerDialog` 等后台同步持锁对话框 | 对话框锁与生命周期 | 消除检查固件包更新时的界面锁死隐患 |
| 输入框、引脚图、时钟树数值、未授权表格数据列、内嵌浏览器 | **默认严格排除保护**（`JTextComponent`、`Package$GPin`、`javafx.web`、硬件参数 `JTable` 单元格默认不翻） | 全部用户输入、芯片引脚与工程参数 | 杜绝污染 `.ioc` 工程配置与生成代码 |

> **关键实现约束（主题切换兼容性）**：本机 CubeMX 并未引入 FlatLaf，浅色/深色主题均基于 `STLookAndFeel`（继承 `MetalLookAndFeel`）及紫色/深色色板切换，且宿主存在 `if (getUI() instanceof STTabbedPaneUI)` 等显式类型检查。因此：
> 1. 针对 ST 自定义 UI 必须采用**子类继承**而非无类型委托包装，确保 `instanceof` 判断成立；
> 2. 注册 `UIDefaults` 时必须监听 LookAndFeel 变化并基于当前 L&F 的 `getDefaults()` 动态挂载，避免用 `UIManager.put()` 写入高优先级开发者默认值而阻断宿主主题切换。

### 2. Agent 目录与纯源码构建结构

废除从旧二进制 JAR 解包叠加的构建方式，将全部源码与最小编译期 ST 类型声明纳入版本控制：

```text
agent/
  src/
    com/codex/cubemx/zh/
      CubeMxZhAgent.java              # 唯一 Premain 入口（兼容旧类名转发）与全局异常隔离
      AgentLogger.java                # 异步/轻量日志（~/.stm32cubemx/zh-agent.log）
      TranslationDictionary.java      # TSV v2 词典解析与预编译模板存储
      TranslationEngine.java          # 6 级匹配流水线、标识符保护与 HTML 安全替换
      TranslationContext.java         # 控件角色、窗口/容器作用域上下文提取
      UiInstaller.java                # L&F 监听、UIDefaults 注册与窗口/容器增量事件绑定
      compat/
        CubeMxCapabilities.java       # ST 类与方法签名运行时探测、局部降级开关
      ui/
        ChineseLabelUI.java           # JLabel 测量与绘制适配（含 HTML View 同步）
        ChineseButtonUI.java          # 标准 BasicButtonUI / MetalButtonUI 子类适配
        ChineseSTButtonUI.java        # STButtonUI 子类适配（可选能力模块）
        ChineseMenuItemUI.java        # JMenu / JMenuItem / CheckBox / Radio 菜单 UI 适配
        TabHeaderAdapter.java         # 普通 JTabbedPane 页签头适配
      renderer/
        HeaderRendererAdapter.java    # JTableHeader 表头渲染器安全包装
        ListRendererAdapter.java      # JComboBox / JList 渲染器安全包装
  stubs/
    com/st/microxplorer/...           # 仅用于 javac 编译期的最小 ST 公开签名存根（不打包进最终 JAR）
  test/
    com/codex/cubemx/zh/...           # 双重断言测试套件（断言屏幕像素/布局为中文 + Getter 为英文）
```

- **构建改进（`scripts/build-agent.ps1`）**：清空临时目录后，`javac --release 21` 同时编译 `agent/src`（以 `agent/stubs` 作为编译期 `-classpath` 依赖），打包时**仅将 `com/codex/cubemx/zh/**` 写入 `stm32cubemx-zh-agent.jar`**，既保证 100% 纯源码可重现构建，又绝不在发布产物中包含任何 ST 官方字节码。

### 3. 事件驱动挂载（移除双 1200ms 周期 Timer）

1. **启动与主题监听**：在 EDT 初始化时检测当前 `UIManager.getLookAndFeel()`，注入匹配的 UI Delegate 映射，并挂载 `UIManager.addPropertyChangeListener` 在主题（浅色/深色）切换后自动重绑。
2. **窗口与容器增量监听**：通过单个 `Toolkit.getDefaultToolkit().addAWTEventListener`（仅监听 `WINDOW_EVENT_MASK | CONTAINER_EVENT_MASK`）：
   - 当 `WindowEvent.WINDOW_OPENED` 触发时，对该窗口执行一次性的组件树初始化（为已有控件刷新 `updateUI` 或包裹表头/下拉框 `Renderer`）；
   - 当 `ContainerEvent.COMPONENT_ADDED` 触发时，仅对**新增子树**做增量 `Renderer` / 页签头绑定（合并进单次 `SwingUtilities.invokeLater` 批处理，无需 1200ms 全量定时器）；
   - 当窗口 `WINDOW_CLOSED` 时清理引用，防止内存泄漏。

---

## 四、作用域词典引擎设计（Dictionary Engine v2）

### 1. 向下兼容的四列 TSV 格式

保留 `src/STM32CubeMX.ChinesePatcher/Resources/Payload/translations.tsv` 的 UTF-8 TSV 载体，兼容现有两列词条，同时扩展可选的第 3 列（作用域 `scope`）与第 4 列（匹配模式 `mode`）：

```tsv
# Format: English<TAB>Chinese[<TAB>Scope[<TAB>Mode]]
# Scope: global (default) | menu | button | tab | table-header | list-item | border | home | mcu-selector | package-manager | project-manager | pinout-config
# Mode:  exact (default) | normalized | template | html

Clock Configuration	时钟配置	tab	exact
ACCESS TO MCU SELECTOR	打开 MCU 选择器	home	exact
Package	封装	mcu-selector	exact
Package	软件包	package-manager	exact
Reset	重置	button	exact
Reset	复位	pinout-config	exact
Examples List: {0} item	示例列表：{0} 项	example-selector	template
Examples List: {0} items	示例列表：{0} 项	example-selector	template
Examples List: {0} item (No Match)	示例列表：{0} 项（无匹配）	example-selector	template
Matching ST candidates ({0})	匹配的 ST 候选型号（{0}）	cross-selector	template
```

### 2. 六级确定性匹配优先级

1. **受保护对象与硬件标识符快速放行**：
   - 直接跳过 `JTextComponent`（输入框/代码区）、密码框及显式打标跳过组件；
   - 自动识别并保护芯片型号（如 `STM32F103C8T6`）、引脚与复用信号（如 `PA0-WKUP`、`USART1_TX`）、HAL/寄存器宏（含下划线的全大写标识符如 `GPIO_MODE_OUTPUT_PP`、`RCC_APB2ENR`）、纯数值/频率单位（如 `72 MHz`、`0x08000000`）及文件路径。
2. **当前界面区域 / 控件角色作用域精确匹配**（解决 `Package`、`Reset`、`Light`、`Medium`、`Output` 等短词在不同界面的歧义）。
3. **当前作用域规范化匹配**：剥离首尾排版空白及常见尾随标点（如 `:`、`...`）查询词典，命中后按原格式拼回空白与标点。
4. **当前作用域预编译模板匹配**：词典加载期将 `{0}`、`{1}`（或兼容旧 `{count}`）预编译为仅匹配安全数字/短令牌的受限模式，彻底替代散落在 Java 代码中的硬编码正则表达式。
5. **无歧义全局词条匹配**：对未指定作用域的通用词条匹配（审计现有 62 条长度 `<=6` 的短英文词条，将有歧义短词逐步迁入具体 `scope`）。
6. **安全 HTML 翻译与原文回退**：对 `<html>` 文本优先尝试整段精确匹配；未命中时仅提取标签间的安全纯文本片段走上述规则翻译，完整保留原有 HTML 标签、属性、换行与链接样式；仍未命中则无损返回英文原文。

---

## 五、.NET 补丁管理器与版本兼容策略升级

### 1. 从“硬白名单阻断”升级为“能力检测 + 分级放行”

重构后的 Agent 不再反射篡改 ST 业务私有字段，版本耦合面大幅缩小。同步升级 `CubeMxCompatibility.cs`、`MainViewModel.cs` 与 `PatchService.cs`：

| 兼容级别 | 判定条件 | 补丁管理器界面与后台行为 |
| :--- | :--- | :--- |
| **已验证兼容 (`Verified`)** | CubeMX 版本在已验证列表内，且内置 JRE >= 21 | 绿色正常提示，直接允许一键汉化与回退 |
| **未验证可启用 (`UnverifiedAllowed`)** | 内置 JRE >= 21、启动文件无外部冲突，但 CubeMX 为尚未录入的新版本（如未来 `6.20.x`） | 琥珀色提示“当前版本尚未经过完整人工回归，已启用安全降级保护，如遇异常可随时一键回退”，**允许用户点击启用汉化** |
| **阻止启用 (`Blocked`)** | 内置 JRE < 21、检测到非本工具管理的外部 `-javaagent` 冲突、或 CubeMX 正在运行 | 禁用汉化并给出明确原因；若已安装本工具补丁，**始终保留一键回退能力** |

### 2. Agent 运行时能力自检（`CubeMxCapabilities`）

- Agent 启动时探测 `com.st.microxplorer.stobjectsui.STButtonUI`、`STLookAndFeel` 等可选扩展点的类与目标方法签名：
  - 签名匹配：启用 `ChineseSTButtonUI` 等深度适配器；
  - 签名变更或未来新版引入未知 LookAndFeel（如切换至 FlatLaf）：记录诊断日志到 `~/.stm32cubemx/zh-agent.log`，自动降级为仅启用标准 Swing 适配器与安全的 Renderer 包装，确保主程序零崩溃。
- `premain` 与所有 EDT 回调统一包裹顶层 `Throwable` 隔离保护，任何未预期异常仅自动熔断对应适配器并记录日志，绝不阻断 CubeMX 主进程启动。

---

## 六、测试体系与真机验收矩阵

### 1. 单元测试断言准则升级

重构 `agent/test/com/codex/cubemx/zh/PluginTabCompatibilityTest.java` 及新增测试套件，将旧测试中“断言 `button.getText()` 或 `column.getHeaderValue()` 被改成中文”的反向断言，统一升级为**双重契约断言**：

1. **宿主视角断言**：`getText()`、`getActionCommand()`、`getTitleAt()`、`getHeaderValue()`、`getIdentifier()`、`ComboBoxModel.getSelectedItem()` **必须始终等于原始英文对象/字符串**；
2. **用户视角断言**：组件渲染到 `BufferedImage` 的像素输出（或 `ComponentUI` / `CellRenderer` 计算出的绘制文本与 `getPreferredSize()` 尺寸）**必须等于目标中文效果**。

### 2. 核心交互回归矩阵

| 验证模块 | 关键验收项 |
| :--- | :--- |
| **首页入口** | 5 个新建/选择器入口与更新按钮均显示中文；点击及 `doClick()` 均能准确打开对应选择器窗口 |
| **主界面插件页签** | `Pinout & Configuration`、`Clock Configuration`、`Project Manager`、`Tools` 显示中文；来回切页、调整布局、关闭工程（`EventMxSystemCloseProject`）零异常 |
| **MCU / 开发板 / 示例选择器** | 表头显示中文；右键列显隐菜单显示中文且勾选隐藏/恢复列、点击排序、Excel 导出全部正常；左侧 `JXTaskPane` 筛选组标题显示中文 |
| **厂商与对象下拉框** | 使用真实 `McuVendor(-1, "-- All vendors --")` 对象模型验证，下拉展示中文且筛选逻辑正常 |
| **软件包管理器** | 打开 `Manage embedded software packages` 并执行在线/本地检查更新期间，界面无卡死、无锁竞争阻塞 |
| **主题与高分屏缩放** | 浅色主题与深色主题（Dark Theme）切换后中文与配色均正常；Windows 100%、125%、150%、200% DPI 缩放下无异常截断或重叠 |
| **工程生成一致性** | 同一 `.ioc` 工程在启用汉化与未汉化状态下执行配置保存及 `GENERATE CODE`，产出的 `.ioc` 与 C 源码文件完全一致 |

---

## 七、六阶段渐进式实施路线图

为保障现有用户平滑过渡，采用“逐类迁移、每步可测、随时可发版”的六阶段推进顺序；每用新适配器接管一类控件，立即从旧扫描器中移除该类控件的属性改写逻辑：

### 阶段一：工程清债与纯源码构建基线
- 还原并整理 `CubeMxZhAgent.java` 与 `TranslationDictionary.java` 完整源码至 `agent/src`，保持 `CubeMxZhCompatibilityAgent` 入口兼容；
- 收拢合并现有的两套 1200ms Timer 为单一可控调度入口；
- 改造 `scripts/build-agent.ps1` 实现从空目录纯源码构建（彻底移除 `jar --extract` 解包旧二进制 JAR 逻辑），确保现有 136 项 .NET 测试与 Java 回归测试全部通过。

### 阶段二：核心高耦合控件切换至 UI Delegate（样板攻坚）
- 引入 `agent/stubs` 最小编译存根与 `CubeMxCapabilities` 能力探测；
- 实现 `ChineseLabelUI` 与 `ChineseSTButtonUI`（含 `BasicButtonUI` 回退），接管普通标签、首页入口按钮、主面板插件页签标题与 `JXTaskPane` 标题；
- **清理旧补丁**：删除 `SwingTranslator.ButtonTranslation`、`PluginTabCompatibility.OriginalPluginNameLabel`、`StackWalker` 调用栈判断及 `JXTaskPane` 反射改写逻辑。

### 阶段三：菜单、表头与下拉框 Renderer 无损化
- 实现 `ChineseMenuItemUI` 家族、`HeaderRendererAdapter` 与 `ListRendererAdapter`；
- 停止修改 `TableColumn.headerValue` 与 `JMenuItem.setText`，修复表格列管理/导出耦合及 `McuVendor` 下拉框漏翻问题，精简整合 `SelectorTextCompatibility`。

### 阶段四：全面事件驱动化（废除周期轮询）
- 在 `UiInstaller` 中完善 LookAndFeel 切换监听与 `WINDOW_OPENED` / `COMPONENT_ADDED` 增量批处理挂载；
- 彻底移除 1200ms 全窗口周期扫描 Timer，解决弹窗先闪英文再变中文的问题并降低 EDT 开销。

### 阶段五：作用域词典引擎 v2 与高频词库扩充
- 落地四列 TSV 解析、6 级匹配流水线、硬件标识符保护器、预编译 `{0}` 数字模板与安全 HTML 文本节点翻译；
- 审计并收敛现有 351 条词条中的短词作用域，结合本机 CubeMX 常见菜单、外设配置分类与工程管理面板系统性扩充高质量双语词条。

### 阶段六：放宽版本限制与发布验收
- 更新 `CubeMxCompatibility.cs`、`MainViewModel.cs`、`PatchService.cs` 及对应单元测试，支持未验证新版 CubeMX 在风险提示下启用汉化（`UnverifiedAllowed`）；
- 扩展 `scripts/verify-cubemx-compatibility.ps1` 自动化验证项，更新 `README.md` 兼容性与架构说明，完成新版本打包校验。
