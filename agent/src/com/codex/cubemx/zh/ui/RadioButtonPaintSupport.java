package com.codex.cubemx.zh.ui;

import java.awt.Color;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.FontMetrics;
import java.awt.Graphics;
import java.awt.Insets;
import java.awt.Rectangle;
import javax.swing.AbstractButton;
import javax.swing.ButtonModel;
import javax.swing.Icon;
import javax.swing.JComponent;
import javax.swing.text.View;

final class RadioButtonPaintSupport {
    interface Host {
        Icon defaultIcon();
        Color disabledTextColor();
        void paintRadioFocus(Graphics g, Rectangle textRect, Dimension size);
    }

    private RadioButtonPaintSupport() {
    }

    static void paint(Host host, Graphics g, JComponent c) {
        AbstractButton button = (AbstractButton) c;
        ButtonModel model = button.getModel();
        Dimension size = c.getSize();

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

        Icon altIcon = button.getIcon();
        Icon layoutIcon = altIcon != null ? altIcon : host.defaultIcon();

        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        Color effectiveFg = model.isEnabled() ? button.getForeground() : host.disabledTextColor();
        View htmlView = DisplayTextSupport.isHtmlActive(button, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(button, displayText, font, effectiveFg)
            : null;

        String clippedText = DisplayTextSupport.layoutCompoundLabel(
            c, fm, displayText, layoutIcon,
            button.getVerticalAlignment(), button.getHorizontalAlignment(),
            button.getVerticalTextPosition(), button.getHorizontalTextPosition(),
            viewRect, iconRect, textRect,
            displayText == null ? 0 : button.getIconTextGap(),
            htmlView);

        if (c.isOpaque()) {
            g.setColor(button.getBackground());
            g.fillRect(0, 0, size.width, size.height);
        }

        if (altIcon != null) {
            Icon stateIcon = resolveStateIcon(button, model);
            if (stateIcon != null) {
                stateIcon.paintIcon(c, g, iconRect.x, iconRect.y);
            }
        } else if (layoutIcon != null) {
            layoutIcon.paintIcon(c, g, iconRect.x, iconRect.y);
        }

        if (clippedText != null) {
            if (htmlView != null) {
                htmlView.paint(g, textRect);
            } else if (!clippedText.isEmpty()) {
                int mnemonicIndex = DisplayTextSupport.resolveMnemonicIndex(
                    originalText, clippedText, button.getDisplayedMnemonicIndex());
                g.setColor(effectiveFg != null ? effectiveFg : button.getForeground());
                DisplayTextSupport.drawStringUnderlineCharAt(
                    c, g, clippedText, mnemonicIndex, textRect.x, textRect.y + fm.getAscent());
            }
            if (button.hasFocus() && button.isFocusPainted()
                    && textRect.width > 0 && textRect.height > 0) {
                host.paintRadioFocus(g, textRect, size);
            }
        }
    }

    static Dimension getPreferredSize(Host host, JComponent c) {
        AbstractButton button = (AbstractButton) c;
        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        View htmlView = DisplayTextSupport.isHtmlActive(button, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(button, displayText, button.getFont(), button.getForeground())
            : null;
        return DisplayTextSupport.computePreferredButtonSize(
            button, host.defaultIcon(), button.getIconTextGap(), displayText, htmlView);
    }

    static Dimension getMinimumSize(Host host, JComponent c) {
        Dimension preferred = getPreferredSize(host, c);
        AbstractButton button = (AbstractButton) c;
        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        View htmlView = DisplayTextSupport.isHtmlActive(button, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(button, displayText, button.getFont(), button.getForeground())
            : null;
        return DisplayTextSupport.adjustHtmlMinSize(preferred, htmlView);
    }

    static Dimension getMaximumSize(Host host, JComponent c) {
        Dimension preferred = getPreferredSize(host, c);
        AbstractButton button = (AbstractButton) c;
        String originalText = button.getText();
        String displayText = DisplayTextSupport.translate(button, "button", originalText);
        View htmlView = DisplayTextSupport.isHtmlActive(button, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(button, displayText, button.getFont(), button.getForeground())
            : null;
        return DisplayTextSupport.adjustHtmlMaxSize(preferred, htmlView);
    }

    private static Icon resolveStateIcon(AbstractButton button, ButtonModel model) {
        Icon icon = null;
        if (!model.isEnabled()) {
            icon = model.isSelected() ? button.getDisabledSelectedIcon() : button.getDisabledIcon();
        } else if (model.isPressed() && model.isArmed()) {
            icon = button.getPressedIcon();
            if (icon == null) {
                icon = button.getSelectedIcon();
            }
        } else if (model.isSelected()) {
            if (button.isRolloverEnabled() && model.isRollover()) {
                icon = button.getRolloverSelectedIcon();
                if (icon == null) {
                    icon = button.getSelectedIcon();
                }
            } else {
                icon = button.getSelectedIcon();
            }
        } else if (button.isRolloverEnabled() && model.isRollover()) {
            icon = button.getRolloverIcon();
        }
        return icon != null ? icon : button.getIcon();
    }
}
