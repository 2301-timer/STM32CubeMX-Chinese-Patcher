package com.codex.cubemx.zh.ui;

import com.codex.cubemx.zh.AgentLogger;
import com.codex.cubemx.zh.UiInstaller;
import java.awt.Color;
import java.awt.ComponentOrientation;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.FontMetrics;
import java.awt.Graphics;
import java.awt.Graphics2D;
import java.awt.GraphicsConfiguration;
import java.awt.Insets;
import java.awt.Rectangle;
import java.util.Objects;
import javax.swing.AbstractButton;
import javax.swing.Icon;
import javax.swing.JComponent;
import javax.swing.SwingUtilities;
import javax.swing.plaf.basic.BasicGraphicsUtils;
import javax.swing.plaf.basic.BasicHTML;
import javax.swing.text.View;

final class DisplayTextSupport {
    // HTML views retain their host. Keep the view on that host so both can be collected together.
    private static final Object HTML_CACHE = new Object();

    private DisplayTextSupport() {
    }

    static String translate(JComponent component, String role, String text) {
        if (text == null || text.isBlank()) {
            return text;
        }
        try {
            String translated = UiInstaller.translate(component, role, text);
            return translated != null ? translated : text;
        } catch (Throwable failure) {
            AgentLogger.warn("UI display translation failed: " + role, failure);
            return text;
        }
    }

    static boolean isHtml(String text) {
        return text != null && BasicHTML.isHTMLString(text);
    }

    static boolean isHtmlActive(JComponent component, String originalText, String displayText) {
        return (component != null && component.getClientProperty(BasicHTML.propertyKey) instanceof View)
            || isHtml(originalText)
            || isHtml(displayText);
    }

    static View getHtmlView(JComponent component, String displayText, Font font, Color foreground) {
        if (component == null || !isHtml(displayText)) {
            return null;
        }
        Font effectiveFont = font != null ? font : component.getFont();
        Color effectiveForeground = foreground != null ? foreground : component.getForeground();
        Object documentBase = component.getClientProperty(BasicHTML.documentBaseKey);
        double scaleX = 1.0;
        double scaleY = 1.0;
        GraphicsConfiguration gc = component.getGraphicsConfiguration();
        if (gc != null) {
            var transform = gc.getDefaultTransform();
            scaleX = transform.getScaleX();
            scaleY = transform.getScaleY();
        }
        CachedHtmlView cached = (CachedHtmlView) component.getClientProperty(HTML_CACHE);
        if (cached != null && cached.matches(displayText, effectiveFont, effectiveForeground, documentBase, scaleX, scaleY)) {
            return cached.view;
        }
        try {
            View view;
            if (Objects.equals(effectiveFont, component.getFont())
                    && Objects.equals(effectiveForeground, component.getForeground())) {
                view = BasicHTML.createHTMLView(component, displayText);
            } else {
                var proxy = new HtmlHostProxy(component, effectiveFont, effectiveForeground, documentBase);
                view = BasicHTML.createHTMLView(proxy, displayText);
            }
            component.putClientProperty(HTML_CACHE, new CachedHtmlView(
                displayText, effectiveFont, effectiveForeground, documentBase, scaleX, scaleY, view));
            return view;
        } catch (Throwable failure) {
            AgentLogger.warn("HTML display view creation failed", failure);
            return null;
        }
    }

    static void clearHtmlView(JComponent component) {
        if (component != null) {
            component.putClientProperty(HTML_CACHE, null);
        }
    }

    static String layoutCompoundLabel(
            JComponent component,
            FontMetrics fm,
            String text,
            Icon icon,
            int verticalAlignment,
            int horizontalAlignment,
            int verticalTextPosition,
            int horizontalTextPosition,
            Rectangle viewR,
            Rectangle iconR,
            Rectangle textR,
            int textIconGap,
            View htmlView) {
        if (htmlView == null) {
            if (component != null && component.getClientProperty(BasicHTML.propertyKey) != null) {
                var proxy = new LayoutProxy(component, null);
                return SwingUtilities.layoutCompoundLabel(
                    proxy, fm, text, icon,
                    verticalAlignment, horizontalAlignment,
                    verticalTextPosition, horizontalTextPosition,
                    viewR, iconR, textR, textIconGap);
            }
            return SwingUtilities.layoutCompoundLabel(
                component, fm, text, icon,
                verticalAlignment, horizontalAlignment,
                verticalTextPosition, horizontalTextPosition,
                viewR, iconR, textR, textIconGap);
        }
        var proxy = new LayoutProxy(component, htmlView);
        return SwingUtilities.layoutCompoundLabel(
            proxy, fm, text, icon,
            verticalAlignment, horizontalAlignment,
            verticalTextPosition, horizontalTextPosition,
            viewR, iconR, textR, textIconGap);
    }

    static Dimension computePreferredButtonSize(
            AbstractButton button,
            Icon fallbackIcon,
            int textIconGap,
            String displayText,
            View htmlView) {
        if (button.getComponentCount() > 0) {
            return null;
        }
        Icon icon = button.getIcon();
        if (icon == null) {
            icon = fallbackIcon;
        }
        Font font = button.getFont();
        if (font == null) {
            return null;
        }
        FontMetrics fm = button.getFontMetrics(font);
        Rectangle viewR = new Rectangle(0, 0, Short.MAX_VALUE, Short.MAX_VALUE);
        Rectangle iconR = new Rectangle();
        Rectangle textR = new Rectangle();
        layoutCompoundLabel(
            button, fm, displayText, icon,
            button.getVerticalAlignment(), button.getHorizontalAlignment(),
            button.getVerticalTextPosition(), button.getHorizontalTextPosition(),
            viewR, iconR, textR,
            displayText == null ? 0 : textIconGap,
            htmlView);
        int x1 = Math.min(iconR.x, textR.x);
        int x2 = Math.max(iconR.x + iconR.width, textR.x + textR.width);
        int y1 = Math.min(iconR.y, textR.y);
        int y2 = Math.max(iconR.y + iconR.height, textR.y + textR.height);
        Insets insets = button.getInsets();
        int width = (x2 - x1) + insets.left + insets.right;
        int height = (y2 - y1) + insets.top + insets.bottom;
        return new Dimension(width, height);
    }

    static Dimension adjustHtmlMinSize(Dimension preferred, View htmlView) {
        if (preferred != null && htmlView != null) {
            int shrink = (int) (htmlView.getPreferredSpan(View.X_AXIS) - htmlView.getMinimumSpan(View.X_AXIS));
            preferred.width -= Math.clamp(shrink, 0, preferred.width);
        }
        return preferred;
    }

    static Dimension adjustHtmlMaxSize(Dimension preferred, View htmlView) {
        if (preferred != null && htmlView != null) {
            // HTML views can advertise an unbounded span. A negative maximum makes BoxLayout
            // position the adjacent part-number editor at Integer.MAX_VALUE, outside the panel.
            long growth = (long) (htmlView.getMaximumSpan(View.X_AXIS) - htmlView.getPreferredSpan(View.X_AXIS));
            preferred.width = Math.clamp(growth, 0, Integer.MAX_VALUE - preferred.width) + preferred.width;
        }
        return preferred;
    }

    static int resolveMnemonicIndex(String originalText, String displayText, int originalIndex) {
        if (originalIndex < 0 || displayText == null || displayText.isEmpty()) {
            return -1;
        }
        if (Objects.equals(originalText, displayText)) {
            return originalIndex < displayText.length() ? originalIndex : -1;
        }
        if (originalText == null || originalIndex >= originalText.length()) {
            return -1;
        }
        char target = Character.toLowerCase(originalText.charAt(originalIndex));
        if (!Character.isLetterOrDigit(target)) {
            return -1;
        }
        for (int i = 0; i < displayText.length(); i++) {
            if (Character.toLowerCase(displayText.charAt(i)) == target) {
                return i;
            }
        }
        return -1;
    }

    static void drawStringUnderlineCharAt(
            JComponent component, Graphics g, String text, int underlinedIndex, int x, int y) {
        if (text == null || text.isEmpty()) {
            return;
        }
        if (g instanceof Graphics2D g2) {
            BasicGraphicsUtils.drawStringUnderlineCharAt(component, g2, text, underlinedIndex, x, y);
        } else {
            BasicGraphicsUtils.drawStringUnderlineCharAt(g, text, underlinedIndex, x, y);
        }
    }

    static void drawString(JComponent component, Graphics g, String text, int x, int y) {
        if (text == null || text.isEmpty()) {
            return;
        }
        if (g instanceof Graphics2D g2) {
            BasicGraphicsUtils.drawString(component, g2, text, x, y);
        } else {
            g.drawString(text, x, y);
        }
    }

    static int stringWidth(JComponent component, FontMetrics fm, String text) {
        if (fm == null || text == null || text.isEmpty()) {
            return 0;
        }
        return (int) Math.ceil(BasicGraphicsUtils.getStringWidth(component, fm, text));
    }

    private static final class CachedHtmlView {
        final String html;
        final Font font;
        final Color foreground;
        final Object documentBase;
        final double scaleX;
        final double scaleY;
        final View view;

        CachedHtmlView(String html, Font font, Color foreground, Object documentBase,
                double scaleX, double scaleY, View view) {
            this.html = html;
            this.font = font;
            this.foreground = foreground;
            this.documentBase = documentBase;
            this.scaleX = scaleX;
            this.scaleY = scaleY;
            this.view = view;
        }

        boolean matches(String html, Font font, Color foreground, Object documentBase,
                double scaleX, double scaleY) {
            return Objects.equals(this.html, html)
                && Objects.equals(this.font, font)
                && Objects.equals(this.foreground, foreground)
                && Objects.equals(this.documentBase, documentBase)
                && Double.compare(this.scaleX, scaleX) == 0
                && Double.compare(this.scaleY, scaleY) == 0;
        }
    }

    private static final class LayoutProxy extends JComponent {
        private final JComponent delegate;

        LayoutProxy(JComponent delegate, View htmlView) {
            this.delegate = delegate;
            if (htmlView != null) {
                putClientProperty(BasicHTML.propertyKey, htmlView);
            }
        }

        @Override
        public ComponentOrientation getComponentOrientation() {
            return delegate != null ? delegate.getComponentOrientation() : super.getComponentOrientation();
        }

        @Override
        public GraphicsConfiguration getGraphicsConfiguration() {
            return delegate != null ? delegate.getGraphicsConfiguration() : super.getGraphicsConfiguration();
        }

        @Override
        public FontMetrics getFontMetrics(Font font) {
            return delegate != null ? delegate.getFontMetrics(font) : super.getFontMetrics(font);
        }
    }

    private static final class HtmlHostProxy extends JComponent {
        private final JComponent host;
        private final Font font;
        private final Color foreground;

        HtmlHostProxy(JComponent host, Font font, Color foreground, Object documentBase) {
            this.host = host;
            this.font = font;
            this.foreground = foreground;
            if (documentBase != null) {
                putClientProperty(BasicHTML.documentBaseKey, documentBase);
            }
        }

        @Override
        public Font getFont() {
            return font;
        }

        @Override
        public Color getForeground() {
            return foreground;
        }

        @Override
        public ComponentOrientation getComponentOrientation() {
            return host.getComponentOrientation();
        }

        @Override
        public GraphicsConfiguration getGraphicsConfiguration() {
            return host.getGraphicsConfiguration();
        }

        @Override
        public void revalidate() {
            host.revalidate();
        }

        @Override
        public void repaint() {
            host.repaint();
        }
    }
}
