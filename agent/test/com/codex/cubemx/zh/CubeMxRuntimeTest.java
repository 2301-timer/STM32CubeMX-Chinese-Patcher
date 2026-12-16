package com.codex.cubemx.zh;

import java.awt.EventQueue;
import java.awt.image.BufferedImage;
import java.util.Arrays;
import java.util.Map;
import javax.swing.JButton;
import javax.swing.JCheckBox;
import javax.swing.JComboBox;
import javax.swing.JComponent;
import javax.swing.JRadioButton;
import javax.swing.JLabel;
import javax.swing.JList;
import javax.swing.LookAndFeel;
import javax.swing.UIManager;
import javax.swing.plaf.ButtonUI;

// Compiled without the ST stubs. Only run with the isolated installation on the classpath.
public final class CubeMxRuntimeTest {
    private static final Map<String, String> HOME = Map.of(
        "ACCESS TO MCU SELECTOR", "打开 MCU 选择器",
        "ACCESS TO BOARD SELECTOR", "打开开发板选择器",
        "ACCESS TO EXAMPLE SELECTOR", "打开示例选择器",
        "ACCESS TO CROSS SELECTOR", "打开交叉选择器",
        "ACCESS TO COMPARE PROJECTS", "比较工程",
        "CHECK FOR UPDATES", "检查更新",
        "INSTALL / REMOVE", "安装 / 移除");

    public static void main(String[] args) throws Exception {
        EventQueue.invokeAndWait(() -> {
            try {
                var theme = Class.forName("com.st.microxplorer.customgui.STLookAndFeel");
                for (boolean purple : new boolean[] { false, true }) {
                    theme.getMethod("setPurplePalette", boolean.class).invoke(null, purple);
                    UIManager.setLookAndFeel((LookAndFeel) theme.getConstructor().newInstance());
                    for (var entry : HOME.entrySet()) {
                        verifyButton(entry.getKey(), entry.getValue());
                    }
                    verifyVendor();
                    verifyTaskPane();
                    verifyPartNumberSearch();
                    verifyProjectCheckBox();
                    verifyChoice(new JCheckBox("Collapse All"), new JCheckBox("全部折叠"), "STCheckBoxUI");
                    verifyChoice(new JRadioButton("Default Theme"), new JRadioButton("默认主题"), "STRadioButtonUI");
                }
            } catch (Exception failure) {
                throw new AssertionError(failure);
            }
        });
        System.out.println("ST runtime checks passed");
    }

    private static void verifyButton(String source, String target) throws Exception {
        var stType = Class.forName("com.st.microxplorer.stobjectsui.STButtonUI");
        var button = new JButton(source);
        var reference = new JButton(target);
        reference.setUI((ButtonUI) stType.getConstructor().newInstance());
        if (!stType.isInstance(button.getUI()) || !button.getPreferredSize().equals(reference.getPreferredSize())
                || !Arrays.equals(pixels(button), pixels(reference))) {
            throw new AssertionError("ST button display mismatch: " + source + " (" + button.getUI() + ")");
        }
        var actions = new java.util.ArrayList<String>();
        button.addActionListener(event -> actions.add(event.getActionCommand()));
        button.doClick(0);
        if (!actions.equals(java.util.List.of(source)) || !source.equals(button.getText())) {
            throw new AssertionError("ST button action mismatch: " + source);
        }
    }

    private static void verifyProjectCheckBox() throws Exception {
        var name = "com.st.microxplorer.plugins.projectmanager.gui.WhiteTextCheckBox";
        if ("6.18.0-RC3".equals(System.getProperty("cubemx.test.build"))
                && CubeMxRuntimeTest.class.getClassLoader().getResource(name.replace('.', '/') + ".class") == null) {
            System.out.println("6.18.0-RC3: WhiteTextCheckBox not present; skipping this control");
            return;
        }
        var type = Class.forName(name);
        var box = (JCheckBox) type.getConstructor().newInstance();
        var reference = (JCheckBox) type.getConstructor().newInstance();
        box.setText("Generate Under Root");
        reference.setText("在根目录下生成");
        var panel = new javax.swing.JPanel();
        panel.add(box);
        panel.add(reference);
        UiInstaller.installTree(box);
        if (!Arrays.equals(pixels(box), pixels(reference)) || !"Generate Under Root".equals(box.getText())) {
            throw new AssertionError("project checkbox display or original text mismatch");
        }
        box.doClick(0);
        if (!box.isSelected() || !"Generate Under Root".equals(box.getActionCommand())) {
            throw new AssertionError("project checkbox action changed");
        }
    }

    private static void verifyPartNumberSearch() throws Exception {
        var type = Class.forName("com.st.microxplorer.mcufinder.gui.mcuselector.McuSearchPNPanel");
        var panel = (JComponent) type.getConstructor(String.class, java.util.List.class)
            .newInstance("Commercial Part Number", java.util.List.of("STM32F103C8T6", "STM32C011D6Y6"));
        UiInstaller.installTree(panel);
        var combo = (JComboBox<?>) type.getMethod("getAutoCompleteCB").invoke(panel);
        var preferred = panel.getPreferredSize();
        for (int extra : new int[] {0, 64, 180}) {
            panel.setSize(preferred.width + extra, preferred.height);
            panel.doLayout();
            if (panel.getMaximumSize().width < preferred.width || combo.getWidth() <= 0
                    || combo.getX() < 0 || (long) combo.getX() + combo.getWidth() > panel.getWidth()) {
                throw new AssertionError("Part number search outside selector: " + combo.getBounds());
            }
        }
    }

    private static void verifyTaskPane() throws Exception {
        var type = Class.forName("org.jdesktop.swingx.JXTaskPane");
        var pane = (JComponent) type.getConstructor().newInstance();
        var reference = (JComponent) type.getConstructor().newInstance();
        var setTitle = type.getMethod("setTitle", String.class);
        setTitle.invoke(pane, "MCU/MPU Filters");
        setTitle.invoke(reference, "MCU/MPU 筛选器");
        UiInstaller.installTree(pane);
        if (!Arrays.equals(pixels(pane), pixels(reference))
                || !"MCU/MPU Filters".equals(type.getMethod("getTitle").invoke(pane))) {
            throw new AssertionError("JXTaskPane display or title mismatch");
        }
        var panel = new javax.swing.JPanel();
        panel.putClientProperty(TranslationContext.SCOPE_PROPERTY, "mcu-selector");
        panel.add(pane);
        setTitle.invoke(pane, "Package");
        setTitle.invoke(reference, "封装");
        UiInstaller.installTree(panel);
        if (!Arrays.equals(pixels(pane), pixels(reference))
                || !"Package".equals(type.getMethod("getTitle").invoke(pane))) {
            throw new AssertionError("JXTaskPane missing selector scope");
        }
    }

    private static void verifyChoice(javax.swing.AbstractButton button, javax.swing.AbstractButton reference,
            String type) throws Exception {
        String source = button.getText();
        var st = Class.forName("com.st.microxplorer.stobjectsui." + type);
        reference.setUI((ButtonUI) st.getConstructor().newInstance());
        // STCheckIcon reads its parent's background while drawing.
        var panel = new javax.swing.JPanel();
        panel.add(button);
        panel.add(reference);
        button.setSelected(true);
        reference.setSelected(true);
        if (!st.isInstance(button.getUI()) || !Arrays.equals(pixels(button), pixels(reference))
                || !source.equals(button.getText())) {
            throw new AssertionError(type + " display or selection mismatch");
        }
    }

    private static int[] pixels(JComponent component) {
        component.setSize(360, 48);
        component.doLayout();
        var image = new BufferedImage(360, 48, BufferedImage.TYPE_INT_ARGB);
        var graphics = image.createGraphics();
        try {
            component.paint(graphics);
        } finally {
            graphics.dispose();
        }
        return image.getRGB(0, 0, 360, 48, null, 0, 360);
    }

    private static void verifyVendor() throws Exception {
        var type = Class.forName("com.st.microxplorer.mcufinder.db.crossselector.McuVendor");
        var vendor = type.getConstructor(int.class, String.class).newInstance(-1, "-- All vendors --");
        var combo = new JComboBox<>(new Object[] { vendor });
        UiInstaller.installTree(combo);
        var view = combo.getRenderer().getListCellRendererComponent(new JList<>(), vendor, -1, false, false);
        if (!(view instanceof JLabel label) || !"-- 所有厂商 --".equals(label.getText())
                || combo.getSelectedItem() != vendor || !"-- All vendors --".equals(vendor.toString())) {
            throw new AssertionError("McuVendor display or selection mismatch");
        }
    }
}
