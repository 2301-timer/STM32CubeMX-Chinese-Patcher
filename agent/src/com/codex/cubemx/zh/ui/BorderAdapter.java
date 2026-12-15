package com.codex.cubemx.zh.ui;

import com.codex.cubemx.zh.AgentLogger;
import com.codex.cubemx.zh.UiInstaller;
import java.awt.Color;
import java.awt.Component;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.Graphics;
import java.awt.Insets;
import javax.swing.JComponent;
import javax.swing.border.Border;
import javax.swing.border.CompoundBorder;
import javax.swing.border.TitledBorder;
import javax.swing.plaf.BorderUIResource;
import javax.swing.plaf.UIResource;

public final class BorderAdapter {
    private static final Object INSTALLED = new Object();

    private BorderAdapter() {
    }

    public static void install(JComponent component) {
        Border source = component.getBorder();
        if (!(source instanceof TitledBorder || source instanceof CompoundBorder)) {
            return;
        }
        if (component.getClientProperty(INSTALLED) == null) {
            component.putClientProperty(INSTALLED, Boolean.TRUE);
            component.addPropertyChangeListener("border", event -> {
                try {
                    install(component);
                } catch (Throwable failure) {
                    AgentLogger.warn("border update failed", failure);
                }
            });
        }
        Border display = wrap(source);
        if (display != source) {
            component.setBorder(display);
        }
    }

    private static Border wrap(Border source) {
        if (source == null) {
            return null;
        }
        Class<?> type = source.getClass();
        if (type == TitledBorder.class || type == BorderUIResource.TitledBorderUIResource.class) {
            var titled = (TitledBorder) source;
            return source instanceof UIResource ? new ResourceTitle(titled) : new DisplayTitle(titled);
        }
        if (type == CompoundBorder.class || type == BorderUIResource.CompoundBorderUIResource.class) {
            var compound = (CompoundBorder) source;
            Border outside = wrap(compound.getOutsideBorder());
            Border inside = wrap(compound.getInsideBorder());
            if (outside != compound.getOutsideBorder() || inside != compound.getInsideBorder()) {
                return source instanceof UIResource
                    ? new BorderUIResource.CompoundBorderUIResource(outside, inside)
                    : new CompoundBorder(outside, inside);
            }
        }
        // A custom paintBorder can use its own title as a key. Leave it completely intact.
        return source;
    }

    private static class DisplayTitle extends TitledBorder {
        private final TitledBorder original;
        private final TitledBorder display = new TitledBorder("");

        DisplayTitle(TitledBorder original) {
            super("");
            this.original = original;
        }

        private TitledBorder layout(Component component) {
            display.setTitle(UiInstaller.translate(component, "border", original.getTitle()));
            display.setBorder(original.getBorder());
            display.setTitleFont(original.getTitleFont());
            display.setTitleColor(original.getTitleColor());
            display.setTitlePosition(original.getTitlePosition());
            display.setTitleJustification(original.getTitleJustification());
            return display;
        }

        @Override
        public void paintBorder(Component c, Graphics g, int x, int y, int width, int height) {
            layout(c).paintBorder(c, g, x, y, width, height);
        }

        @Override
        public Insets getBorderInsets(Component c, Insets insets) {
            return layout(c).getBorderInsets(c, insets);
        }

        @Override
        public Dimension getMinimumSize(Component c) {
            return layout(c).getMinimumSize(c);
        }

        @Override
        public int getBaseline(Component c, int width, int height) {
            return layout(c).getBaseline(c, width, height);
        }

        @Override public String getTitle() { return original.getTitle(); }
        @Override public Border getBorder() { return original.getBorder(); }
        @Override public Font getTitleFont() { return original.getTitleFont(); }
        @Override public Color getTitleColor() { return original.getTitleColor(); }
        @Override public int getTitlePosition() { return original.getTitlePosition(); }
        @Override public int getTitleJustification() { return original.getTitleJustification(); }
        @Override public void setTitle(String value) { original.setTitle(value); }
        @Override public void setBorder(Border value) { original.setBorder(value); }
        @Override public void setTitleFont(Font value) { original.setTitleFont(value); }
        @Override public void setTitleColor(Color value) { original.setTitleColor(value); }

        // The superclass constructor calls these two setters before original is assigned.
        @Override
        public void setTitlePosition(int value) {
            if (original == null) {
                super.setTitlePosition(value);
            } else {
                original.setTitlePosition(value);
            }
        }

        @Override
        public void setTitleJustification(int value) {
            if (original == null) {
                super.setTitleJustification(value);
            } else {
                original.setTitleJustification(value);
            }
        }
    }

    private static final class ResourceTitle extends DisplayTitle implements UIResource {
        ResourceTitle(TitledBorder original) {
            super(original);
        }
    }
}
