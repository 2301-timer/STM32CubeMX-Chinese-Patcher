package com.codex.cubemx.zh.ui;

import java.awt.Color;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.FontMetrics;
import java.awt.Graphics;
import java.awt.Insets;
import java.awt.Rectangle;
import java.util.Objects;
import javax.swing.AbstractButton;
import javax.swing.ButtonModel;
import javax.swing.JComponent;
import javax.swing.plaf.ComponentUI;
import javax.swing.plaf.metal.MetalToggleButtonUI;
import javax.swing.text.View;

public class ChineseToggleButtonUI extends MetalToggleButtonUI {
    public static ComponentUI createUI(JComponent c) {
        return new ChineseToggleButtonUI();
    }

    @Override
    public void uninstallUI(JComponent c) {
        DisplayTextSupport.clearHtmlView(c);
        super.uninstallUI(c);
    }

    @Override
    public void paint(Graphics g, JComponent c) {
        AbstractButton button = (AbstractButton) c;
        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        if (Objects.equals(originalText, displayText)
                && !DisplayTextSupport.isHtmlActive(button, originalText, displayText)) {
            super.paint(g, c);
            return;
        }

        ButtonModel model = button.getModel();
        Dimension size = button.getSize();
        Font font = c.getFont();
        if (font != null) {
            g.setFont(font);
        }
        FontMetrics fm = font != null ? g.getFontMetrics(font) : g.getFontMetrics();
        Insets insets = c.getInsets();
        Rectangle viewRect = new Rectangle(
            insets.left,
            insets.top,
            size.width - (insets.right + insets.left),
            size.height - (insets.bottom + insets.top));
        Rectangle iconRect = new Rectangle();
        Rectangle textRect = new Rectangle();

        View htmlView = DisplayTextSupport.isHtmlActive(button, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(button, displayText, font, button.getForeground())
            : null;
        String clipped = DisplayTextSupport.layoutCompoundLabel(
            c, fm, displayText, button.getIcon(),
            button.getVerticalAlignment(), button.getHorizontalAlignment(),
            button.getVerticalTextPosition(), button.getHorizontalTextPosition(),
            viewRect, iconRect, textRect,
            displayText == null ? 0 : button.getIconTextGap(),
            htmlView);

        g.setColor(button.getBackground());
        if ((model.isArmed() && model.isPressed()) || model.isSelected()) {
            paintButtonPressed(g, button);
        }
        if (button.getIcon() != null) {
            paintIcon(g, button, iconRect);
        }
        if (clipped != null && !clipped.isEmpty()) {
            if (htmlView != null) {
                htmlView.paint(g, textRect);
            } else {
                paintTranslatedText(g, button, fm, textRect, originalText, clipped);
            }
        }
        if (button.isFocusPainted() && button.hasFocus()) {
            paintFocus(g, button, viewRect, textRect, iconRect);
        }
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

    private void paintTranslatedText(
            Graphics g, AbstractButton button, FontMetrics fm, Rectangle textRect,
            String originalText, String clipped) {
        if (button.getDisplayedMnemonicIndex() < 0 || Objects.equals(originalText, clipped)) {
            super.paintText(g, (JComponent) button, textRect, clipped);
            return;
        }
        ButtonModel model = button.getModel();
        int mnemonicIndex = DisplayTextSupport.resolveMnemonicIndex(
            originalText, clipped, button.getDisplayedMnemonicIndex());
        Color color;
        if (model.isEnabled()) {
            color = button.getForeground();
        } else if (model.isSelected()) {
            color = button.getBackground();
        } else {
            color = getDisabledTextColor();
        }
        g.setColor(color != null ? color : button.getForeground());
        DisplayTextSupport.drawStringUnderlineCharAt(
            button, g, clipped, mnemonicIndex, textRect.x, textRect.y + fm.getAscent());
    }
}
