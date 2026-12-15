package com.codex.cubemx.zh;

import com.codex.cubemx.zh.ui.ChineseButtonUI;
import com.codex.cubemx.zh.ui.ChineseCheckBoxMenuItemUI;
import com.codex.cubemx.zh.ui.ChineseCheckBoxUI;
import com.codex.cubemx.zh.ui.ChineseLabelUI;
import com.codex.cubemx.zh.ui.ChineseMenuItemUI;
import com.codex.cubemx.zh.ui.ChineseMenuUI;
import com.codex.cubemx.zh.ui.ChineseRadioButtonMenuItemUI;
import com.codex.cubemx.zh.ui.ChineseRadioButtonUI;
import com.codex.cubemx.zh.ui.ChineseToggleButtonUI;
import java.awt.Color;
import java.awt.EventQueue;
import java.awt.event.InputEvent;
import java.awt.event.KeyEvent;
import java.awt.image.BufferedImage;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import javax.swing.JButton;
import javax.swing.JCheckBox;
import javax.swing.JCheckBoxMenuItem;
import javax.swing.JComponent;
import javax.swing.JLabel;
import javax.swing.JMenu;
import javax.swing.JMenuBar;
import javax.swing.JMenuItem;
import javax.swing.JPopupMenu;
import javax.swing.JRadioButton;
import javax.swing.JRadioButtonMenuItem;
import javax.swing.JToggleButton;
import javax.swing.KeyStroke;
import javax.swing.plaf.basic.BasicCheckBoxMenuItemUI;
import javax.swing.plaf.basic.BasicMenuItemUI;
import javax.swing.plaf.basic.BasicMenuUI;
import javax.swing.plaf.metal.MetalButtonUI;
import javax.swing.plaf.metal.MetalCheckBoxUI;
import javax.swing.plaf.metal.MetalLabelUI;
import javax.swing.plaf.metal.MetalRadioButtonUI;
import javax.swing.plaf.metal.MetalToggleButtonUI;

public final class DelegateTest {
    private DelegateTest() {
    }

    static void run() throws Exception {
        require(EventQueue.isDispatchThread(), "DelegateTest must run on EDT");
        verifyLabels();
        verifySelectorCount();
        verifyGenerationMessage();
        verifyButtons();
        verifyToggleCheckAndRadio();
        verifyMenus();
    }

    private static void verifyGenerationMessage() {
        var panel = new javax.swing.JPanel();
        var message = new javax.swing.JTextPane();
        panel.add(message);
        message.setContentType("text/html");
        message.putClientProperty(javax.swing.JEditorPane.HONOR_DISPLAY_PROPERTIES, Boolean.TRUE);
        message.setText("<html> <b><br> The Code is successfully generated under : </br> </b>");
        var originalUi = message.getUI();
        UiInstaller.installTree(panel);
        require(message.getUI() == originalUi, "editable HTML intercepted");
        message.setEditable(false);
        var document = message.getDocument();
        var english = message.getText();
        var before = pixels(message, 450, 48);
        UiInstaller.installTree(panel);
        require(message.getUI() instanceof com.codex.cubemx.zh.ui.GenerationMessageUI,
            "generation success not detected");
        require(!Arrays.equals(before, pixels(message, 450, 48)), "generation message not painted");
        require(message.getDocument() == document && english.equals(message.getText()), "report text mutated");
        var path = new javax.swing.JTextPane();
        path.setContentType("text/html");
        path.putClientProperty(javax.swing.JEditorPane.HONOR_DISPLAY_PROPERTIES, Boolean.TRUE);
        path.setText("<html><b>E:/Projects/Project Manager/ZhF103</b></html>");
        path.setEditable(false);
        panel.add(path);
        var pathUi = path.getUI();
        UiInstaller.installTree(panel);
        require(path.getUI() == pathUi, "project path intercepted");
    }

    private static void verifySelectorCount() {
        var panel = new com.st.microxplorer.mcufinder.gui.selector.MultiScanPanel();
        var count = panel.getNbItemText();
        var reference = new javax.swing.JTextField();
        reference.setEditable(false);
        reference.setOpaque(false);
        reference.setBorder(null);
        panel.add(reference);
        var originalUi = reference.getUI();
        var document = count.getDocument();
        UiInstaller.installTree(panel);
        require(count.getBorder() == null && !count.isOpaque(), "counter style changed");
        for (int n : new int[] {11472, 1}) {
            var source = "Examples List: " + n + (n == 1 ? " item" : " items");
            count.setText(source);
            reference.setText(source);
            var english = pixels(reference, 320, 32);
            reference.setText("示例列表：" + n + " 项");
            var chinese = pixels(reference, 320, 32);
            var actual = pixels(count, 320, 32);
            require(!Arrays.equals(english, actual), "selector count still English");
            require(Arrays.equals(chinese, actual), "selector count differs from Chinese reference");
            require(count.getDocument() == document && source.equals(count.getText()), "count model changed");
            require(reference.getUI() == originalUi, "unrelated read-only text field intercepted");
        }
        count.setEditable(true);
        reference.setEditable(true);
        reference.setText(count.getText());
        require(Arrays.equals(pixels(count, 320, 32), pixels(reference, 320, 32)), "editable count translated");
    }

    private static void verifyLabels() {
        var label = new JLabel("Project Manager");
        require(label.getUI() instanceof ChineseLabelUI, "JLabel did not install ChineseLabelUI");
        require("Project Manager".equals(label.getText()), "JLabel text mutated");

        var chineseRef = new JLabel("工程管理器");
        chineseRef.setUI(new MetalLabelUI());
        var englishRef = new JLabel("Project Manager");
        englishRef.setUI(new MetalLabelUI());
        require(label.getPreferredSize().equals(chineseRef.getPreferredSize()), "JLabel preferredSize mismatch");
        require(Arrays.equals(pixels(label, 220, 32), pixels(chineseRef, 220, 32)), "JLabel pixels mismatch");
        require(!Arrays.equals(pixels(label, 220, 32), pixels(englishRef, 220, 32)), "JLabel still painted English");

        var disabledLabel = new JLabel("Refresh Data");
        disabledLabel.setEnabled(false);
        var disabledRef = new JLabel("刷新数据");
        disabledRef.setEnabled(false);
        disabledRef.setUI(new MetalLabelUI());
        require("Refresh Data".equals(disabledLabel.getText()), "disabled JLabel text mutated");
        require(Arrays.equals(pixels(disabledLabel, 220, 32), pixels(disabledRef, 220, 32)),
            "disabled JLabel pixels mismatch");

        var htmlLabel = new JLabel("<html>Open Existing Projects</html>");
        var htmlRef = new JLabel("<html>打开现有工程</html>");
        htmlRef.setUI(new MetalLabelUI());
        require("<html>Open Existing Projects</html>".equals(htmlLabel.getText()), "HTML JLabel text mutated");
        require(htmlLabel.getPreferredSize().equals(htmlRef.getPreferredSize()), "HTML JLabel preferredSize mismatch");
        int[] initialHtmlPixels = pixels(htmlLabel, 240, 36);
        require(Arrays.equals(initialHtmlPixels, pixels(htmlRef, 240, 36)), "HTML JLabel pixels mismatch");

        htmlLabel.setForeground(Color.BLUE);
        htmlRef.setForeground(Color.BLUE);
        int[] blueHtmlPixels = pixels(htmlLabel, 240, 36);
        require(Arrays.equals(blueHtmlPixels, pixels(htmlRef, 240, 36)), "HTML JLabel foreground sync mismatch");
        require(!Arrays.equals(initialHtmlPixels, blueHtmlPixels), "HTML JLabel foreground color did not update");

        htmlLabel.updateUI();
        require(htmlLabel.getUI() instanceof ChineseLabelUI, "HTML JLabel lost UI on updateUI");
        require("<html>Open Existing Projects</html>".equals(htmlLabel.getText()), "HTML JLabel text mutated on updateUI");
        require(Arrays.equals(pixels(htmlLabel, 240, 36), pixels(htmlRef, 240, 36)),
            "HTML JLabel pixels mismatch after updateUI");

        var chipLabel = new JLabel("STM32F103C8T6");
        var chipRef = new JLabel("STM32F103C8T6");
        chipRef.setUI(new MetalLabelUI());
        require("STM32F103C8T6".equals(chipLabel.getText()), "hardware id mutated");
        require(Arrays.equals(pixels(chipLabel, 200, 32), pixels(chipRef, 200, 32)), "hardware id pixels mismatch");
    }

    private static void verifyButtons() {
        var button = new JButton("CHECK FOR UPDATES");
        require(button.getUI() instanceof ChineseButtonUI, "JButton did not install ChineseButtonUI");
        require("CHECK FOR UPDATES".equals(button.getText()), "JButton text mutated");
        require("CHECK FOR UPDATES".equals(button.getActionCommand()), "JButton actionCommand mutated");

        var chineseRef = new JButton("检查更新");
        chineseRef.setUI(new MetalButtonUI());
        var englishRef = new JButton("CHECK FOR UPDATES");
        englishRef.setUI(new MetalButtonUI());
        require(button.getPreferredSize().equals(chineseRef.getPreferredSize()), "JButton preferredSize mismatch");
        require(Arrays.equals(pixels(button, 240, 36), pixels(chineseRef, 240, 36)), "JButton pixels mismatch");
        require(!Arrays.equals(pixels(button, 240, 36), pixels(englishRef, 240, 36)), "JButton painted English");

        var events = new ArrayList<String>();
        button.addActionListener(event -> events.add(event.getActionCommand() + "|" + ((JButton) event.getSource()).getText()));
        button.doClick(0);
        require(events.equals(List.of("CHECK FOR UPDATES|CHECK FOR UPDATES")), "JButton action mismatch");

        var htmlButton = new JButton("<html>Open Existing Projects</html>");
        var htmlRef = new JButton("<html>打开现有工程</html>");
        htmlRef.setUI(new MetalButtonUI());
        require("<html>Open Existing Projects</html>".equals(htmlButton.getText()), "HTML JButton text mutated");
        require(htmlButton.getPreferredSize().equals(htmlRef.getPreferredSize()), "HTML JButton preferredSize mismatch");
        require(Arrays.equals(pixels(htmlButton, 240, 40), pixels(htmlRef, 240, 40)), "HTML JButton pixels mismatch");
    }

    private static void verifyToggleCheckAndRadio() {
        var toggle = new JToggleButton("Expand All");
        require(toggle.getUI() instanceof ChineseToggleButtonUI, "JToggleButton did not install ChineseToggleButtonUI");
        var toggleRef = new JToggleButton("全部展开");
        toggleRef.setUI(new MetalToggleButtonUI());
        require("Expand All".equals(toggle.getText()), "JToggleButton text mutated");
        require(toggle.getPreferredSize().equals(toggleRef.getPreferredSize()), "JToggleButton preferredSize mismatch");
        require(Arrays.equals(pixels(toggle, 200, 36), pixels(toggleRef, 200, 36)), "JToggleButton pixels mismatch");

        var toggleCommands = new ArrayList<String>();
        toggle.addActionListener(event -> toggleCommands.add(event.getActionCommand()));
        toggle.doClick(0);
        toggleRef.setSelected(true);
        require(toggle.isSelected() && toggleCommands.equals(List.of("Expand All")), "JToggleButton click mismatch");
        require(Arrays.equals(pixels(toggle, 200, 36), pixels(toggleRef, 200, 36)),
            "selected JToggleButton pixels mismatch");

        var checkBox = new JCheckBox("Collapse All", true);
        require(checkBox.getUI() instanceof ChineseCheckBoxUI, "JCheckBox did not install ChineseCheckBoxUI");
        var checkRef = new JCheckBox("全部折叠", true);
        checkRef.setUI(new MetalCheckBoxUI());
        require("Collapse All".equals(checkBox.getText()), "JCheckBox text mutated");
        require(checkBox.getPreferredSize().equals(checkRef.getPreferredSize()), "JCheckBox preferredSize mismatch");
        require(Arrays.equals(pixels(checkBox, 200, 32), pixels(checkRef, 200, 32)), "JCheckBox pixels mismatch");
        var checkCommands = new ArrayList<String>();
        checkBox.addActionListener(event -> checkCommands.add(event.getActionCommand()));
        checkBox.doClick(0);
        require(!checkBox.isSelected() && checkCommands.equals(List.of("Collapse All")), "JCheckBox click mismatch");

        var radio = new JRadioButton("Default Theme", true);
        require(radio.getUI() instanceof ChineseRadioButtonUI, "JRadioButton did not install ChineseRadioButtonUI");
        var radioRef = new JRadioButton("默认主题", true);
        radioRef.setUI(new MetalRadioButtonUI());
        require("Default Theme".equals(radio.getText()), "JRadioButton text mutated");
        require(radio.getPreferredSize().equals(radioRef.getPreferredSize()), "JRadioButton preferredSize mismatch");
        require(Arrays.equals(pixels(radio, 200, 32), pixels(radioRef, 200, 32)), "JRadioButton pixels mismatch");
    }

    private static void verifyMenus() {
        var menuBar = new JMenuBar();
        var topMenu = new JMenu("Window");
        menuBar.add(topMenu);
        require(topMenu.getUI() instanceof ChineseMenuUI, "JMenu did not install ChineseMenuUI");
        require("Window".equals(topMenu.getText()), "top JMenu text mutated");

        var refBar = new JMenuBar();
        var topMenuRef = new JMenu("窗口");
        refBar.add(topMenuRef);
        var englishBar = new JMenuBar();
        var topMenuEnglish = new JMenu("Window");
        topMenuEnglish.setUI(new BasicMenuUI());
        englishBar.add(topMenuEnglish);
        require(topMenu.getPreferredSize().equals(topMenuRef.getPreferredSize()), "top JMenu preferredSize mismatch");
        require(Arrays.equals(pixels(topMenu, 120, 28), pixels(topMenuRef, 120, 28)), "top JMenu pixels mismatch");
        require(!Arrays.equals(pixels(topMenu, 120, 28), pixels(topMenuEnglish, 120, 28)), "top JMenu painted English");

        var popup = new JPopupMenu();
        var menuItem = new JMenuItem("Refresh Data");
        menuItem.setAccelerator(KeyStroke.getKeyStroke(KeyEvent.VK_R, InputEvent.CTRL_DOWN_MASK));
        var subMenu = new JMenu("Display mode");
        var checkItem = new JCheckBoxMenuItem("Commercial Part Number", true);
        var radioItem = new JRadioButtonMenuItem("Dark Theme", true);
        var htmlItem = new JMenuItem("<html>Open Existing Projects</html>");
        popup.add(menuItem);
        popup.add(subMenu);
        popup.add(checkItem);
        popup.add(radioItem);
        popup.add(htmlItem);

        require(menuItem.getUI() instanceof ChineseMenuItemUI, "JMenuItem did not install ChineseMenuItemUI");
        require(subMenu.getUI() instanceof ChineseMenuUI, "submenu JMenu did not install ChineseMenuUI");
        require(checkItem.getUI() instanceof ChineseCheckBoxMenuItemUI,
            "JCheckBoxMenuItem did not install ChineseCheckBoxMenuItemUI");
        require(radioItem.getUI() instanceof ChineseRadioButtonMenuItemUI,
            "JRadioButtonMenuItem did not install ChineseRadioButtonMenuItemUI");

        require("Refresh Data".equals(menuItem.getText()), "JMenuItem text mutated");
        require("Display mode".equals(subMenu.getText()), "submenu text mutated");
        require("Commercial Part Number".equals(checkItem.getText()), "JCheckBoxMenuItem text mutated");
        require("Dark Theme".equals(radioItem.getText()), "JRadioButtonMenuItem text mutated");
        require("<html>Open Existing Projects</html>".equals(htmlItem.getText()), "HTML JMenuItem text mutated");

        var refPopup = new JPopupMenu();
        var menuItemRef = new JMenuItem("刷新数据");
        menuItemRef.setAccelerator(KeyStroke.getKeyStroke(KeyEvent.VK_R, InputEvent.CTRL_DOWN_MASK));
        var subMenuRef = new JMenu("显示模式");
        var checkItemRef = new JCheckBoxMenuItem("商用料号", true);
        var radioItemRef = new JRadioButtonMenuItem("深色主题", true);
        var htmlItemRef = new JMenuItem("<html>打开现有工程</html>");
        refPopup.add(menuItemRef);
        refPopup.add(subMenuRef);
        refPopup.add(checkItemRef);
        refPopup.add(radioItemRef);
        refPopup.add(htmlItemRef);

        require(menuItem.getPreferredSize().equals(menuItemRef.getPreferredSize()), "JMenuItem preferredSize mismatch");
        require(subMenu.getPreferredSize().equals(subMenuRef.getPreferredSize()), "submenu preferredSize mismatch");
        require(checkItem.getPreferredSize().equals(checkItemRef.getPreferredSize()),
            "JCheckBoxMenuItem preferredSize mismatch");
        require(radioItem.getPreferredSize().equals(radioItemRef.getPreferredSize()),
            "JRadioButtonMenuItem preferredSize mismatch");
        require(htmlItem.getPreferredSize().equals(htmlItemRef.getPreferredSize()),
            "HTML JMenuItem preferredSize mismatch");

        require(Arrays.equals(pixels(menuItem, 260, 28), pixels(menuItemRef, 260, 28)), "JMenuItem pixels mismatch");
        require(Arrays.equals(pixels(subMenu, 260, 28), pixels(subMenuRef, 260, 28)), "submenu pixels mismatch");
        require(Arrays.equals(pixels(checkItem, 260, 28), pixels(checkItemRef, 260, 28)),
            "JCheckBoxMenuItem pixels mismatch");
        require(Arrays.equals(pixels(radioItem, 260, 28), pixels(radioItemRef, 260, 28)),
            "JRadioButtonMenuItem pixels mismatch");
        require(Arrays.equals(pixels(htmlItem, 260, 32), pixels(htmlItemRef, 260, 32)),
            "HTML JMenuItem pixels mismatch");

        var englishPopup = new JPopupMenu();
        var englishItem = new JMenuItem("Refresh Data");
        englishItem.setUI(new BasicMenuItemUI());
        var englishCheck = new JCheckBoxMenuItem("Commercial Part Number", true);
        englishCheck.setUI(new BasicCheckBoxMenuItemUI());
        englishPopup.add(englishItem);
        englishPopup.add(englishCheck);
        require(!Arrays.equals(pixels(menuItem, 260, 28), pixels(englishItem, 260, 28)),
            "JMenuItem still painted English");
        require(!Arrays.equals(pixels(checkItem, 260, 28), pixels(englishCheck, 260, 28)),
            "JCheckBoxMenuItem still painted English");

        var itemEvents = new ArrayList<String>();
        menuItem.addActionListener(event -> itemEvents.add(event.getActionCommand()));
        menuItem.doClick(0);
        require(itemEvents.equals(List.of("Refresh Data")), "JMenuItem actionCommand mismatch");

        var checkEvents = new ArrayList<String>();
        checkItem.addActionListener(event -> checkEvents.add(event.getActionCommand() + "|" + checkItem.getText()));
        checkItem.doClick(0);
        require(!checkItem.isSelected()
                && checkEvents.equals(List.of("Commercial Part Number|Commercial Part Number")),
            "JCheckBoxMenuItem click or host text mismatch");
    }

    private static int[] pixels(JComponent component, int width, int height) {
        component.setSize(width, height);
        var image = new BufferedImage(width, height, BufferedImage.TYPE_INT_ARGB);
        var graphics = image.createGraphics();
        try {
            component.paint(graphics);
        } finally {
            graphics.dispose();
        }
        return image.getRGB(0, 0, width, height, null, 0, width);
    }

    private static void require(boolean condition, String message) {
        if (!condition) {
            throw new AssertionError(message);
        }
    }
}
