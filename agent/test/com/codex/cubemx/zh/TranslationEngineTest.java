package com.codex.cubemx.zh;

import com.st.microxplorer.plugins.updater.gui.NewLibManagerDialog;
import java.awt.GraphicsEnvironment;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import javax.swing.CellRendererPane;
import javax.swing.DefaultListCellRenderer;
import javax.swing.JButton;
import javax.swing.JComboBox;
import javax.swing.JEditorPane;
import javax.swing.JFrame;
import javax.swing.JLabel;
import javax.swing.JList;
import javax.swing.JMenu;
import javax.swing.JMenuItem;
import javax.swing.JPanel;
import javax.swing.JPasswordField;
import javax.swing.JPopupMenu;
import javax.swing.JRadioButtonMenuItem;
import javax.swing.JScrollPane;
import javax.swing.JTabbedPane;
import javax.swing.JTable;
import javax.swing.JTextArea;
import javax.swing.JTextField;
import javax.swing.JTree;
import javax.swing.SwingUtilities;
import javax.swing.table.DefaultTableCellRenderer;
import javax.swing.table.JTableHeader;
import javax.swing.tree.DefaultTreeCellRenderer;

public final class TranslationEngineTest {
    private static final String CROSS_SELECTOR_DISCLAIMER =
        "The information presented in this cross-reference tool is intended to help you narrow your search of ST products based on similarity to other available products. The information is based on data published by other semiconductor manufacturers and might contain errors. ST provides the information “as is” and does not make any representations or warranties as to its accuracy or suitability for any particular purpose. ST recommends that you make your purchase decision based on your review of ST’s datasheets and other product documentation. Any pricing information is an estimate for budgetary purposes only.";

    private TranslationEngineTest() {
    }

    public static void run() throws Exception {
        require(SwingUtilities.isEventDispatchThread(), "TranslationEngineTest 必须在 EDT 上运行");
        verifyActivatedRealDictionary();
        verifyCustomDictionaryAndParsing();
        verifySixLevelPipelineAndTemplates();
        verifyProtectionAndOverProtectionGuards();
        verifyContextExtractionAndRoles();
        verifySafeHtmlTranslation();
    }

    private static void verifyActivatedRealDictionary() {
        var scale = new com.st.microxplorer.plugins.clock.gui.labelForScale();
        require("系统时钟选择".equals(UiInstaller.translate(scale, "label", "System Clock Mux")),
            "clock legend not translated");
        for (String value : new String[] {"PCLK1", "APB1", "72 MHz", "8 MHz", "Project Manager", "PLLCLK"}) {
            require(value.equals(UiInstaller.translate(scale, "label", value)), "changed clock value " + value);
        }
        // Real dictionary activated by test runner via UiInstaller.
        require(
            "配置".equals(UiInstaller.translate(null, "", "Configuration")),
            "未知上下文应回退到全局词条");
        require(
            "配置".equals(UiInstaller.translate(null, "unknown-role", "Configuration")),
            "未知 role 应回退到全局词条");

        // Headless-safe ambiguity disambiguation: Package in package-manager vs mcu-selector / table-header.
        var packageManagerPanel = new JPanel();
        packageManagerPanel.putClientProperty(TranslationContext.SCOPE_PROPERTY, "package-manager");
        var packageManagerLabel = new JLabel("Package");
        packageManagerPanel.add(packageManagerLabel);
        require(
            "软件包".equals(UiInstaller.translate(
                packageManagerLabel, TranslationContext.ROLE_LABEL, "Package")),
            "软件包管理器作用域中 Package 应译为 软件包");

        var selectorPanel = new JPanel();
        selectorPanel.putClientProperty(TranslationContext.SCOPE_PROPERTY, "mcu-selector");
        var selectorPanelLabel = new JLabel("Package");
        selectorPanel.add(selectorPanelLabel);
        require(
            "封装".equals(UiInstaller.translate(
                selectorPanelLabel, TranslationContext.ROLE_LABEL, "Package")),
            "MCU 选择器作用域中 Package 应译为 封装");
        require(
            "封装".equals(UiInstaller.translate(
                new JTableHeader(), TranslationContext.ROLE_TABLE_HEADER, "Package")),
            "表头 Package 应译为 封装");

        // Window-based scope & NewLibManagerDialog lock guard (headed environments).
        if (!GraphicsEnvironment.isHeadless()) {
            var packageManager = new NewLibManagerDialog();
            var mcuFrame = new JFrame("MCU/MPU Selector");
            try {
                var packageLabel = new JLabel("Package");
                packageManager.add(packageLabel);
                var titleReadsBefore = packageManager.getTitleReads();
                require(
                    "软件包".equals(UiInstaller.translate(
                        packageLabel, TranslationContext.ROLE_LABEL, "Package")),
                    "NewLibManagerDialog 内 Package 应译为 软件包");
                require(
                    "Configuration".equals(UiInstaller.translate(
                        packageManager, TranslationContext.ROLE_WINDOW, "Configuration")),
                    "NewLibManagerDialog 自身窗口标题应受保护");
                require(
                    packageManager.getTitleReads() == titleReadsBefore,
                    "上下文解析不应调用 NewLibManagerDialog.getTitle()");

                var selectorLabel = new JLabel("Package");
                mcuFrame.add(selectorLabel);
                require(
                    "封装".equals(UiInstaller.translate(
                        selectorLabel, TranslationContext.ROLE_LABEL, "Package")),
                    "MCU 选择器窗口中 Package 应译为 封装");
            } finally {
                packageManager.dispose();
                mcuFrame.dispose();
            }
        }

        // Ambiguity disambiguation: Reset in pinout-config vs regular button.
        var pinoutPanel = new JPanel();
        pinoutPanel.putClientProperty(TranslationContext.SCOPE_PROPERTY, "pinout-config");
        var pinoutReset = new JButton("Reset");
        pinoutPanel.add(pinoutReset);
        var normalReset = new JButton("Reset");
        require(
            "复位".equals(UiInstaller.translate(
                pinoutReset, TranslationContext.ROLE_BUTTON, "Reset")),
            "Pinout 区域内 Reset 应译为 复位");
        require(
            "重置".equals(UiInstaller.translate(
                normalReset, TranslationContext.ROLE_BUTTON, "Reset")),
            "普通按钮 Reset 应译为 重置");

        // Scoped short words must not leak into unrelated labels.
        var lightMenu = new JRadioButtonMenuItem("Light");
        var darkMenu = new JRadioButtonMenuItem("Dark");
        var windowMenu = new JMenu("Window");
        var plainLabel = new JLabel();
        require(
            "浅色".equals(UiInstaller.translate(lightMenu, TranslationContext.ROLE_MENU, "Light")),
            "菜单中 Light 应译为 浅色");
        require(
            "深色".equals(UiInstaller.translate(darkMenu, TranslationContext.ROLE_MENU, "Dark")),
            "菜单中 Dark 应译为 深色");
        require(
            "Light".equals(UiInstaller.translate(plainLabel, TranslationContext.ROLE_LABEL, "Light")),
            "普通标签 Light 不应误译为浅色");
        require(
            "窗口".equals(UiInstaller.translate(windowMenu, TranslationContext.ROLE_MENU, "Window")),
            "菜单 Window 应译为 窗口");
        require(
            "Window".equals(UiInstaller.translate(plainLabel, TranslationContext.ROLE_LABEL, "Window")),
            "普通标签 Window 不应误译为窗口");
        require(
            "产品线".equals(UiInstaller.translate(
                new JTableHeader(), TranslationContext.ROLE_TABLE_HEADER, "Line")),
            "表头 Line 应译为 产品线");
        require(
            "Line".equals(UiInstaller.translate(plainLabel, TranslationContext.ROLE_LABEL, "Line")),
            "普通标签 Line 不应误译为产品线");

        // {count} templates preserved in real dictionary.
        require(
            "示例列表：0 项（无匹配）".equals(UiInstaller.translate(
                plainLabel, TranslationContext.ROLE_LABEL, "Examples List: 0 item (No Match)")),
            "示例列表空结果模板未命中");
        require(
            "示例列表：1 项".equals(UiInstaller.translate(
                plainLabel, TranslationContext.ROLE_LABEL, "Examples List: 1 item")),
            "示例列表单数模板未命中");
        require(
            " \t示例列表：42 项\u00a0".equals(UiInstaller.translate(
                plainLabel, TranslationContext.ROLE_LABEL, " \tExamples List: 42 items\u00a0")),
            "示例列表复数模板或外围空白保留异常");
        require(
            "匹配的 ST 候选型号（12）".equals(UiInstaller.translate(
                new JPanel(), TranslationContext.ROLE_BORDER, "Matching ST candidates (12)")),
            "交叉选择器候选型号模板未命中");
        require(
            "Unrelated 42 items".equals(UiInstaller.translate(
                plainLabel, TranslationContext.ROLE_LABEL, "Unrelated 42 items")),
            "无关计数文本不应被模板误匹配");

        // Normalized punctuation/whitespace and HTML in real dictionary.
        require(
            "  应用  ".equals(UiInstaller.translate(
                new JButton(), TranslationContext.ROLE_BUTTON, "  Apply  ")),
            "首尾空白规范化匹配失败");
        require(
            "工程名称:".equals(UiInstaller.translate(
                plainLabel, TranslationContext.ROLE_LABEL, "Project Name:")),
            "尾随冒号规范化匹配失败");
        require(
            "浏览...".equals(UiInstaller.translate(
                new JButton(), TranslationContext.ROLE_BUTTON, "Browse...")),
            "尾随省略号规范化匹配失败");
        require(
            "<html>商用<br>料号</html>".equals(UiInstaller.translate(
                new JTableHeader(),
                TranslationContext.ROLE_TABLE_HEADER,
                "<html>Commercial<br>Part Number</html>")),
            "整段 HTML 精确匹配失败");

        var crossHtml = "<html><p style=\"color: #123456;\">"
            + "Select your MCU using the pick-lists on the left (you can filter by vendor)"
            + "</p><p><strong>Note:</strong><br/>"
            + CROSS_SELECTOR_DISCLAIMER
            + "</p></html>";
        var translatedCrossHtml = UiInstaller.translate(
            plainLabel, TranslationContext.ROLE_LABEL, crossHtml);
        require(translatedCrossHtml.contains("请使用左侧选择列表选择 MCU（可按厂商筛选）"),
            "交叉选择器 HTML 引导文案未翻译");
        require(translatedCrossHtml.contains("<strong>注意：</strong>"),
            "交叉选择器 HTML Note 未翻译");
        require(translatedCrossHtml.contains("本交叉参考工具提供的信息"),
            "交叉选择器 HTML 免责声明未翻译");
        require(translatedCrossHtml.contains("color: #123456"),
            "交叉选择器 HTML 样式属性被破坏");
    }

    private static void verifyCustomDictionaryAndParsing() throws IOException {
        var validTsv = "\uFEFF# Test dictionary v2\n"
            + "\n"
            + "Legacy Key\t旧格式词条\n"
            + "Escaped\\tKey\\nLine\t转义\\t译文\\n行\tglobal\texact\n"
            + "Package\t封装\tmcu-selector\texact\n"
            + "Package\t软件包\tpackage-manager\texact\n"
            + "Multiple   Spaces\t规范空白词条\tglobal\tnormalized\n"
            + "Step {0} of {1}\t第 {0} / {1} 步\tglobal\ttemplate\n"
            + "Items: {count}\t项目：{count}\tglobal\ttemplate\n";
        var validFile = writeTempDictionary(validTsv);
        try {
            var dict = TranslationDictionary.load(validFile);
            require(dict.size() == 7, "词典条目数计算错误: " + dict.size());
            require("旧格式词条".equals(dict.translate("Legacy Key")), "两列旧格式兼容失败");
            require("转义\t译文\n行".equals(dict.translate("Escaped\tKey\nLine")), "TSV 转义解码失败");

            var engine = new TranslationEngine(dict);
            require(
                "规范空白词条".equals(engine.translate(null, "Multiple\t  Spaces")),
                "normalized 模式多空白规范化匹配失败");
            require(
                "第 2 / 5 步".equals(engine.translate(null, "Step 2 of 5")),
                "多占位符 {0}/{1} 模板匹配失败");
            require(
                "项目：99".equals(engine.translate(null, "Items: 99")),
                "{count} 模板匹配失败");
        } finally {
            Files.deleteIfExists(validFile);
        }

        // Invalid dictionaries must fail fast with IOException.
        expectLoadFailure("# comment only\n", "空词典应报告加载失败");
        expectLoadFailure("Duplicate\t重复1\tglobal\texact\nDuplicate\t重复2\tglobal\texact\n",
            "同作用域重复键应抛出 IOException");
        expectLoadFailure("MissingTabOnly\n", "缺少制表符应抛出 IOException");
        expectLoadFailure("EmptyValue\t\n", "空译文应抛出 IOException");
        expectLoadFailure("BadMode\t错误模式\tglobal\tregex\n", "非法模式应抛出 IOException");
        expectLoadFailure("{0}\t{0}\tglobal\ttemplate\n", "纯占位符模板应被拒绝");
        expectLoadFailure("Count {0}\t数量 {1}\tglobal\ttemplate\n", "模板目标引用未知占位符应被拒绝");
        expectLoadFailure("A\tB\tC\tD\tE\n", "超过四列应抛出 IOException");
    }

    private static void verifySixLevelPipelineAndTemplates() throws IOException {
        var tsv = "Reset\t全局重置\tglobal\texact\n"
            + "Reset\t按钮重置\tbutton\texact\n"
            + "Reset\t引脚复位\tpinout-config\texact\n"
            + "Version {0}\t版本 {0}\tpackage-manager\ttemplate\n"
            + "Version {0}\t全局版本 {0}\tglobal\ttemplate\n"
            + "Action\t操作\tbutton\texact\n";
        var file = writeTempDictionary(tsv);
        try {
            var engine = new TranslationEngine(TranslationDictionary.load(file));

            // Area scope overrides role scope, which overrides global scope.
            var pinoutPanel = new JPanel();
            pinoutPanel.putClientProperty(TranslationContext.SCOPE_PROPERTY, "pinout-config");
            var pinoutBtn = new JButton("Reset");
            pinoutPanel.add(pinoutBtn);
            var normalBtn = new JButton("Reset");
            var normalLabel = new JLabel("Reset");

            require(
                "引脚复位".equals(engine.translate(
                    TranslationContext.of(pinoutBtn, TranslationContext.ROLE_BUTTON), "Reset")),
                "区域作用域应优先于角色作用域");
            require(
                "按钮重置".equals(engine.translate(
                    TranslationContext.of(normalBtn, TranslationContext.ROLE_BUTTON), "Reset")),
                "角色作用域应优先于全局作用域");
            require(
                "全局重置".equals(engine.translate(
                    TranslationContext.of(normalLabel, TranslationContext.ROLE_LABEL), "Reset")),
                "未命中特定作用域时应回退全局作用域");

            // Scoped normalized punctuation & whitespace preservation.
            require(
                "  引脚复位 : ".equals(engine.translate(
                    TranslationContext.of(pinoutBtn, TranslationContext.ROLE_BUTTON), "  Reset : ")),
                "作用域规范化匹配应保留原始空白与标点");
            require(
                "操作...".equals(engine.translate(
                    TranslationContext.of(normalBtn, TranslationContext.ROLE_BUTTON), "Action...")),
                "角色作用域规范化省略号匹配失败");

            // Scoped template priority & restricted placeholder token safety.
            var pkgPanel = new JPanel();
            pkgPanel.putClientProperty(TranslationContext.SCOPE_PROPERTY, "package-manager");
            var pkgLabel = new JLabel();
            pkgPanel.add(pkgLabel);
            require(
                "版本 6.19.0".equals(engine.translate(
                    TranslationContext.of(pkgLabel, TranslationContext.ROLE_LABEL), "Version 6.19.0")),
                "区域作用域模板应优先于全局模板");
            require(
                "全局版本 1.0".equals(engine.translate(null, "Version 1.0")),
                "未知上下文应回退全局模板");
            require(
                "Version <script>alert(1)</script>".equals(engine.translate(
                    null, "Version <script>alert(1)</script>")),
                "模板占位符不应匹配含标签或空格的不安全内容");
        } finally {
            Files.deleteIfExists(file);
        }
    }

    private static void verifyProtectionAndOverProtectionGuards() throws IOException {
        var tsv = "STM32F103C8T6\t误译芯片\tglobal\texact\n"
            + "PA0-WKUP\t误译引脚\tglobal\texact\n"
            + "USART1_TX\t误译信号\tglobal\texact\n"
            + "GPIO_MODE_OUTPUT_PP\t误译宏\tglobal\texact\n"
            + "RCC_APB2ENR\t误译寄存器\tglobal\texact\n"
            + "72 MHz\t误译频率\tglobal\texact\n"
            + "0x08000000\t误译地址\tglobal\texact\n"
            + "C:\\\\Projects\\\\demo.ioc\t误译路径\tglobal\texact\n"
            + "Reset\t重置\tglobal\texact\n"
            + "INSTALL / REMOVE\t安装 / 移除\tglobal\texact\n"
            + "MCU/MPU Selector\tMCU/MPU 选择器\tglobal\texact\n"
            + "Toolchain / IDE\t工具链 / IDE\tglobal\texact\n"
            + "GENERATE CODE\t生成代码\tglobal\texact\n"
            + "OK\t确定\tglobal\texact\n"
            + "Settings...\t设置...\tglobal\texact\n"
            + "-- All vendors --\t-- 所有厂商 --\tglobal\texact\n";
        var file = writeTempDictionary(tsv);
        try {
            var engine = new TranslationEngine(TranslationDictionary.load(file));
            var labelCtx = TranslationContext.of(new JLabel(), TranslationContext.ROLE_LABEL);

            // Hardware IDs, pins, macros, numbers, and paths must stay untouched.
            var protectedSamples = new String[] {
                "STM32F103C8T6",
                "STM32MP157FAC1",
                "NUCLEO-F401RE",
                "PA0",
                "PA0-WKUP",
                "USART1_TX",
                "GPIO_Output",
                "USART1",
                "GPIO_MODE_OUTPUT_PP",
                "RCC_APB2ENR",
                "72 MHz",
                "32.768 kHz",
                "0x08000000",
                "512 KB",
                "3.3 V",
                "C:\\Projects\\demo.ioc",
                "/home/user/main.c",
                "https://www.st.com/stm32",
                "main.c",
            };
            for (var sample : protectedSamples) {
                require(
                    sample.equals(engine.translate(labelCtx, sample)),
                    "硬件标识符或路径被误翻译: " + sample);
            }

            // Guard against over-protection of real UI phrases containing /, ..., or uppercase.
            require("安装 / 移除".equals(engine.translate(labelCtx, "INSTALL / REMOVE")),
                "含斜杠按钮文案被过度保护");
            require("MCU/MPU 选择器".equals(engine.translate(labelCtx, "MCU/MPU Selector")),
                "含 MCU/MPU 标题被过度保护");
            require("工具链 / IDE".equals(engine.translate(labelCtx, "Toolchain / IDE")),
                "含斜杠标签被过度保护");
            require("生成代码".equals(engine.translate(labelCtx, "GENERATE CODE")),
                "全大写按钮文案被过度保护");
            require("确定".equals(engine.translate(labelCtx, "OK")),
                "短大写词 OK 被过度保护");
            require("设置...".equals(engine.translate(labelCtx, "Settings...")),
                "省略号文案被过度保护");
            require("-- 所有厂商 --".equals(engine.translate(labelCtx, "-- All vendors --")),
                "带破折号下拉项被过度保护");

            // Text inputs must always be protected.
            require("Reset".equals(engine.translate(
                TranslationContext.of(new JTextField("Reset"), TranslationContext.ROLE_LABEL), "Reset")),
                "JTextField 不应翻译");
            require("Reset".equals(engine.translate(
                TranslationContext.of(new JPasswordField("Reset"), TranslationContext.ROLE_LABEL), "Reset")),
                "JPasswordField 不应翻译");
            require("Reset".equals(engine.translate(
                TranslationContext.of(new JTextArea("Reset"), TranslationContext.ROLE_LABEL), "Reset")),
                "JTextArea 不应翻译");
            require("Reset".equals(engine.translate(
                TranslationContext.of(new JEditorPane(), TranslationContext.ROLE_LABEL), "Reset")),
                "JEditorPane 不应翻译");

            // Table data cells and renderers must be protected under generic roles.
            var table = new JTable(new Object[][] { { "Reset" } }, new Object[] { "Reset" });
            var cellRenderer = new DefaultTableCellRenderer();
            var listRenderer = new DefaultListCellRenderer();
            var treeRenderer = new DefaultTreeCellRenderer();
            var tableCellLabel = new JLabel("Reset");
            var rendererPane = new CellRendererPane();
            table.add(rendererPane);
            rendererPane.add(tableCellLabel);
            var tableButton = new JButton("Reset");
            table.add(tableButton);

            require("Reset".equals(engine.translate(
                TranslationContext.of(cellRenderer, TranslationContext.ROLE_LABEL), "Reset")),
                "DefaultTableCellRenderer 在 label 角色下应受保护");
            require("Reset".equals(engine.translate(
                TranslationContext.of(tableCellLabel, TranslationContext.ROLE_LABEL), "Reset")),
                "JTable 内 CellRendererPane 子标签应受保护");
            require("Reset".equals(engine.translate(
                TranslationContext.of(tableButton, TranslationContext.ROLE_BUTTON), "Reset")),
                "JTable 内数据单元格按钮应受保护");
            require("Reset".equals(engine.translate(
                TranslationContext.of(listRenderer, TranslationContext.ROLE_LABEL), "Reset")),
                "DefaultListCellRenderer 在 label 角色下应受保护");
            require("Reset".equals(engine.translate(
                TranslationContext.of(treeRenderer, TranslationContext.ROLE_LABEL), "Reset")),
                "DefaultTreeCellRenderer 应受保护");
            require("Reset".equals(engine.translate(
                TranslationContext.of(new JTree(), TranslationContext.ROLE_LABEL), "Reset")),
                "JTree 应受保护");

            // Dedicated header / list-item adapters must NOT be over-protected.
            require("重置".equals(engine.translate(
                TranslationContext.of(cellRenderer, TranslationContext.ROLE_TABLE_HEADER), "Reset")),
                "table-header 角色下表头渲染器应允许翻译");
            require("重置".equals(engine.translate(
                TranslationContext.of(table, TranslationContext.ROLE_TABLE_HEADER), "Reset")),
                "table-header 角色下传入 JTable 时应允许翻译");
            require("-- 所有厂商 --".equals(engine.translate(
                TranslationContext.of(listRenderer, TranslationContext.ROLE_LIST_ITEM), "-- All vendors --")),
                "list-item 角色下列表渲染器应允许翻译");
            require("-- 所有厂商 --".equals(engine.translate(
                TranslationContext.of(new JList<String>(), TranslationContext.ROLE_LIST_ITEM), "-- All vendors --")),
                "list-item 角色下 JList 应允许翻译");
            require("-- 所有厂商 --".equals(engine.translate(
                TranslationContext.of(new JComboBox<String>(), TranslationContext.ROLE_LIST_ITEM), "-- All vendors --")),
                "list-item 角色下 JComboBox 应允许翻译");

            // Explicit opt-out property on component or ancestor.
            var optOutContainer = new JPanel();
            optOutContainer.putClientProperty(TranslationContext.SKIP_TRANSLATION_PROPERTY, Boolean.TRUE);
            var optOutChild = new JLabel("Reset");
            optOutContainer.add(optOutChild);
            require("Reset".equals(engine.translate(
                TranslationContext.of(optOutChild, TranslationContext.ROLE_LABEL), "Reset")),
                "显式标记跳过翻译的组件子树应受保护");
        } finally {
            Files.deleteIfExists(file);
        }
    }

    private static void verifyContextExtractionAndRoles() throws IOException {
        var tsv = "Item\t标签项\tlabel\texact\n"
            + "Item\t按钮项\tbutton\texact\n"
            + "Item\t菜单项\tmenu\texact\n"
            + "Item\t页签项\ttab\texact\n"
            + "Item\t表头项\ttable-header\texact\n"
            + "Item\t列表项\tlist-item\texact\n"
            + "Item\t边框项\tborder\texact\n"
            + "Item\t窗口项\twindow\texact\n"
            + "Reset\t引脚复位\tpinout-config\texact\n"
            + "Reset\t菜单重置\tmenu\texact\n";
        var file = writeTempDictionary(tsv);
        try {
            var engine = new TranslationEngine(TranslationDictionary.load(file));

            // Verify all 8 standard roles.
            require("标签项".equals(engine.translate(
                TranslationContext.of(new JLabel(), TranslationContext.ROLE_LABEL), "Item")), "label 角色异常");
            require("按钮项".equals(engine.translate(
                TranslationContext.of(new JButton(), TranslationContext.ROLE_BUTTON), "Item")), "button 角色异常");
            require("菜单项".equals(engine.translate(
                TranslationContext.of(new JMenuItem(), TranslationContext.ROLE_MENU), "Item")), "menu 角色异常");
            require("页签项".equals(engine.translate(
                TranslationContext.of(new JTabbedPane(), TranslationContext.ROLE_TAB), "Item")), "tab 角色异常");
            require("表头项".equals(engine.translate(
                TranslationContext.of(new JTableHeader(), TranslationContext.ROLE_TABLE_HEADER), "Item")), "table-header 角色异常");
            require("列表项".equals(engine.translate(
                TranslationContext.of(new JComboBox<String>(), TranslationContext.ROLE_LIST_ITEM), "Item")), "list-item 角色异常");
            require("边框项".equals(engine.translate(
                TranslationContext.of(new JPanel(), TranslationContext.ROLE_BORDER), "Item")), "border 角色异常");
            require("窗口项".equals(engine.translate(
                TranslationContext.of(null, TranslationContext.ROLE_WINDOW), "Item")), "window 角色异常");
            if (!GraphicsEnvironment.isHeadless()) {
                var frame = new JFrame();
                try {
                    require("窗口项".equals(engine.translate(
                        TranslationContext.of(frame, TranslationContext.ROLE_WINDOW), "Item")), "JFrame window 角色异常");
                } finally {
                    frame.dispose();
                }
            }
            require(TranslationContext.of(null, null).isUnknown(), "null 组件与 null 角色应返回未知上下文");
            require("Item".equals(engine.translate(null, "Item")), "无全局词条时未知上下文应返回原文");

            // JPopupMenu invoked on a JTable inside pinout-config: NOT blocked as table data, inherits pinout-config!
            var pinoutPanel = new JPanel();
            pinoutPanel.putClientProperty(TranslationContext.SCOPE_PROPERTY, "pinout-config");
            var table = new JTable();
            pinoutPanel.add(new JScrollPane(table));
            var popup = new JPopupMenu();
            popup.setInvoker(table);
            var popupItem = new JMenuItem("Reset");
            popup.add(popupItem);
            require(
                "引脚复位".equals(engine.translate(
                    TranslationContext.of(popupItem, TranslationContext.ROLE_MENU), "Reset")),
                "表格右键菜单不应被误判为表格数据，且应继承调用方区域作用域");

            // JLabel inside a JTabbedPane tabComponent inherits tab scope, while content panel label does not.
            var tabs = new JTabbedPane();
            var contentPanel = new JPanel();
            var contentLabel = new JLabel("Item");
            contentPanel.add(contentLabel);
            tabs.addTab("Item", contentPanel);
            var tabHeaderPanel = new JPanel();
            var tabHeaderLabel = new JLabel("Item");
            tabHeaderPanel.add(tabHeaderLabel);
            tabs.setTabComponentAt(0, tabHeaderPanel);

            require(
                "页签项".equals(engine.translate(
                    TranslationContext.of(tabHeaderLabel, TranslationContext.ROLE_LABEL), "Item")),
                "页签头内 JLabel 应自动获得 tab 作用域");
            require(
                "标签项".equals(engine.translate(
                    TranslationContext.of(contentLabel, TranslationContext.ROLE_LABEL), "Item")),
                "页签内容区 JLabel 不应误获 tab 作用域");
        } finally {
            Files.deleteIfExists(file);
        }
    }

    private static void verifySafeHtmlTranslation() throws IOException {
        var tsv = "Pinout & Configuration\t引脚与配置\tglobal\texact\n"
            + "From {0} to {1} (°C)\t{0} 至 {1} (°C)\tglobal\ttemplate\n"
            + "Apply\t应用\tglobal\texact\n"
            + "<html>Exact<br>Match</html>\t<html>精确<br>匹配</html>\tglobal\thtml\n"
            + "Items: {count}\t项目：{count}\tglobal\ttemplate\n";
        var file = writeTempDictionary(tsv);
        try {
            var engine = new TranslationEngine(TranslationDictionary.load(file));
            var ctx = TranslationContext.of(new JLabel(), TranslationContext.ROLE_LABEL);

            require("<html>&nbsp;&#x25C4; 应用</html>".equals(
                engine.translate(ctx, "<html>&nbsp;&#x25C4; Apply</html>")), "lost selector arrow");
            require("<html>&nbsp; -40 至 125 (°C)</html>".equals(
                engine.translate(ctx, "<html>&nbsp; From -40 to 125 (°C)</html>")), "lost signed range");
            require(
                "<html>精确<br>匹配</html>".equals(engine.translate(ctx, "<html>Exact<br>Match</html>")),
                "整段 HTML 精确匹配失败");
            require(
                "<html><span title=\"a > b\">引脚与配置</span></html>".equals(engine.translate(
                    ctx, "<html><span title=\"a > b\">Pinout &amp; Configuration</span></html>")),
                "HTML 实体节点翻译或含 > 属性保留失败");
            require(
                "<html><style>Apply { color: red; }</style><script>Apply()</script><b>应用</b></html>"
                    .equals(engine.translate(
                        ctx,
                        "<html><style>Apply { color: red; }</style><script>Apply()</script><b>Apply</b></html>")),
                "HTML 中 style/script 内容不应被翻译");
            require(
                "<html><b>STM32F103C8T6</b> (<span>72 MHz</span>)</html>".equals(engine.translate(
                    ctx, "<html><b>STM32F103C8T6</b> (<span>72 MHz</span>)</html>")),
                "HTML 中硬件标识符与频率应保持原文");
            require(
                "<html><div>项目：7</div></html>".equals(engine.translate(
                    ctx, "<html><div>Items: 7</div></html>")),
                "HTML 文本节点应支持模板匹配");
            require(
                "<html><b>应用</b><unclosed".equals(engine.translate(ctx, "<html><b>Apply</b><unclosed")),
                "未闭合残缺 HTML 标签不应抛异常或截断原文");
        } finally {
            Files.deleteIfExists(file);
        }
    }

    private static Path writeTempDictionary(String content) throws IOException {
        var file = Files.createTempFile("cubemx-zh-engine-test-", ".tsv");
        Files.writeString(file, content, StandardCharsets.UTF_8);
        return file;
    }

    private static void expectLoadFailure(String content, String message) throws IOException {
        var file = writeTempDictionary(content);
        try {
            try {
                TranslationDictionary.load(file);
                throw new AssertionError(message);
            } catch (IOException expected) {
                // Expected validation error.
            }
        } finally {
            Files.deleteIfExists(file);
        }
    }

    private static void require(boolean condition, String message) {
        if (!condition) {
            throw new AssertionError(message);
        }
    }
}
