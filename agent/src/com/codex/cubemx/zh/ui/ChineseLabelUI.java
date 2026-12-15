package com.codex.cubemx.zh.ui;

import java.awt.Color;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.FontMetrics;
import java.awt.Graphics;
import java.awt.Insets;
import java.awt.Rectangle;
import java.util.Objects;
import javax.swing.Icon;
import javax.swing.JComponent;
import javax.swing.JLabel;
import javax.swing.UIManager;
import javax.swing.plaf.ComponentUI;
import javax.swing.plaf.basic.BasicHTML;
import javax.swing.plaf.metal.MetalLabelUI;
import javax.swing.text.View;

public class ChineseLabelUI extends MetalLabelUI {
    private static final ChineseLabelUI INSTANCE = new ChineseLabelUI();

    public static ComponentUI createUI(JComponent c) {
        return INSTANCE;
    }

    @Override
    public void uninstallUI(JComponent c) {
        DisplayTextSupport.clearHtmlView(c);
        super.uninstallUI(c);
    }

    @Override
    protected String layoutCL(
            JLabel label,
            FontMetrics fontMetrics,
            String text,
            Icon icon,
            Rectangle viewR,
            Rectangle iconR,
            Rectangle textR) {
        String displayText = DisplayTextSupport.translate(label, "label", text);
        if (!DisplayTextSupport.isHtmlActive(label, text, displayText)) {
            return super.layoutCL(label, fontMetrics, displayText, icon, viewR, iconR, textR);
        }
        View htmlView = DisplayTextSupport.getHtmlView(label, displayText, label.getFont(), label.getForeground());
        return DisplayTextSupport.layoutCompoundLabel(
            label, fontMetrics, displayText, icon,
            label.getVerticalAlignment(), label.getHorizontalAlignment(),
            label.getVerticalTextPosition(), label.getHorizontalTextPosition(),
            viewR, iconR, textR,
            label.getIconTextGap(), htmlView);
    }

    @Override
    public void paint(Graphics g, JComponent c) {
        JLabel label = (JLabel) c;
        String originalText = label.getText();
        String displayText = DisplayTextSupport.translate(label, "label", originalText);
        if (!DisplayTextSupport.isHtmlActive(label, originalText, displayText)
                || (Objects.equals(originalText, displayText)
                    && label.getClientProperty(BasicHTML.propertyKey) instanceof View)) {
            super.paint(g, c);
            return;
        }

        Icon icon = label.isEnabled() ? label.getIcon() : label.getDisabledIcon();
        if (icon == null && (displayText == null || displayText.isEmpty())) {
            return;
        }
        Font font = label.getFont();
        FontMetrics fm = font != null ? g.getFontMetrics(font) : g.getFontMetrics();
        Insets insets = label.getInsets(null);
        Rectangle viewR = new Rectangle(
            insets.left,
            insets.top,
            label.getWidth() - (insets.left + insets.right),
            label.getHeight() - (insets.top + insets.bottom));
        Rectangle iconR = new Rectangle();
        Rectangle textR = new Rectangle();
        View htmlView = DisplayTextSupport.getHtmlView(label, displayText, font, label.getForeground());
        String clipped = DisplayTextSupport.layoutCompoundLabel(
            label, fm, displayText, icon,
            label.getVerticalAlignment(), label.getHorizontalAlignment(),
            label.getVerticalTextPosition(), label.getHorizontalTextPosition(),
            viewR, iconR, textR,
            label.getIconTextGap(), htmlView);

        if (icon != null) {
            icon.paintIcon(c, g, iconR.x, iconR.y);
        }
        if (displayText != null && !displayText.isEmpty()) {
            if (htmlView != null) {
                htmlView.paint(g, textR);
            } else {
                int textX = textR.x;
                int textY = textR.y + fm.getAscent();
                if (label.isEnabled()) {
                    paintEnabledText(label, g, clipped, textX, textY);
                } else {
                    paintDisabledText(label, g, clipped, textX, textY);
                }
            }
        }
    }

    @Override
    protected void paintEnabledText(JLabel l, Graphics g, String s, int textX, int textY) {
        if (l.getDisplayedMnemonicIndex() < 0 || Objects.equals(l.getText(), s)) {
            super.paintEnabledText(l, g, s, textX, textY);
            return;
        }
        int mnemonicIndex = DisplayTextSupport.resolveMnemonicIndex(l.getText(), s, l.getDisplayedMnemonicIndex());
        g.setColor(l.getForeground());
        DisplayTextSupport.drawStringUnderlineCharAt(l, g, s, mnemonicIndex, textX, textY);
    }

    @Override
    protected void paintDisabledText(JLabel l, Graphics g, String s, int textX, int textY) {
        if (l.getDisplayedMnemonicIndex() < 0 || Objects.equals(l.getText(), s)) {
            super.paintDisabledText(l, g, s, textX, textY);
            return;
        }
        int mnemonicIndex = DisplayTextSupport.resolveMnemonicIndex(l.getText(), s, l.getDisplayedMnemonicIndex());
        Color disabled = UIManager.getColor("Label.disabledForeground");
        g.setColor(disabled != null ? disabled : l.getBackground().darker());
        DisplayTextSupport.drawStringUnderlineCharAt(l, g, s, mnemonicIndex, textX, textY);
    }

    @Override
    public Dimension getMinimumSize(JComponent c) {
        View htmlView = translatedHtmlView((JLabel) c);
        if (htmlView != null) {
            return DisplayTextSupport.adjustHtmlMinSize(getPreferredSize(c), htmlView);
        }
        return super.getMinimumSize(c);
    }

    @Override
    public Dimension getMaximumSize(JComponent c) {
        View htmlView = translatedHtmlView((JLabel) c);
        if (htmlView != null) {
            return DisplayTextSupport.adjustHtmlMaxSize(getPreferredSize(c), htmlView);
        }
        return super.getMaximumSize(c);
    }

    @Override
    public int getBaseline(JComponent c, int width, int height) {
        JLabel label = (JLabel) c;
        View htmlView = translatedHtmlView(label);
        if (htmlView == null) {
            return super.getBaseline(c, width, height);
        }
        if (width < 0 || height < 0) {
            throw new IllegalArgumentException("Width and height must be >= 0");
        }
        Font font = label.getFont();
        String displayText = DisplayTextSupport.translate(label, "label", label.getText());
        if (displayText == null || displayText.isEmpty() || font == null) {
            return -1;
        }
        FontMetrics fm = label.getFontMetrics(font);
        Insets insets = label.getInsets(null);
        Rectangle viewR = new Rectangle(
            insets.left, insets.top,
            width - (insets.left + insets.right),
            height - (insets.top + insets.bottom));
        Rectangle iconR = new Rectangle();
        Rectangle textR = new Rectangle();
        Icon icon = label.isEnabled() ? label.getIcon() : label.getDisabledIcon();
        DisplayTextSupport.layoutCompoundLabel(
            label, fm, displayText, icon,
            label.getVerticalAlignment(), label.getHorizontalAlignment(),
            label.getVerticalTextPosition(), label.getHorizontalTextPosition(),
            viewR, iconR, textR,
            label.getIconTextGap(), htmlView);
        int baseline = BasicHTML.getHTMLBaseline(htmlView, textR.width, textR.height);
        return baseline < 0 ? baseline : textR.y + baseline;
    }

    private static View translatedHtmlView(JLabel label) {
        String originalText = label.getText();
        String displayText = DisplayTextSupport.translate(label, "label", originalText);
        if (Objects.equals(originalText, displayText)
                || !DisplayTextSupport.isHtmlActive(label, originalText, displayText)) {
            return null;
        }
        return DisplayTextSupport.getHtmlView(label, displayText, label.getFont(), label.getForeground());
    }
}
