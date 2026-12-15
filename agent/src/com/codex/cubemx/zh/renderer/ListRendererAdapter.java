package com.codex.cubemx.zh.renderer;

import com.codex.cubemx.zh.AgentLogger;
import java.awt.Component;
import java.beans.PropertyChangeEvent;
import java.lang.ref.WeakReference;
import javax.swing.JComboBox;
import javax.swing.JComponent;
import javax.swing.JList;
import javax.swing.ListCellRenderer;
import javax.swing.SwingUtilities;
import javax.swing.plaf.UIResource;

public final class ListRendererAdapter {
    private static final Object INSTALLED = new Object();

    private ListRendererAdapter() {
    }

    public static void install(JComponent component) {
        if (!(component instanceof JComboBox<?> || component instanceof JList<?>)) {
            return;
        }
        if (component.getClientProperty(INSTALLED) == null) {
            component.putClientProperty(INSTALLED, Boolean.TRUE);
            String property = component instanceof JComboBox<?> ? "renderer" : "cellRenderer";
            component.addPropertyChangeListener(property, ListRendererAdapter::changed);
            component.addPropertyChangeListener("UI", ListRendererAdapter::changed);
        }
        wrap(component, false);
    }

    private static void changed(PropertyChangeEvent event) {
        try {
            wrap((JComponent) event.getSource(), "UI".equals(event.getPropertyName()));
        } catch (Throwable failure) {
            AgentLogger.warn("list renderer update failed", failure);
        }
    }

    private static void wrap(JComponent owner, boolean updateUI) {
        var current = owner instanceof JComboBox<?> combo
            ? combo.getRenderer() : ((JList<?>) owner).getCellRenderer();
        if (current == null) {
            return;
        }
        if (current instanceof Wrapper wrapper) {
            if (updateUI && wrapper.delegate instanceof Component component && component != owner) {
                SwingUtilities.updateComponentTreeUI(component);
            }
            return;
        }
        var renderer = current instanceof UIResource
            ? new ResourceWrapper(current, owner) : new Wrapper(current, owner);
        if (owner instanceof JComboBox<?> combo) {
            combo.setRenderer(renderer);
        } else {
            ((JList<?>) owner).setCellRenderer(renderer);
        }
    }

    private static class Wrapper implements ListCellRenderer<Object> {
        private final ListCellRenderer<Object> delegate;
        private final WeakReference<JComponent> owner;
        private final RendererText text = new RendererText();

        @SuppressWarnings("unchecked")
        Wrapper(ListCellRenderer<?> delegate, JComponent owner) {
            // The wrapper forwards the original list and value without replacing either.
            this.delegate = (ListCellRenderer<Object>) delegate;
            this.owner = new WeakReference<>(owner);
        }

        @Override
        public Component getListCellRendererComponent(
                JList<?> list, Object value, int index, boolean selected, boolean focus) {
            text.restore();
            Component result = delegate.getListCellRendererComponent(list, value, index, selected, focus);
            var context = owner.get();
            return text.apply(result, context == null ? list : context, "list-item");
        }
    }

    private static final class ResourceWrapper extends Wrapper implements UIResource {
        ResourceWrapper(ListCellRenderer<?> delegate, JComponent owner) {
            super(delegate, owner);
        }
    }
}
