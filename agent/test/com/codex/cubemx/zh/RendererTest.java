package com.codex.cubemx.zh;

import com.codex.cubemx.zh.renderer.HeaderRendererAdapter;
import com.codex.cubemx.zh.renderer.ListRendererAdapter;
import com.codex.cubemx.zh.ui.BorderAdapter;
import com.codex.cubemx.zh.ui.TabHeaderAdapter;
import java.awt.BorderLayout;
import java.awt.Color;
import java.awt.Component;
import java.awt.Container;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.Graphics;
import java.awt.event.KeyEvent;
import java.awt.image.BufferedImage;
import java.util.Arrays;
import java.util.List;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicReference;
import javax.swing.BorderFactory;
import javax.swing.Icon;
import javax.swing.ImageIcon;
import javax.swing.JButton;
import javax.swing.JCheckBox;
import javax.swing.JComboBox;
import javax.swing.JLabel;
import javax.swing.JList;
import javax.swing.JPanel;
import javax.swing.JScrollPane;
import javax.swing.JTabbedPane;
import javax.swing.JTable;
import javax.swing.ListCellRenderer;
import javax.swing.RowSorter;
import javax.swing.SortOrder;
import javax.swing.border.Border;
import javax.swing.border.CompoundBorder;
import javax.swing.border.TitledBorder;
import javax.swing.plaf.basic.BasicHTML;
import javax.swing.table.DefaultTableColumnModel;
import javax.swing.table.DefaultTableModel;
import javax.swing.table.TableCellRenderer;
import javax.swing.table.TableColumn;
import javax.swing.table.TableModel;
import javax.swing.table.TableRowSorter;

public final class RendererTest {
    private RendererTest() {
    }

    public static void run() throws Exception {
        verifyHeaderRendererAdapter();
        verifyListAndComboBoxRendererAdapter();
        verifyTabHeaderAdapter();
        verifyBorderAdapter();
    }

    private static void verifyHeaderRendererAdapter() {
        var model = new DefaultTableModel(
            new Object[][] { { "STM32F407VG", "MX_GPIO_Init", "GPIOA" } },
            new Object[] { "Commercial Part Number", "Function Name", "STM32F407VG" });
        var table = new JTable(model);
        var sorter = new TableRowSorter<TableModel>(model);
        sorter.setSortKeys(List.of(new RowSorter.SortKey(0, SortOrder.ASCENDING)));
        table.setRowSorter(sorter);
        var scrollPane = new JScrollPane(table);
        scrollPane.setSize(420, 120);
        scrollPane.doLayout();

        var header = table.getTableHeader();
        HeaderRendererAdapter.install(table);
        var wrappedDefault = header.getDefaultRenderer();
        var headerListeners = header.getPropertyChangeListeners().length;
        var tableListeners = table.getPropertyChangeListeners().length;

        HeaderRendererAdapter.install(table);
        HeaderRendererAdapter.install(header);
        require(header.getDefaultRenderer() == wrappedDefault, "重复安装替换了表头默认渲染器");
        require(header.getPropertyChangeListeners().length == headerListeners, "重复安装泄漏了表头监听器");
        require(table.getPropertyChangeListeners().length == tableListeners, "重复安装泄漏了表格监听器");

        var col0 = table.getColumnModel().getColumn(0);
        var col1 = table.getColumnModel().getColumn(1);
        var col2 = table.getColumnModel().getColumn(2);
        require("Commercial Part Number".equals(col0.getHeaderValue()), "表头 headerValue 被修改");
        require("Commercial Part Number".equals(col0.getIdentifier()), "表头 identifier 被修改");
        require(table.getColumn("Commercial Part Number") == col0, "按英文列名查找表头失败");
        require(table.getColumn("Function Name") == col1, "按英文列名查找第二列失败");

        var rendered0 = wrappedDefault.getTableCellRendererComponent(
            table, col0.getHeaderValue(), false, false, -1, 0);
        require(rendered0 instanceof JLabel, "表头渲染器未返回 JLabel");
        var label0 = (JLabel) rendered0;
        require("商用料号".equals(label0.getText()), "表头未渲染为中文译文");
        require(label0.getIcon() != null, "表头排序箭头图标丢失");

        var rendered2 = wrappedDefault.getTableCellRendererComponent(
            table, col2.getHeaderValue(), false, false, -1, 2);
        require(rendered2 instanceof JLabel, "未译表头未返回 JLabel");
        require("STM32F407VG".equals(((JLabel) rendered2).getText()), "未译硬件型号表头出现译文残留");

        header.setSize(420, 28);
        header.doLayout();
        var paintedHeader = renderToImage(header, 420, 28);
        require(hasNonUniformPixels(paintedHeader), "表头未真实绘制像素");

        var sharedLabel = new JLabel();
        var seenBeforeRender = new AtomicReference<String>();
        TableCellRenderer statefulSharedRenderer = (t, value, selected, focus, row, col) -> {
            seenBeforeRender.set(sharedLabel.getText());
            sharedLabel.setText(value == null ? "" : value.toString());
            return sharedLabel;
        };
        col1.setHeaderRenderer(statefulSharedRenderer);
        var wrappedCol1 = col1.getHeaderRenderer();
        require(wrappedCol1 != null && wrappedCol1 != statefulSharedRenderer, "列级自定义表头渲染器未自动包装");

        var col1Rendered = wrappedCol1.getTableCellRendererComponent(
            table, col1.getHeaderValue(), false, false, -1, 1);
        require(col1Rendered == sharedLabel && "函数名称".equals(sharedLabel.getText()),
            "列级表头渲染器未输出中文");
        var col1NullTableRendered = wrappedCol1.getTableCellRendererComponent(
            null, col1.getHeaderValue(), false, false, -1, 1);
        require("Function Name".equals(seenBeforeRender.get()), "共享表头 JLabel 再次进入委托前未恢复原文");
        require(col1NullTableRendered == sharedLabel && "函数名称".equals(sharedLabel.getText()),
            "table 为 null 测量列宽时表头未正常翻译");

        col1.setHeaderRenderer(null);
        require(col1.getHeaderRenderer() == null, "清空列级表头渲染器后应保持为 null");

        TableCellRenderer replacementDefault = (t, value, selected, focus, row, col) ->
            new JLabel(value == null ? "" : value.toString());
        header.setDefaultRenderer(replacementDefault);
        HeaderRendererAdapter.install(header);
        require(header.getDefaultRenderer() != replacementDefault, "更换默认表头渲染器后重装未生效");
        var replacedRendered = header.getDefaultRenderer().getTableCellRendererComponent(
            table, "Function Name", false, false, -1, 1);
        require(replacedRendered instanceof JLabel && "函数名称".equals(((JLabel) replacedRendered).getText()),
            "更换后的默认表头渲染器未翻译");

        var dynamicColumn = new TableColumn(3);
        dynamicColumn.setHeaderValue("Peripheral Instance");
        dynamicColumn.setHeaderRenderer((t, value, selected, focus, row, col) ->
            new JLabel(value == null ? "" : value.toString()));
        table.getColumnModel().addColumn(dynamicColumn);
        require("Peripheral Instance".equals(dynamicColumn.getHeaderValue()), "新增列表头值被修改");
        var dynamicRendered = dynamicColumn.getHeaderRenderer().getTableCellRendererComponent(
            table, dynamicColumn.getHeaderValue(), false, false, -1, 3);
        require(dynamicRendered instanceof JLabel && "外设实例".equals(((JLabel) dynamicRendered).getText()),
            "动态新增列的表头渲染器未自动包装");

        table.getColumnModel().removeColumn(dynamicColumn);
        require(dynamicColumn.getPropertyChangeListeners().length == 0, "移除列后残留表头监听器");

        var newColumnModel = new DefaultTableColumnModel();
        var swappedColumn = new TableColumn(0);
        swappedColumn.setHeaderValue("Function Name");
        swappedColumn.setHeaderRenderer((t, value, selected, focus, row, col) ->
            new JLabel(value == null ? "" : value.toString()));
        newColumnModel.addColumn(swappedColumn);
        table.setColumnModel(newColumnModel);
        var swappedRendered = swappedColumn.getHeaderRenderer().getTableCellRendererComponent(
            table, swappedColumn.getHeaderValue(), false, false, -1, 0);
        require(swappedRendered instanceof JLabel && "函数名称".equals(((JLabel) swappedRendered).getText()),
            "替换 ColumnModel 后列渲染器未自动包装");

        verifyCompositeHtmlAndSilentOverrideHeaders();
    }

    private static void verifyCompositeHtmlAndSilentOverrideHeaders() {
        // 1. ST TableColumnManager$1 pattern: composite JPanel wrapping reused DefaultTableCellHeaderRenderer + close icon.
        var model = new DefaultTableModel(
            new Object[][] { { "STM32F407VGT6", "Reference", "LQFP100", "Commercial Part No" } },
            new Object[] { "Commercial Part No", "Reference", "Package", "STM32F407VG" });
        var table = new JTable(model);
        var sorter = new TableRowSorter<TableModel>(model);
        sorter.setSortKeys(List.of(new RowSorter.SortKey(0, SortOrder.ASCENDING)));
        table.setRowSorter(sorter);
        var header = table.getTableHeader();
        var originalDefault = header.getDefaultRenderer();
        var closeIcon = solidIcon(Color.RED);
        var innerSeenBeforeDelegate = new AtomicReference<String>();
        TableCellRenderer stCompositeRenderer = (t, value, selected, focus, row, col) -> {
            if (originalDefault instanceof JLabel originalLabel) {
                innerSeenBeforeDelegate.set(originalLabel.getText());
            }
            Component inner = originalDefault.getTableCellRendererComponent(t, value, selected, focus, row, col);
            var panel = new JPanel(new BorderLayout());
            if (col == 2) {
                panel.add(new JLabel(closeIcon), BorderLayout.EAST);
            }
            panel.add(inner, BorderLayout.CENTER);
            return panel;
        };
        header.setDefaultRenderer(stCompositeRenderer);
        HeaderRendererAdapter.install(table);

        var col0 = table.getColumnModel().getColumn(0);
        var col1 = table.getColumnModel().getColumn(1);
        var col2 = table.getColumnModel().getColumn(2);
        var col3 = table.getColumnModel().getColumn(3);
        require("Commercial Part No".equals(col0.getHeaderValue())
                && "Commercial Part No".equals(col0.getIdentifier())
                && table.getColumn("Commercial Part No") == col0,
            "复合表头安装后 headerValue/identifier 被修改");

        var composite0 = header.getDefaultRenderer().getTableCellRendererComponent(
            table, col0.getHeaderValue(), false, false, -1, 0);
        require(composite0 instanceof JPanel, "复合表头应保持返回 JPanel");
        var center0 = findBorderCenterLabel((JPanel) composite0);
        require(center0 != null && "商用料号".equals(center0.getText()),
            "ST 复合表头内层 JLabel 未翻译为商用料号");
        require(center0.getIcon() != null, "ST 复合表头排序箭头图标丢失");

        var composite1 = header.getDefaultRenderer().getTableCellRendererComponent(
            table, col1.getHeaderValue(), false, false, -1, 1);
        require("Commercial Part No".equals(innerSeenBeforeDelegate.get()),
            "复合表头内层共享 JLabel 再次渲染前未恢复英文原文");
        var center1 = findBorderCenterLabel((JPanel) composite1);
        require(center1 != null && "参考型号".equals(center1.getText()),
            "ST 复合表头 Reference 列未翻译为参考型号");

        var composite2 = header.getDefaultRenderer().getTableCellRendererComponent(
            table, col2.getHeaderValue(), false, false, -1, 2);
        var panel2 = (JPanel) composite2;
        var center2 = findBorderCenterLabel(panel2);
        var east2 = findBorderEastLabel(panel2);
        require(center2 != null && "封装".equals(center2.getText()),
            "ST 复合表头 Package 列未翻译为封装");
        require(east2 != null && east2.getIcon() == closeIcon
                && (east2.getText() == null || east2.getText().isEmpty()),
            "ST 复合表头右侧关闭图标标签被破坏");

        var composite3 = header.getDefaultRenderer().getTableCellRendererComponent(
            table, col3.getHeaderValue(), false, false, -1, 3);
        var center3 = findBorderCenterLabel((JPanel) composite3);
        require(center3 != null && "STM32F407VG".equals(center3.getText()),
            "ST 复合表头硬件型号列出现误译或残留");

        header.setSize(480, 28);
        header.doLayout();
        // CellRendererPane.validate() lays out the nested BorderLayout only on a displayable host.
        var host = new JPanel(new BorderLayout());
        host.add(header);
        host.addNotify();
        try {
            host.setSize(480, 28);
            host.validate();
            require(hasNonUniformPixels(renderToImage(header, 480, 28)), "复合表头未真实绘制像素");
        } finally {
            host.removeNotify();
            host.remove(header);
        }

        // Table data cells must remain untranslated English even when cell text matches header keys.
        var expectedData = new String[] { "STM32F407VGT6", "Reference", "LQFP100", "Commercial Part No" };
        for (int col = 0; col < expectedData.length; col++) {
            var cell = table.prepareRenderer(table.getCellRenderer(0, col), 0, col);
            require(cell instanceof JLabel && expectedData[col].equals(((JLabel) cell).getText()),
                "表格数据单元格不应被表头适配器翻译: col=" + col);
        }

        // 2. Reused composite panel with constructor-fixed JLabel + JCheckBox (AppRegHeaderRenderer / CodeGenSorting pattern).
        var staticPanel = new JPanel(new BorderLayout());
        var staticLabel = new JLabel("Commercial Part No");
        var staticCheck = new JCheckBox("Marketing Status");
        staticPanel.add(staticLabel, BorderLayout.CENTER);
        staticPanel.add(staticCheck, BorderLayout.EAST);
        col1.setHeaderRenderer((t, value, selected, focus, row, col) -> staticPanel);
        for (int attempt = 0; attempt < 2; attempt++) {
            var rendered = col1.getHeaderRenderer().getTableCellRendererComponent(
                table, col1.getHeaderValue(), false, false, -1, 1);
            require(rendered == staticPanel, "静态复合列渲染器未返回原面板");
            require("商用料号".equals(staticLabel.getText()), "静态复合表头标签第 " + attempt + " 次渲染未译为中文");
            require("市场状态".equals(staticCheck.getText()), "静态复合表头复选框第 " + attempt + " 次渲染未译为中文");
        }
        col1.setHeaderRenderer(null);

        // 3. HTML headers: exact dictionary HTML, <br>-split HTML fallback preserving wrapper tags, protected IDs, and suppressed firePropertyChange.
        var exactHtml = header.getDefaultRenderer().getTableCellRendererComponent(
            table, "<html>Commercial<br>Part Number</html>", false, false, -1, 0);
        var exactHtmlLabel = findBorderCenterLabel((JPanel) exactHtml);
        require(exactHtmlLabel != null && "<html>商用<br>料号</html>".equals(exactHtmlLabel.getText()),
            "整段 HTML 词条表头未保留两行译文");

        var splitBrHtml = header.getDefaultRenderer().getTableCellRendererComponent(
            table, "<html><center>Commercial<br>Part No</center></html>", false, false, -1, 0);
        var splitBrLabel = findBorderCenterLabel((JPanel) splitBrHtml);
        require(splitBrLabel != null && "<html><center>商用料号</center></html>".equals(splitBrLabel.getText()),
            "含 <br> 拆行的 HTML 表头未回退整句翻译并保留外层标签");

        var mixedProtectedHtml = header.getDefaultRenderer().getTableCellRendererComponent(
            table, "<html>STM32F407VG<br>Reference</html>", false, false, -1, 1);
        var mixedProtectedLabel = findBorderCenterLabel((JPanel) mixedProtectedHtml);
        require(mixedProtectedLabel != null && "<html>STM32F407VG<br>参考型号</html>".equals(mixedProtectedLabel.getText()),
            "含硬件型号的 HTML 表头未保留型号英文或未翻译文字节点");

        var silentEventHtmlRenderer = new SilentEventHtmlHeaderRenderer();
        col2.setHeaderRenderer(silentEventHtmlRenderer);
        var htmlRendered = col2.getHeaderRenderer().getTableCellRendererComponent(
            table, "<html>Commercial<br>Part No</html>", false, false, -1, 2);
        require(htmlRendered == silentEventHtmlRenderer
                && "<html>商用料号</html>".equals(silentEventHtmlRenderer.getText()),
            "屏蔽属性事件的 HTML 表头标签文本未翻译");
        var referenceHtmlLabel = new JLabel("<html>商用料号</html>");
        referenceHtmlLabel.setFont(silentEventHtmlRenderer.getFont());
        referenceHtmlLabel.setForeground(silentEventHtmlRenderer.getForeground());
        referenceHtmlLabel.setBackground(Color.WHITE);
        referenceHtmlLabel.setOpaque(true);
        require(Arrays.equals(
                pixelsOf(silentEventHtmlRenderer, 140, 32),
                pixelsOf(referenceHtmlLabel, 140, 32)),
            "屏蔽属性事件的 HTML 表头 BasicHTML 视图缓存未同步刷新");
        col2.setHeaderRenderer(null);

        // 4. Silent header.setDefaultRenderer(...) overwrite without calling HeaderRendererAdapter.install again.
        TableCellRenderer silentOverride = (t, value, selected, focus, row, col) -> {
            Component inner = originalDefault.getTableCellRendererComponent(t, value, selected, focus, row, col);
            var wrapper = new JPanel(new BorderLayout());
            wrapper.add(inner, BorderLayout.CENTER);
            return wrapper;
        };
        header.setDefaultRenderer(silentOverride);
        header.getPreferredSize();
        require(header.getDefaultRenderer() != silentOverride,
            "宿主静默覆写 defaultRenderer 后测量前未自动重包装");
        var afterSilentOverride = header.getDefaultRenderer().getTableCellRendererComponent(
            table, "Commercial Part No", false, false, -1, 0);
        var afterSilentLabel = findBorderCenterLabel((JPanel) afterSilentOverride);
        require(afterSilentLabel != null && "商用料号".equals(afterSilentLabel.getText())
                && afterSilentLabel.getIcon() != null,
            "静默覆写 defaultRenderer 后未翻译中文或丢失排序箭头");

        header.updateUI();
        TableCellRenderer postUpdateUiOverride = (t, value, selected, focus, row, col) ->
            new JLabel(value == null ? "" : value.toString());
        header.setDefaultRenderer(postUpdateUiOverride);
        renderToImage(header, 480, 28);
        require(header.getDefaultRenderer() != postUpdateUiOverride,
            "header.updateUI 后再次静默覆写 defaultRenderer 未自动重包装");
        var postUpdateRendered = header.getDefaultRenderer().getTableCellRendererComponent(
            table, "Reference", false, false, -1, 1);
        require(postUpdateRendered instanceof JLabel && "参考型号".equals(((JLabel) postUpdateRendered).getText()),
            "updateUI 后静默覆写的默认表头渲染器未翻译");
    }

    private static JLabel findBorderCenterLabel(JPanel panel) {
        if (panel.getLayout() instanceof BorderLayout layout
                && layout.getLayoutComponent(BorderLayout.CENTER) instanceof JLabel label) {
            return label;
        }
        return findFirstLabel(panel);
    }

    private static JLabel findBorderEastLabel(JPanel panel) {
        if (panel.getLayout() instanceof BorderLayout layout
                && layout.getLayoutComponent(BorderLayout.EAST) instanceof JLabel label) {
            return label;
        }
        return null;
    }

    private static JLabel findFirstLabel(Container container) {
        for (int index = 0; index < container.getComponentCount(); index++) {
            Component child = container.getComponent(index);
            if (child instanceof JLabel label) {
                return label;
            }
            if (child instanceof Container nested) {
                JLabel found = findFirstLabel(nested);
                if (found != null) {
                    return found;
                }
            }
        }
        return null;
    }

    private static void verifyListAndComboBoxRendererAdapter() {
        var allVendors = new VendorItem(-1, "-- All vendors --");
        var microchip = new VendorItem(1, "Microchip");
        var mcuId = new VendorItem(2, "STM32F103C8T6");

        var comboBox = new JComboBox<>(new VendorItem[] { allVendors, microchip, mcuId });
        ListRendererAdapter.install(comboBox);
        var wrappedRenderer = comboBox.getRenderer();
        var comboListeners = comboBox.getPropertyChangeListeners().length;

        ListRendererAdapter.install(comboBox);
        require(comboBox.getRenderer() == wrappedRenderer, "重复安装替换了下拉框渲染器");
        require(comboBox.getPropertyChangeListeners().length == comboListeners, "重复安装泄漏了下拉框监听器");

        require(comboBox.getSelectedItem() == allVendors, "下拉框选中对象模型被破坏");
        require("-- All vendors --".equals(comboBox.getModel().getElementAt(0).name()),
            "下拉框模型元素英文值被修改");

        var dummyList = new JList<VendorItem>();
        var item0 = renderListCell(comboBox.getRenderer(), dummyList, allVendors, 0).getText();
        var item1 = renderListCell(comboBox.getRenderer(), dummyList, microchip, 1).getText();
        var item2 = renderListCell(comboBox.getRenderer(), dummyList, mcuId, 2).getText();
        require("-- 所有厂商 --".equals(item0), "对象模型下拉框默认项未渲染为中文");
        require("Microchip".equals(item1), "对象模型厂商名称不应被翻译或残留译文");
        require("STM32F103C8T6".equals(item2), "硬件型号列表项不应被翻译");

        var customIcon = solidIcon(Color.DARK_GRAY);
        var sharedComboLabel = new JLabel();
        var seenComboEntryText = new AtomicReference<String>();
        ListCellRenderer<VendorItem> customComboRenderer = (list, value, index, selected, focus) -> {
            seenComboEntryText.set(sharedComboLabel.getText());
            sharedComboLabel.setText(value == null ? "" : value.name());
            sharedComboLabel.setIcon(customIcon);
            return sharedComboLabel;
        };
        comboBox.setRenderer(customComboRenderer);
        require(comboBox.getRenderer() != customComboRenderer, "替换下拉框自定义渲染器后未自动重装");

        var customRendered0 = renderListCell(comboBox.getRenderer(), dummyList, allVendors, 0);
        require(customRendered0 == sharedComboLabel && "-- 所有厂商 --".equals(sharedComboLabel.getText()),
            "替换后的自定义下拉框渲染器未翻译对象模型");
        require(sharedComboLabel.getIcon() == customIcon, "自定义下拉框渲染器图标丢失");

        var customRendered1 = renderListCell(comboBox.getRenderer(), dummyList, microchip, 1);
        require("-- All vendors --".equals(seenComboEntryText.get()),
            "共享下拉框 JLabel 再次进入委托前未恢复原文");
        require(customRendered1 == sharedComboLabel && "Microchip".equals(sharedComboLabel.getText()),
            "共享下拉框 JLabel 渲染第二项出现译文残留");

        comboBox.updateUI();
        require("-- 所有厂商 --".equals(renderListCell(comboBox.getRenderer(), dummyList, allVendors, 0).getText()),
            "下拉框 updateUI 后渲染翻译失效");

        comboBox.setSize(180, 28);
        comboBox.doLayout();
        require(hasNonUniformPixels(renderToImage(comboBox, 180, 28)), "下拉框未真实绘制像素");

        var list = new JList<>(new VendorItem[] { allVendors, microchip });
        list.setSelectedIndex(0);
        ListRendererAdapter.install(list);
        var listRenderer = list.getCellRenderer();
        var listListeners = list.getPropertyChangeListeners().length;
        ListRendererAdapter.install(list);
        require(list.getCellRenderer() == listRenderer, "重复安装替换了 JList 渲染器");
        require(list.getPropertyChangeListeners().length == listListeners, "重复安装泄漏了 JList 监听器");
        require(list.getSelectedValue() == allVendors, "JList 选中对象模型被破坏");
        require("-- 所有厂商 --".equals(renderListCell(list.getCellRenderer(), list, allVendors, 0).getText()),
            "JList 首项未渲染为中文");
        require("Microchip".equals(renderListCell(list.getCellRenderer(), list, microchip, 1).getText()),
            "JList 次项被错误翻译");

        ListCellRenderer<VendorItem> replacementListRenderer = (l, value, index, selected, focus) ->
            new JLabel(value == null ? "" : value.name());
        list.setCellRenderer(replacementListRenderer);
        require(list.getCellRenderer() != replacementListRenderer, "替换 JList 渲染器后未自动重装");
        require("-- 所有厂商 --".equals(renderListCell(list.getCellRenderer(), list, allVendors, 0).getText()),
            "替换后的 JList 渲染器未翻译");
    }

    private static void verifyTabHeaderAdapter() {
        var tabs = new JTabbedPane();
        var titles = new String[] {
            "Parameter Settings", "GPIO Settings", "NVIC Settings", "DMA Settings",
        };
        var contents = new JPanel[titles.length];
        for (int index = 0; index < titles.length; index++) {
            contents[index] = new JPanel();
            tabs.addTab(titles[index], contents[index]);
        }

        var icon = solidIcon(Color.BLUE);
        var disabledIcon = solidIcon(Color.GRAY);
        tabs.setIconAt(0, icon);
        tabs.setDisabledIconAt(0, disabledIcon);
        tabs.setEnabledAt(0, false);
        tabs.setForegroundAt(0, Color.BLUE);
        tabs.setToolTipTextAt(0, "Refresh Data");
        tabs.setMnemonicAt(0, KeyEvent.VK_P);
        tabs.setSelectedIndex(2);

        var selectionChanges = new AtomicInteger();
        tabs.addChangeListener(event -> selectionChanges.incrementAndGet());

        TabHeaderAdapter.install(tabs);
        var firstHeader = tabLabel(tabs, 0);
        var propertyListeners = tabs.getPropertyChangeListeners().length;
        var containerListeners = tabs.getContainerListeners().length;
        var changeListeners = tabs.getChangeListeners().length;

        TabHeaderAdapter.install(tabs);
        TabHeaderAdapter.install(tabs);
        require(tabLabel(tabs, 0) == firstHeader, "重复安装重建了页签标题组件");
        require(tabs.getPropertyChangeListeners().length == propertyListeners, "重复安装泄漏了页签属性监听器");
        require(tabs.getContainerListeners().length == containerListeners, "重复安装泄漏了页签容器监听器");
        require(tabs.getChangeListeners().length == changeListeners, "重复安装泄漏了页签状态监听器");

        for (int index = 0; index < titles.length; index++) {
            require(titles[index].equals(tabs.getTitleAt(index)), "页签原始英文标题被修改");
            require(tabs.indexOfTab(titles[index]) == index, "按英文标题查找页签失败");
            require(tabs.getComponentAt(index) == contents[index], "页签内容面板被替换");
        }
        require("参数设置".equals(tabLabel(tabs, 0).getText()), "页签 0 未显示中文");
        require("GPIO 设置".equals(tabLabel(tabs, 1).getText()), "页签 1 未显示中文");
        require("NVIC 设置".equals(tabLabel(tabs, 2).getText()), "页签 2 未显示中文");
        require("DMA 设置".equals(tabLabel(tabs, 3).getText()), "页签 3 未显示中文");

        require(firstHeader.getIcon() == icon, "页签图标丢失");
        require(firstHeader.getDisabledIcon() == disabledIcon, "页签禁用图标丢失");
        require(!firstHeader.isEnabled(), "禁用页签标题状态错误");
        require(Color.BLUE.equals(firstHeader.getForeground()), "页签前景色丢失");
        require("刷新数据".equals(firstHeader.getToolTipText()), "页签提示文本未翻译");
        require("Refresh Data".equals(tabs.getToolTipTextAt(0)), "页签原始英文提示被修改");
        require(tabs.getMnemonicAt(0) == KeyEvent.VK_P, "页签助记符被修改");
        require(tabs.getSelectedIndex() == 2 && selectionChanges.get() == 0, "安装页签适配器触发了选中切换");

        tabs.setTitleAt(0, "Configuration");
        require(tabs.getTabComponentAt(0) == firstHeader, "动态改标题不应重建页签标题组件");
        require("配置".equals(firstHeader.getText()), "动态修改页签标题未实时同步中文");
        require("Configuration".equals(tabs.getTitleAt(0)), "动态修改后的页签原始标题被篡改");

        tabs.setTitleAt(0, "Custom Peripheral");
        require(tabs.getTabComponentAt(0) == null, "切换为无译文标题时未恢复默认渲染");
        require("Custom Peripheral".equals(tabs.getTitleAt(0)), "无译文页签原始标题被修改");

        tabs.setTitleAt(0, "Parameter Settings");
        require("参数设置".equals(tabLabel(tabs, 0).getText()), "恢复可译标题后未自动重装中文标题");

        tabs.setTabComponentAt(0, null);
        require("参数设置".equals(tabLabel(tabs, 0).getText()), "宿主清空 tabComponent 后未自动重装");

        tabs.setEnabled(false);
        require(!tabLabel(tabs, 2).isEnabled(), "禁用整个页签栏时标题未同步禁用");
        tabs.setEnabled(true);
        tabs.setEnabledAt(0, true);
        tabs.setIconAt(0, disabledIcon);
        TabHeaderAdapter.install(tabs);
        require(tabLabel(tabs, 0).isEnabled() && tabLabel(tabs, 0).getIcon() == disabledIcon,
            "重同步后页签启用状态和图标未更新");

        tabs.addTab("Linker Settings", new JPanel());
        int addedIndex = tabs.indexOfTab("Linker Settings");
        require(addedIndex == 4, "动态新增页签查找失败");
        require("链接器设置".equals(tabLabel(tabs, addedIndex).getText()), "动态新增页签未自动汉化");

        tabs.removeTabAt(0);
        require("GPIO 设置".equals(tabLabel(tabs, 0).getText()), "移除页签后剩余页签标题错位");

        var customHeader = new JPanel();
        var customLabel = new JLabel("DMA Settings");
        var closeButton = new JButton("x");
        customHeader.add(customLabel);
        customHeader.add(closeButton);
        tabs.addTab("DMA Settings", new JPanel());
        int customIndex = tabs.getTabCount() - 1;
        tabs.setTabComponentAt(customIndex, customHeader);
        tabs.addTab("STM32F407VG", new JPanel());
        int mcuIndex = tabs.getTabCount() - 1;
        TabHeaderAdapter.install(tabs);

        require(tabs.getTabComponentAt(customIndex) == customHeader, "宿主自定义 tabComponent 被覆盖");
        require(customHeader.getComponentCount() == 2 && customHeader.getComponent(1) == closeButton,
            "宿主自定义 tabComponent 结构被破坏");
        require("DMA Settings".equals(customLabel.getText()), "TabHeaderAdapter 不应修改宿主自定义标签文本");
        require(tabs.getTabComponentAt(mcuIndex) == null, "未译硬件型号页签不应安装自定义标题组件");
    }

    private static void verifyBorderAdapter() {
        var font = new Font(Font.SANS_SERIF, Font.PLAIN, 12);
        var originalBorder = BorderFactory.createTitledBorder("GPIO Settings");
        var panel = createBorderPanel(font, originalBorder);

        BorderAdapter.install(panel);
        var wrappedBorder = panel.getBorder();
        var borderListeners = panel.getPropertyChangeListeners("border").length;

        BorderAdapter.install(panel);
        BorderAdapter.install(panel);
        require(panel.getBorder() == wrappedBorder, "重复安装重建了边框包装器");
        require(panel.getPropertyChangeListeners("border").length == borderListeners,
            "重复安装泄漏了边框监听器");
        require(wrappedBorder instanceof TitledBorder, "边框包装后丧失 TitledBorder 类型");
        require("GPIO Settings".equals(((TitledBorder) wrappedBorder).getTitle()), "边框包装器 getter 未保留英文");
        require("GPIO Settings".equals(originalBorder.getTitle()), "原始 TitledBorder 标题被修改");

        var expectedGpio = createBorderPanel(font, BorderFactory.createTitledBorder("GPIO 设置"));
        require(((TitledBorder) wrappedBorder).getMinimumSize(panel)
                .equals(((TitledBorder) expectedGpio.getBorder()).getMinimumSize(expectedGpio)),
            "边框最小测量尺寸未按中文标题计算");
        require(Arrays.equals(pixelsOf(panel, 260, 80), pixelsOf(expectedGpio, 260, 80)),
            "边框实际绘制像素与中文标题不一致");

        originalBorder.setTitle("Linker Settings");
        require("Linker Settings".equals(((TitledBorder) panel.getBorder()).getTitle()),
            "通过原始引用改标题后包装器 getter 未同步");
        var expectedLinker = createBorderPanel(font, BorderFactory.createTitledBorder("链接器设置"));
        require(Arrays.equals(pixelsOf(panel, 260, 80), pixelsOf(expectedLinker, 260, 80)),
            "通过原始引用动态修改标题后绘制未更新为中文");

        ((TitledBorder) panel.getBorder()).setTitle("Configuration");
        require("Configuration".equals(originalBorder.getTitle()), "通过包装器改标题未转发到原始边框");
        var expectedConfig = createBorderPanel(font, BorderFactory.createTitledBorder("配置"));
        require(Arrays.equals(pixelsOf(panel, 260, 80), pixelsOf(expectedConfig, 260, 80)),
            "通过包装器动态修改标题后绘制未更新为中文");

        var spyBorder = new SpyTitledBorder("GPIO Settings");
        panel.setBorder(spyBorder);
        require(panel.getBorder() == spyBorder, "自定义边框不应被替换");
        require(Arrays.equals(pixelsOf(panel, 260, 80), pixelsOf(expectedGpio, 260, 80)),
            "自定义边框内部的标准标签未绘制中文");
        require("GPIO Settings".equals(spyBorder.lastPaintedTitle), "绘制期间不应临时改写自定义边框标题");
        require("GPIO Settings".equals(spyBorder.getTitle())
            && "GPIO Settings".equals(((TitledBorder) panel.getBorder()).getTitle()),
            "自定义 TitledBorder 子类绘制后未恢复原始英文标题");

        var compound = BorderFactory.createCompoundBorder(
            BorderFactory.createEmptyBorder(4, 4, 4, 4),
            BorderFactory.createTitledBorder("DMA Settings"));
        panel.setBorder(compound);
        require(panel.getBorder() instanceof CompoundBorder, "复合边框包装后丧失 CompoundBorder 类型");
        var wrappedInside = ((CompoundBorder) panel.getBorder()).getInsideBorder();
        require(wrappedInside instanceof TitledBorder
            && "DMA Settings".equals(((TitledBorder) wrappedInside).getTitle()),
            "复合边框内层 TitledBorder getter 未保留英文");
        var expectedCompound = createBorderPanel(font, BorderFactory.createCompoundBorder(
            BorderFactory.createEmptyBorder(4, 4, 4, 4),
            BorderFactory.createTitledBorder("DMA 设置")));
        require(Arrays.equals(pixelsOf(panel, 260, 80), pixelsOf(expectedCompound, 260, 80)),
            "复合边框实际绘制未呈现中文标题");

        Border plainBorder = BorderFactory.createEmptyBorder(2, 2, 2, 2);
        var plainPanel = new JPanel();
        plainPanel.setBorder(plainBorder);
        BorderAdapter.install(plainPanel);
        require(plainPanel.getBorder() == plainBorder, "不含 TitledBorder 的普通边框不应被包装");
    }

    @SuppressWarnings({ "rawtypes", "unchecked" })
    private static JLabel renderListCell(
            ListCellRenderer renderer,
            JList<?> list,
            Object value,
            int index) {
        Component rendered = renderer.getListCellRendererComponent(list, value, index, false, false);
        require(rendered instanceof JLabel, "列表渲染器未返回 JLabel");
        return (JLabel) rendered;
    }

    private static JLabel tabLabel(JTabbedPane tabs, int index) {
        Component header = tabs.getTabComponentAt(index);
        require(header instanceof JLabel, "页签未安装中文标题组件");
        return (JLabel) header;
    }

    private static JPanel createBorderPanel(Font font, Border border) {
        var panel = new JPanel();
        panel.setFont(font);
        panel.setBackground(Color.WHITE);
        panel.setForeground(Color.BLACK);
        panel.setOpaque(true);
        panel.setBorder(border);
        panel.setSize(new Dimension(260, 80));
        panel.doLayout();
        return panel;
    }

    private static Icon solidIcon(Color color) {
        var image = new BufferedImage(8, 8, BufferedImage.TYPE_INT_ARGB);
        var graphics = image.createGraphics();
        try {
            graphics.setColor(color);
            graphics.fillRect(0, 0, 8, 8);
        } finally {
            graphics.dispose();
        }
        return new ImageIcon(image);
    }

    private static BufferedImage renderToImage(Component component, int width, int height) {
        component.setSize(width, height);
        component.doLayout();
        var image = new BufferedImage(width, height, BufferedImage.TYPE_INT_ARGB);
        var graphics = image.createGraphics();
        try {
            graphics.setColor(Color.WHITE);
            graphics.fillRect(0, 0, width, height);
            component.paint(graphics);
        } finally {
            graphics.dispose();
        }
        return image;
    }

    private static int[] pixelsOf(Component component, int width, int height) {
        var image = renderToImage(component, width, height);
        return image.getRGB(0, 0, width, height, null, 0, width);
    }

    private static boolean hasNonUniformPixels(BufferedImage image) {
        int first = image.getRGB(0, 0);
        for (int y = 0; y < image.getHeight(); y++) {
            for (int x = 0; x < image.getWidth(); x++) {
                if (image.getRGB(x, y) != first) {
                    return true;
                }
            }
        }
        return false;
    }

    private static void require(boolean condition, String message) {
        if (!condition) {
            throw new AssertionError(message);
        }
    }

    private record VendorItem(int id, String name) {
        @Override
        public String toString() {
            return name;
        }
    }

    private static final class SilentEventHtmlHeaderRenderer extends JLabel implements TableCellRenderer {
        SilentEventHtmlHeaderRenderer() {
            setFont(new Font(Font.SANS_SERIF, Font.PLAIN, 12));
            setForeground(Color.BLACK);
            setBackground(Color.WHITE);
            setOpaque(true);
        }

        @Override
        protected void firePropertyChange(String propertyName, Object oldValue, Object newValue) {
            // Simulate optimized cell renderers that suppress text PropertyChangeEvents.
        }

        @Override
        public Component getTableCellRendererComponent(
                JTable table, Object value, boolean isSelected, boolean hasFocus, int row, int column) {
            String text = value == null ? "" : value.toString();
            setText(text);
            BasicHTML.updateRenderer(this, text);
            return this;
        }
    }

    private static final class SpyTitledBorder extends TitledBorder {
        private String lastPaintedTitle;

        SpyTitledBorder(String title) {
            super(title);
        }

        @Override
        public void paintBorder(Component c, Graphics g, int x, int y, int width, int height) {
            lastPaintedTitle = getTitle();
            super.paintBorder(c, g, x, y, width, height);
        }
    }
}
