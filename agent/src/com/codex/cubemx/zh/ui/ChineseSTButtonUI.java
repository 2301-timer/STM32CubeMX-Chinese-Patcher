package com.codex.cubemx.zh.ui;

import com.st.microxplorer.stobjectsui.STButtonUI;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.FontMetrics;
import java.awt.Graphics;
import java.awt.Insets;
import java.awt.Rectangle;
import java.beans.PropertyChangeEvent;
import java.util.Objects;
import javax.swing.AbstractButton;
import javax.swing.JComponent;
import javax.swing.SwingUtilities;
import javax.swing.plaf.ComponentUI;
import javax.swing.plaf.basic.BasicButtonListener;
import javax.swing.plaf.basic.BasicHTML;
import javax.swing.text.View;

public class ChineseSTButtonUI extends STButtonUI {
    private Rectangle translatedIconRect;

    public static ComponentUI createUI(JComponent c) {
        return new ChineseSTButtonUI();
    }

    @Override
    public void installUI(JComponent c) {
        super.installUI(c);
        if (c instanceof AbstractButton button) {
            syncHtmlRenderer(button);
        }
    }

    @Override
    public void uninstallUI(JComponent c) {
        DisplayTextSupport.clearHtmlView(c);
        super.uninstallUI(c);
    }

    @Override
    protected BasicButtonListener createButtonListener(AbstractButton b) {
        return new BasicButtonListener(b) {
            @Override
            public void propertyChange(PropertyChangeEvent e) {
                super.propertyChange(e);
                String prop = e.getPropertyName();
                if ("text".equals(prop) || "font".equals(prop) || "foreground".equals(prop)
                        || "graphicsConfiguration".equals(prop)) {
                    if (e.getSource() instanceof AbstractButton button) {
                        syncHtmlRenderer(button);
                    }
                }
            }
        };
    }

    @Override
    public void paint(Graphics g, JComponent c) {
        translatedIconRect = null;
        try {
            super.paint(g, c);
        } finally {
            translatedIconRect = null;
        }
    }

    @Override
    protected void paintText(Graphics g, JComponent c, Rectangle textRect, String text) {
        AbstractButton button = (AbstractButton) c;
        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        if (Objects.equals(originalText, displayText)) {
            super.paintText(g, c, textRect, text);
            return;
        }
        Font font = button.getFont();
        FontMetrics fm = font != null ? button.getFontMetrics(font) : g.getFontMetrics();
        Insets insets = button.getInsets();
        Rectangle viewR = new Rectangle(
            insets.left,
            insets.top,
            button.getWidth() - (insets.left + insets.right),
            button.getHeight() - (insets.top + insets.bottom));
        Rectangle iconR = new Rectangle();
        Rectangle translatedTextR = new Rectangle();
        String clipped = SwingUtilities.layoutCompoundLabel(
            button, fm, displayText, button.getIcon(),
            button.getVerticalAlignment(), button.getHorizontalAlignment(),
            button.getVerticalTextPosition(), button.getHorizontalTextPosition(),
            viewR, iconR, translatedTextR,
            displayText == null ? 0 : button.getIconTextGap());
        if (textRect != null) {
            textRect.setBounds(translatedTextR);
        }
        translatedIconRect = iconR;
        super.paintText(g, c, translatedTextR, clipped);
    }

    @Override
    protected void paintIcon(Graphics g, JComponent c, Rectangle iconRect) {
        super.paintIcon(g, c, translatedIconRect != null ? translatedIconRect : iconRect);
    }

    @Override
    public Dimension getPreferredSize(JComponent c) {
        AbstractButton button = (AbstractButton) c;
        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        if (Objects.equals(originalText, displayText)) {
            return super.getPreferredSize(c);
        }
        View htmlView = DisplayTextSupport.isHtmlActive(button, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(button, displayText, button.getFont(), button.getForeground())
            : null;
        return DisplayTextSupport.computePreferredButtonSize(
            button, null, button.getIconTextGap(), displayText, htmlView);
    }

    @Override
    public Dimension getMinimumSize(JComponent c) {
        Dimension preferred = getPreferredSize(c);
        AbstractButton button = (AbstractButton) c;
        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        View htmlView = DisplayTextSupport.isHtmlActive(button, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(button, displayText, button.getFont(), button.getForeground())
            : null;
        return DisplayTextSupport.adjustHtmlMinSize(preferred, htmlView);
    }

    @Override
    public Dimension getMaximumSize(JComponent c) {
        Dimension preferred = getPreferredSize(c);
        AbstractButton button = (AbstractButton) c;
        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        View htmlView = DisplayTextSupport.isHtmlActive(button, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(button, displayText, button.getFont(), button.getForeground())
            : null;
        return DisplayTextSupport.adjustHtmlMaxSize(preferred, htmlView);
    }

    private static void syncHtmlRenderer(AbstractButton button) {
        String originalText = button.getText();
        if (!DisplayTextSupport.isHtml(originalText)) {
            return;
        }
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        if (!Objects.equals(originalText, displayText) && DisplayTextSupport.isHtml(displayText)) {
            BasicHTML.updateRenderer(button, displayText);
        }
    }
}
