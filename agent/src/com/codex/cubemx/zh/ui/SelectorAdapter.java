package com.codex.cubemx.zh.ui;

import com.codex.cubemx.zh.AgentLogger;
import com.codex.cubemx.zh.TranslationContext;
import com.codex.cubemx.zh.UiInstaller;
import java.awt.Component;
import java.awt.Graphics;
import java.awt.event.HierarchyEvent;
import javax.swing.JComponent;
import javax.swing.JLabel;
import javax.swing.JTextField;
import javax.swing.SwingUtilities;
import javax.swing.border.Border;
import javax.swing.border.CompoundBorder;
import javax.swing.plaf.basic.BasicTextFieldUI;
import javax.swing.plaf.metal.MetalTextFieldUI;

/** Adapters for the detached SwingX title label and the read-only selector result count. */
public final class SelectorAdapter {
    private static final String SCAN_PANEL = "com.st.microxplorer.mcufinder.gui.selector.MultiScanPanel";
    private static final String PANE_BORDER = "org.jdesktop.swingx.plaf.basic.BasicTaskPaneUI$PaneBorder";
    private static final Object BOUND = new Object();

    private SelectorAdapter() {
    }

    public static void installPane(JComponent pane) {
        if (pane.getClientProperty(BOUND) == null) {
            pane.putClientProperty(BOUND, Boolean.TRUE);
            pane.addPropertyChangeListener("border", event -> bindTitle(pane, pane.getBorder()));
            pane.addHierarchyListener(event -> {
                if ((event.getChangeFlags() & HierarchyEvent.PARENT_CHANGED) != 0) {
                    bindTitle(pane, pane.getBorder());
                }
            });
        }
        bindTitle(pane, pane.getBorder());
    }

    private static void bindTitle(JComponent pane, Border border) {
        if (border instanceof CompoundBorder compound) {
            bindTitle(pane, compound.getOutsideBorder());
            bindTitle(pane, compound.getInsideBorder());
            return;
        }
        if (border == null) {
            return;
        }
        // SwingX paints its private label directly, outside the component tree.
        // Propagate only the area, never change the title used by CubeMX to save filters.
        for (Class<?> type = border.getClass(); type != null; type = type.getSuperclass()) {
            if (!PANE_BORDER.equals(type.getName())) {
                continue;
            }
            try {
                var field = type.getDeclaredField("label");
                if (field.trySetAccessible() && field.get(border) instanceof JLabel label) {
                    var area = TranslationContext.of(pane, "").scopes().stream()
                        .filter(scope -> scope.endsWith("-selector")).findFirst().orElse(null);
                    label.putClientProperty(TranslationContext.SCOPE_PROPERTY, area);
                }
            } catch (ReflectiveOperationException | RuntimeException failure) {
                AgentLogger.warn("selector title scope unavailable", failure);
            }
            return;
        }
    }

    public static void installCount(JComponent component) {
        if (!(component instanceof JTextField field) || field.isEditable() || field.getUI() == null
                || field.getUI() instanceof CountUI) {
            return;
        }
        for (Component parent = field.getParent(); parent != null; parent = parent.getParent()) {
            if (!parent.getClass().getName().startsWith("com.st.microxplorer.mcufinder.")) {
                continue;
            }
            for (Class<?> type = parent.getClass(); type != null; type = type.getSuperclass()) {
                if (!SCAN_PANEL.equals(type.getName())) {
                    continue;
                }
                try {
                    if (type.getMethod("getNbItemText").invoke(parent) == field) {
                        bindCount(field);
                    }
                } catch (ReflectiveOperationException | RuntimeException failure) {
                    AgentLogger.warn("selector count unavailable", failure);
                }
                return;
            }
        }
    }

    private static void bindCount(JTextField field) {
        if (field.getClientProperty(BOUND) == null) {
            field.putClientProperty(BOUND, Boolean.TRUE);
            field.addPropertyChangeListener("UI", event -> {
                if (!(event.getNewValue() instanceof CountUI)) {
                    SwingUtilities.invokeLater(() -> installCount(field));
                }
            });
        }
        var type = field.getUI().getClass();
        if (type == MetalTextFieldUI.class || type == BasicTextFieldUI.class) {
            // setUI restores a LookAndFeel border when CubeMX intentionally set it to null.
            Border border = field.getBorder();
            field.setUI(new CountUI());
            field.setBorder(border);
        }
    }

    private static final class CountUI extends MetalTextFieldUI {
        // Let the native text UI handle baseline, HiDPI and font fallback on a display-only field.
        private final JTextField display = new JTextField();

        @Override
        protected void paintSafely(Graphics g) {
            var field = (JTextField) getComponent();
            if (!field.isEditable() && field.getParent() != null
                    && field.getSelectionStart() == field.getSelectionEnd()) {
                String source = field.getText();
                String translated = UiInstaller.translate(field.getParent(), "label", source);
                if (!source.equals(translated)) {
                    if (!translated.equals(display.getText())) {
                        display.setText(translated);
                    }
                    display.setEditable(false);
                    display.setOpaque(field.isOpaque());
                    display.setBorder(field.getBorder());
                    display.setFont(field.getFont());
                    display.setBackground(field.getBackground());
                    display.setForeground(field.getForeground());
                    display.setDisabledTextColor(field.getDisabledTextColor());
                    display.setEnabled(field.isEnabled());
                    display.setComponentOrientation(field.getComponentOrientation());
                    display.setHorizontalAlignment(field.getHorizontalAlignment());
                    display.setSize(field.getSize());
                    display.getUI().update(g, display);
                    return;
                }
            }
            super.paintSafely(g);
        }
    }
}
