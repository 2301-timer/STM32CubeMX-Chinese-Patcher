package com.codex.cubemx.zh.renderer;

import com.codex.cubemx.zh.AgentLogger;
import com.codex.cubemx.zh.TranslationContext;
import com.codex.cubemx.zh.UiInstaller;
import java.awt.Component;
import java.awt.Container;
import java.awt.TextComponent;
import java.lang.ref.WeakReference;
import java.util.ArrayList;
import java.util.List;
import java.util.Objects;
import javax.swing.AbstractButton;
import javax.swing.CellRendererPane;
import javax.swing.JComponent;
import javax.swing.JLabel;
import javax.swing.JList;
import javax.swing.JTable;
import javax.swing.JTree;
import javax.swing.plaf.basic.BasicHTML;
import javax.swing.text.JTextComponent;

// Renderers often reuse a single label or composite panel. Restore all modified nodes before the next call.
final class RendererText {
    private static final int MAX_DEPTH = 16;

    private final List<ModifiedEntry> modified = new ArrayList<>();

    void restore() {
        if (modified.isEmpty()) {
            return;
        }
        for (int index = modified.size() - 1; index >= 0; index--) {
            ModifiedEntry entry = modified.get(index);
            JComponent component = entry.componentRef.get();
            if (component == null) {
                continue;
            }
            try {
                if (Objects.equals(getComponentText(component), entry.display)) {
                    setComponentText(component, entry.source);
                }
            } catch (Throwable failure) {
                AgentLogger.warn("renderer text restore failed", failure);
            }
        }
        modified.clear();
    }

    Component apply(Component rendered, Component owner, String role) {
        if (rendered != null) {
            applyTree(rendered, owner, role, 0);
        }
        return rendered;
    }

    private void applyTree(Component component, Component owner, String role, int depth) {
        if (component == null || depth > MAX_DEPTH || isSkippedComponent(component)) {
            return;
        }

        if (component instanceof JLabel label) {
            translateComponent(label, label.getText(), owner, role);
        } else if (component instanceof AbstractButton button) {
            translateComponent(button, button.getText(), owner, role);
        }

        if (component instanceof Container container) {
            int count = container.getComponentCount();
            for (int index = 0; index < count; index++) {
                applyTree(container.getComponent(index), owner, role, depth + 1);
            }
        }
    }

    private void translateComponent(JComponent component, String source, Component owner, String role) {
        if (source == null || source.isBlank()) {
            return;
        }
        try {
            String display = UiInstaller.translate(owner, role, source);
            if (display != null && !Objects.equals(source, display)) {
                setComponentText(component, display);
                modified.add(new ModifiedEntry(new WeakReference<>(component), source, display));
            }
        } catch (Throwable failure) {
            AgentLogger.warn("renderer text translation failed", failure);
        }
    }

    private static boolean isSkippedComponent(Component component) {
        if (component instanceof JTextComponent
                || component instanceof TextComponent
                || component instanceof CellRendererPane
                || component instanceof JTable
                || component instanceof JTree
                || component instanceof JList<?>) {
            return true;
        }
        return component instanceof JComponent swing
            && Boolean.TRUE.equals(swing.getClientProperty(TranslationContext.SKIP_TRANSLATION_PROPERTY));
    }

    private static String getComponentText(JComponent component) {
        if (component instanceof JLabel label) {
            return label.getText();
        }
        if (component instanceof AbstractButton button) {
            return button.getText();
        }
        return null;
    }

    private static void setComponentText(JComponent component, String text) {
        Object beforeView = component.getClientProperty(BasicHTML.propertyKey);
        if (component instanceof JLabel label) {
            label.setText(text);
        } else if (component instanceof AbstractButton button) {
            button.setText(text);
        } else {
            return;
        }

        Object afterView = component.getClientProperty(BasicHTML.propertyKey);
        if (BasicHTML.isHTMLString(text)) {
            if (afterView == beforeView) {
                BasicHTML.updateRenderer(component, text);
            }
        } else if (afterView != null) {
            BasicHTML.updateRenderer(component, text);
        }
    }

    private record ModifiedEntry(WeakReference<JComponent> componentRef, String source, String display) {
    }
}
