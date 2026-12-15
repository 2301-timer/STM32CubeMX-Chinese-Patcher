package com.codex.cubemx.zh;

import com.codex.cubemx.zh.ui.ChineseLabelUI;
import com.st.microxplorer.maingui.MainPanel;
import com.st.microxplorer.plugins.updater.gui.NewLibManagerDialog;
import java.awt.EventQueue;
import java.awt.GraphicsEnvironment;
import java.util.concurrent.FutureTask;
import javax.swing.JDialog;
import javax.swing.JLabel;
import javax.swing.JPanel;
import javax.swing.JTabbedPane;
import javax.swing.JTextField;
import javax.swing.SwingUtilities;
import javax.swing.UIManager;
import javax.swing.plaf.metal.MetalLookAndFeel;

public final class PluginTabCompatibilityTest {
    public static void main(String[] args) throws Exception {
        var tabs = new FutureTask<>(() -> {
            require(EventQueue.isDispatchThread(), "EDT");
            require(new JLabel().getUI() instanceof ChineseLabelUI, "premain did not bind the label UI");
            verifyPluginHeader();
            verifyWindows();
            TranslationEngineTest.run();
            DelegateTest.run();
            RendererTest.run();

            var container = new JPanel();
            var dynamic = new JTabbedPane();
            dynamic.addTab("Project Manager", new JPanel());
            container.add(dynamic);
            return dynamic;
        });
        EventQueue.invokeAndWait(tabs);
        var dynamic = tabs.get();
        EventQueue.invokeAndWait(() -> {
            require(dynamic.getTabComponentAt(0) != null, "new subtree was not adapted");
            require(dynamic.indexOfTab("Project Manager") == 0, "dynamic tab lookup failed");
            verifyThemeChange();
        });
        System.out.println("Agent tests passed");
    }

    private static void verifyPluginHeader() {
        var panel = new MainPanel();
        var header = panel.getTabComponent();
        var original = (JLabel) header.getComponent(0);
        var field = new JTextField("Project Manager");
        panel.add(field);
        UiInstaller.installTree(panel);
        UiInstaller.installTree(panel);
        require(header.getComponentCount() == 1 && header.getComponent(0) == original, "altered plugin tree");
        require("Project Manager".equals(original.getText()), "modified label text");
        require("Project Manager".equals(panel.getSelectedPluginView()), "selection lookup failed");
        require("Project Manager".equals(panel.getPluginView(0)), "indexed lookup failed");
        require(original.getPreferredSize().equals(new JLabel("工程管理器").getPreferredSize()), "plugin layout");
        require("Project Manager".equals(field.getText()), "input changed");
    }

    private static void verifyThemeChange() {
        try {
            var label = new JLabel("Project Manager");
            UIManager.setLookAndFeel(new javax.swing.plaf.nimbus.NimbusLookAndFeel());
            SwingUtilities.updateComponentTreeUI(label);
            require(!(label.getUI() instanceof ChineseLabelUI), "overrode a custom look and feel");
            require("Project Manager".equals(label.getText()), "fallback modified text");
            UIManager.setLookAndFeel(new MetalLookAndFeel());
            SwingUtilities.updateComponentTreeUI(label);
            require(label.getUI() instanceof ChineseLabelUI, "lost delegate on look and feel change");
            require(label.getPreferredSize().equals(new JLabel("工程管理器").getPreferredSize()), "theme layout");
            require("Project Manager".equals(label.getText()), "theme change modified text");
        } catch (Exception failure) {
            throw new AssertionError(failure);
        }
    }

    private static void verifyWindows() {
        if (GraphicsEnvironment.isHeadless()) {
            System.out.println("Headless: skipping dialog title checks");
            return;
        }
        var updater = new NewLibManagerDialog();
        var standard = new JDialog();
        try {
            int reads = updater.getTitleReads();
            UiInstaller.installTree(updater);
            require(updater.getTitleReads() == reads, "accessed updater title");
            standard.setTitle("About STM32CubeMX");
            UiInstaller.installTree(standard);
            require("关于 STM32CubeMX".equals(standard.getTitle()), "standard dialog title");
        } finally {
            updater.dispose();
            standard.dispose();
        }
    }

    private static void require(boolean condition, String message) {
        if (!condition) {
            throw new AssertionError(message);
        }
    }
}
