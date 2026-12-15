package com.codex.cubemx.zh.ui;

import java.awt.Color;
import java.awt.Component;
import java.awt.Container;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.FontMetrics;
import java.awt.Graphics;
import java.awt.Insets;
import java.awt.Rectangle;
import java.awt.event.InputEvent;
import java.awt.event.KeyEvent;
import java.util.Objects;
import javax.swing.ButtonModel;
import javax.swing.Icon;
import javax.swing.JCheckBoxMenuItem;
import javax.swing.JComponent;
import javax.swing.JMenu;
import javax.swing.JMenuItem;
import javax.swing.JRadioButtonMenuItem;
import javax.swing.KeyStroke;
import javax.swing.UIManager;
import javax.swing.plaf.basic.BasicGraphicsUtils;
import javax.swing.text.View;

final class MenuItemPaintSupport {
    interface Host {
        String propertyPrefix();
        String acceleratorDelimiter();
        Font acceleratorFont();
        Color disabledForeground();
        Color acceleratorForeground();
        Color acceleratorSelectionForeground();
        Color selectionForeground();
        Icon checkIcon();
        Icon arrowIcon();
        void paintMenuBackground(Graphics g, JMenuItem item, Color bgColor);
        void paintMenuText(Graphics g, JMenuItem item, Rectangle textRect, String text);
    }

    private MenuItemPaintSupport() {
    }

    static Dimension getPreferredMenuItemSize(
            Host host, JComponent c, Icon checkIcon, Icon arrowIcon, int defaultTextIconGap) {
        JMenuItem item = (JMenuItem) c;
        Font font = item.getFont();
        if (font == null) {
            return new Dimension(0, 0);
        }
        FontMetrics fm = item.getFontMetrics(font);
        String originalText = item.getText();
        String displayText = DisplayTextSupport.translate(item, "menu", originalText);
        View htmlView = DisplayTextSupport.isHtmlActive(item, originalText, displayText)
            ? DisplayTextSupport.getHtmlView(item, displayText, font, item.getForeground())
            : null;

        int gap = Math.max(defaultTextIconGap, 4);
        Insets insets = item.getInsets();
        if (isTopLevelMenu(item)) {
            Rectangle viewR = new Rectangle(0, 0, Short.MAX_VALUE, Short.MAX_VALUE);
            Rectangle iconR = new Rectangle();
            Rectangle textR = new Rectangle();
            DisplayTextSupport.layoutCompoundLabel(
                item, fm, displayText, item.getIcon(),
                item.getVerticalAlignment(), item.getHorizontalAlignment(),
                item.getVerticalTextPosition(), item.getHorizontalTextPosition(),
                viewR, iconR, textR,
                displayText == null ? 0 : gap,
                htmlView);
            int x1 = Math.min(iconR.x, textR.x);
            int x2 = Math.max(iconR.x + iconR.width, textR.x + textR.width);
            int y1 = Math.min(iconR.y, textR.y);
            int y2 = Math.max(iconR.y + iconR.height, textR.y + textR.height);
            int width = (x2 - x1) + insets.left + insets.right + gap;
            int height = (y2 - y1) + insets.top + insets.bottom;
            return makeOddSize(width, height, host.propertyPrefix());
        }

        PopupColumns columns = measurePopupColumns(host, item, checkIcon, arrowIcon, displayText, htmlView);
        int leadingGap = getLeadingGap(host.propertyPrefix());
        int afterCheckGap = getAfterCheckGap(host.propertyPrefix(), gap);
        int minTextOffset = getMinTextOffset(host.propertyPrefix());

        int width = leadingGap;
        if (columns.maxCheckWidth > 0) {
            width += columns.maxCheckWidth + afterCheckGap;
        }
        if (minTextOffset > 0 && width < minTextOffset) {
            width = minTextOffset;
        }
        if (columns.maxIconWidth > 0) {
            width += columns.maxIconWidth + gap;
        }
        if (columns.maxTextWidth > 0) {
            width += columns.maxTextWidth + gap;
        }
        if (columns.maxAccWidth > 0) {
            width += Math.max(gap * 2, 12) + columns.maxAccWidth + gap;
        }
        if (columns.maxArrowWidth > 0) {
            width += columns.maxArrowWidth + gap;
        }
        width += insets.left + insets.right;

        int textHeight = measureTextHeight(fm, displayText, htmlView);
        int iconHeight = item.getIcon() != null ? item.getIcon().getIconHeight() : 0;
        int checkHeight = checkIcon != null ? checkIcon.getIconHeight() : 0;
        int arrowHeight = arrowIcon != null ? arrowIcon.getIconHeight() : 0;
        String accText = formatAccelerator(item.getAccelerator(), host.acceleratorDelimiter());
        int accHeight = 0;
        if (!accText.isEmpty()) {
            Font accFont = resolveAccFont(host, font);
            accHeight = item.getFontMetrics(accFont).getHeight();
        }
        int contentHeight = Math.max(Math.max(checkHeight, iconHeight),
            Math.max(textHeight, Math.max(accHeight, arrowHeight)));
        int height = contentHeight + insets.top + insets.bottom;
        return makeOddSize(width, height, host.propertyPrefix());
    }

    static void paintMenuItem(
            Host host,
            Graphics g,
            JComponent c,
            Icon checkIcon,
            Icon arrowIcon,
            Color background,
            Color foreground,
            int defaultTextIconGap) {
        JMenuItem item = (JMenuItem) c;
        Font oldFont = g.getFont();
        Color oldColor = g.getColor();
        Font font = item.getFont();
        if (font != null) {
            g.setFont(font);
        }

        try {
            host.paintMenuBackground(g, item, background);

            Insets insets = item.getInsets();
            Rectangle viewR = new Rectangle(
                insets.left,
                insets.top,
                Math.max(0, item.getWidth() - insets.left - insets.right),
                Math.max(0, item.getHeight() - insets.top - insets.bottom));

            String originalText = item.getText();
            String displayText = DisplayTextSupport.translate(item, "menu", originalText);
            boolean armedOrSelected = isArmedOrSelected(item);
            Color effectiveTextColor = resolveTextColor(host, item, foreground, armedOrSelected);
            View htmlView = DisplayTextSupport.isHtmlActive(item, originalText, displayText)
                ? DisplayTextSupport.getHtmlView(item, displayText, font, effectiveTextColor)
                : null;
            FontMetrics fm = font != null ? g.getFontMetrics(font) : g.getFontMetrics();
            int gap = Math.max(defaultTextIconGap, 4);

            if (isTopLevelMenu(item)) {
                Rectangle iconR = new Rectangle();
                Rectangle textR = new Rectangle();
                String clipped = DisplayTextSupport.layoutCompoundLabel(
                    item, fm, displayText, item.getIcon(),
                    item.getVerticalAlignment(), item.getHorizontalAlignment(),
                    item.getVerticalTextPosition(), item.getHorizontalTextPosition(),
                    viewR, iconR, textR,
                    displayText == null ? 0 : gap,
                    htmlView);
                Icon paintIcon = resolvePaintIcon(item);
                if (paintIcon != null) {
                    paintIcon.paintIcon(item, g, iconR.x, iconR.y);
                }
                paintTextContent(host, g, item, fm, textR, originalText, displayText, clipped, htmlView, foreground);
                return;
            }

            PopupColumns columns = measurePopupColumns(host, item, checkIcon, arrowIcon, displayText, htmlView);
            int leadingGap = getLeadingGap(host.propertyPrefix());
            int afterCheckGap = getAfterCheckGap(host.propertyPrefix(), gap);
            int minTextOffset = getMinTextOffset(host.propertyPrefix());
            boolean ltr = item.getComponentOrientation().isLeftToRight();

            int cursor = viewR.x + leadingGap;
            Rectangle checkR = new Rectangle();
            if (columns.maxCheckWidth > 0) {
                if (checkIcon != null) {
                    int w = checkIcon.getIconWidth();
                    int h = checkIcon.getIconHeight();
                    checkR.setBounds(
                        cursor + (columns.maxCheckWidth - w) / 2,
                        centerY(viewR, h),
                        w, h);
                }
                cursor += columns.maxCheckWidth + afterCheckGap;
            }
            if (minTextOffset > 0 && cursor < viewR.x + minTextOffset) {
                cursor = viewR.x + minTextOffset;
            }

            Rectangle iconR = new Rectangle();
            Icon layoutIcon = item.getIcon();
            if (columns.maxIconWidth > 0) {
                if (layoutIcon != null) {
                    int w = layoutIcon.getIconWidth();
                    int h = layoutIcon.getIconHeight();
                    iconR.setBounds(
                        cursor + (columns.maxIconWidth - w) / 2,
                        centerY(viewR, h),
                        w, h);
                }
                cursor += columns.maxIconWidth + gap;
            }

            int rightEdge = viewR.x + viewR.width - gap;
            Rectangle arrowR = new Rectangle();
            if (columns.maxArrowWidth > 0) {
                if (arrowIcon != null) {
                    int w = arrowIcon.getIconWidth();
                    int h = arrowIcon.getIconHeight();
                    arrowR.setBounds(rightEdge - w, centerY(viewR, h), w, h);
                }
                rightEdge -= columns.maxArrowWidth + gap;
            }

            String accText = formatAccelerator(item.getAccelerator(), host.acceleratorDelimiter());
            Font accFont = resolveAccFont(host, font);
            FontMetrics accFm = accFont != null ? g.getFontMetrics(accFont) : fm;
            Rectangle accR = new Rectangle();
            if (columns.maxAccWidth > 0) {
                if (!accText.isEmpty()) {
                    int w = DisplayTextSupport.stringWidth(item, accFm, accText);
                    int h = accFm.getHeight();
                    accR.setBounds(rightEdge - w, centerY(viewR, h), w, h);
                }
                rightEdge -= columns.maxAccWidth + Math.max(gap * 2, 12);
            }

            int availTextWidth = Math.max(0, rightEdge - cursor);
            int textHeight = measureTextHeight(fm, displayText, htmlView);
            int textWidth;
            String clipped;
            if (htmlView != null) {
                textWidth = Math.min(availTextWidth, (int) Math.ceil(htmlView.getPreferredSpan(View.X_AXIS)));
                clipped = displayText;
            } else if (displayText != null && !displayText.isEmpty()) {
                clipped = BasicGraphicsUtils.getClippedString(item, fm, displayText, availTextWidth);
                textWidth = DisplayTextSupport.stringWidth(item, fm, clipped);
            } else {
                clipped = "";
                textWidth = 0;
            }
            Rectangle textR = new Rectangle(cursor, centerY(viewR, textHeight), textWidth, textHeight);

            if (!ltr) {
                mirrorRect(viewR, checkR);
                mirrorRect(viewR, iconR);
                mirrorRect(viewR, textR);
                mirrorRect(viewR, accR);
                mirrorRect(viewR, arrowR);
            }

            Color iconTint = armedOrSelected ? foreground : item.getForeground();
            if (checkIcon != null && checkR.width > 0) {
                g.setColor(iconTint);
                checkIcon.paintIcon(item, g, checkR.x, checkR.y);
            }

            Icon paintIcon = resolvePaintIcon(item);
            if (paintIcon != null && iconR.width > 0) {
                paintIcon.paintIcon(item, g, iconR.x, iconR.y);
            }

            g.setFont(font);
            g.setColor(item.getForeground());
            paintTextContent(host, g, item, fm, textR, originalText, displayText, clipped, htmlView, foreground);

            if (!accText.isEmpty() && accR.width > 0) {
                paintAccelerator(host, g, item, accFont, accFm, accR, accText, armedOrSelected);
            }

            if (arrowIcon != null && arrowR.width > 0) {
                g.setColor(iconTint);
                arrowIcon.paintIcon(item, g, arrowR.x, arrowR.y);
            }
        } finally {
            g.setColor(oldColor);
            g.setFont(oldFont);
        }
    }

    static Dimension getMinimumSize(Host host, JComponent c) {
        JMenuItem item = (JMenuItem) c;
        String originalText = item.getText();
        String displayText = DisplayTextSupport.translate(item, "menu", originalText);
        if (!DisplayTextSupport.isHtmlActive(item, originalText, displayText)) {
            return null;
        }
        View htmlView = DisplayTextSupport.getHtmlView(item, displayText, item.getFont(), item.getForeground());
        if (htmlView == null) {
            return null;
        }
        return DisplayTextSupport.adjustHtmlMinSize(item.getPreferredSize(), htmlView);
    }

    static Dimension getMaximumSize(Host host, JComponent c) {
        JMenuItem item = (JMenuItem) c;
        String originalText = item.getText();
        String displayText = DisplayTextSupport.translate(item, "menu", originalText);
        if (!DisplayTextSupport.isHtmlActive(item, originalText, displayText)) {
            return null;
        }
        View htmlView = DisplayTextSupport.getHtmlView(item, displayText, item.getFont(), item.getForeground());
        if (htmlView == null) {
            return null;
        }
        return DisplayTextSupport.adjustHtmlMaxSize(item.getPreferredSize(), htmlView);
    }

    private static void paintTextContent(
            Host host,
            Graphics g,
            JMenuItem item,
            FontMetrics fm,
            Rectangle textR,
            String originalText,
            String displayText,
            String clipped,
            View htmlView,
            Color selectionForeground) {
        if (displayText == null || displayText.isEmpty()) {
            return;
        }
        if (htmlView != null) {
            htmlView.paint(g, textR);
            return;
        }
        if (clipped == null || clipped.isEmpty()) {
            return;
        }
        if (Objects.equals(originalText, displayText) || item.getDisplayedMnemonicIndex() < 0) {
            host.paintMenuText(g, item, textR, clipped);
            return;
        }
        int mnemonicIndex = DisplayTextSupport.resolveMnemonicIndex(
            originalText, clipped, item.getDisplayedMnemonicIndex());
        ButtonModel model = item.getModel();
        int y = textR.y + fm.getAscent();
        if (!model.isEnabled()) {
            Color disabledColor = resolveDisabledColor(host);
            if (disabledColor != null) {
                g.setColor(disabledColor);
                DisplayTextSupport.drawStringUnderlineCharAt(item, g, clipped, mnemonicIndex, textR.x, y);
            } else {
                g.setColor(item.getBackground().brighter());
                DisplayTextSupport.drawStringUnderlineCharAt(item, g, clipped, mnemonicIndex, textR.x, y);
                g.setColor(item.getBackground().darker());
                DisplayTextSupport.drawStringUnderlineCharAt(item, g, clipped, mnemonicIndex, textR.x - 1, y - 1);
            }
        } else {
            if (isArmedOrSelected(item) && selectionForeground != null) {
                g.setColor(selectionForeground);
            } else {
                g.setColor(item.getForeground());
            }
            DisplayTextSupport.drawStringUnderlineCharAt(item, g, clipped, mnemonicIndex, textR.x, y);
        }
    }

    private static void paintAccelerator(
            Host host,
            Graphics g,
            JMenuItem item,
            Font accFont,
            FontMetrics accFm,
            Rectangle accR,
            String accText,
            boolean armedOrSelected) {
        g.setFont(accFont);
        int y = accR.y + accFm.getAscent();
        if (!item.getModel().isEnabled()) {
            Color disabledColor = resolveDisabledColor(host);
            if (disabledColor != null) {
                g.setColor(disabledColor);
                DisplayTextSupport.drawString(item, g, accText, accR.x, y);
            } else {
                g.setColor(item.getBackground().brighter());
                DisplayTextSupport.drawString(item, g, accText, accR.x, y);
                g.setColor(item.getBackground().darker());
                DisplayTextSupport.drawString(item, g, accText, accR.x - 1, y - 1);
            }
        } else {
            Color color = armedOrSelected ? host.acceleratorSelectionForeground() : host.acceleratorForeground();
            g.setColor(color != null ? color : item.getForeground());
            DisplayTextSupport.drawString(item, g, accText, accR.x, y);
        }
    }

    private static PopupColumns measurePopupColumns(
            Host host, JMenuItem target, Icon checkIcon, Icon arrowIcon, String targetDisplayText, View targetHtmlView) {
        PopupColumns columns = new PopupColumns();
        Container parent = target.getParent();
        if (parent != null) {
            for (Component child : parent.getComponents()) {
                if (child instanceof JMenuItem sibling && sibling.isVisible()) {
                    if (sibling == target) {
                        accumulateItem(columns, target, checkIcon, arrowIcon, targetDisplayText, targetHtmlView,
                            host.acceleratorDelimiter(), host.acceleratorFont());
                    } else {
                        accumulateSibling(columns, sibling, host);
                    }
                }
            }
        } else {
            accumulateItem(columns, target, checkIcon, arrowIcon, targetDisplayText, targetHtmlView,
                host.acceleratorDelimiter(), host.acceleratorFont());
        }
        return columns;
    }

    private static void accumulateSibling(PopupColumns columns, JMenuItem sibling, Host fallbackHost) {
        Icon sibCheck = null;
        Icon sibArrow = null;
        String delimiter = fallbackHost.acceleratorDelimiter();
        Font accFont = fallbackHost.acceleratorFont();
        if (sibling.getUI() instanceof Host siblingHost) {
            sibCheck = siblingHost.checkIcon();
            sibArrow = siblingHost.arrowIcon();
            delimiter = siblingHost.acceleratorDelimiter();
            accFont = siblingHost.acceleratorFont();
        } else {
            if (sibling instanceof JCheckBoxMenuItem) {
                sibCheck = UIManager.getIcon("CheckBoxMenuItem.checkIcon");
            } else if (sibling instanceof JRadioButtonMenuItem) {
                sibCheck = UIManager.getIcon("RadioButtonMenuItem.checkIcon");
            }
            if (sibling instanceof JMenu) {
                sibArrow = UIManager.getIcon("Menu.arrowIcon");
            }
        }
        String orig = sibling.getText();
        String translated = DisplayTextSupport.translate(sibling, "menu", orig);
        View html = DisplayTextSupport.isHtmlActive(sibling, orig, translated)
            ? DisplayTextSupport.getHtmlView(sibling, translated, sibling.getFont(), sibling.getForeground())
            : null;
        accumulateItem(columns, sibling, sibCheck, sibArrow, translated, html, delimiter, accFont);
    }

    private static void accumulateItem(
            PopupColumns columns,
            JMenuItem item,
            Icon checkIcon,
            Icon arrowIcon,
            String displayText,
            View htmlView,
            String delimiter,
            Font accFont) {
        if (checkIcon != null) {
            columns.maxCheckWidth = Math.max(columns.maxCheckWidth, checkIcon.getIconWidth());
        }
        Icon icon = item.getIcon();
        if (icon != null) {
            columns.maxIconWidth = Math.max(columns.maxIconWidth, icon.getIconWidth());
        }
        Font font = item.getFont();
        if (font != null) {
            FontMetrics fm = item.getFontMetrics(font);
            int textWidth = htmlView != null
                ? (int) Math.ceil(htmlView.getPreferredSpan(View.X_AXIS))
                : DisplayTextSupport.stringWidth(item, fm, displayText);
            columns.maxTextWidth = Math.max(columns.maxTextWidth, textWidth);
        }
        String accText = formatAccelerator(item.getAccelerator(), delimiter);
        if (!accText.isEmpty()) {
            Font effectiveAccFont = accFont != null ? accFont : font;
            if (effectiveAccFont != null) {
                int accWidth = DisplayTextSupport.stringWidth(item, item.getFontMetrics(effectiveAccFont), accText);
                columns.maxAccWidth = Math.max(columns.maxAccWidth, accWidth);
            }
        }
        if (arrowIcon != null) {
            columns.maxArrowWidth = Math.max(columns.maxArrowWidth, arrowIcon.getIconWidth());
        }
    }

    private static boolean isTopLevelMenu(JMenuItem item) {
        return item instanceof JMenu menu && menu.isTopLevelMenu();
    }

    private static boolean isArmedOrSelected(JMenuItem item) {
        ButtonModel model = item.getModel();
        return model.isArmed() || (item instanceof JMenu && model.isSelected());
    }

    private static Color resolveDisabledColor(Host host) {
        Color fromUIManager = UIManager.getColor("MenuItem.disabledForeground");
        if (fromUIManager != null) {
            return fromUIManager;
        }
        return host.disabledForeground();
    }

    private static Color resolveTextColor(Host host, JMenuItem item, Color selectionForeground, boolean armedOrSelected) {
        if (!item.getModel().isEnabled()) {
            Color disabled = resolveDisabledColor(host);
            return disabled != null ? disabled : item.getForeground();
        }
        if (armedOrSelected && selectionForeground != null) {
            return selectionForeground;
        }
        return item.getForeground();
    }

    private static Font resolveAccFont(Host host, Font fallback) {
        Font acc = host.acceleratorFont();
        return acc != null ? acc : fallback;
    }

    private static Icon resolvePaintIcon(JMenuItem item) {
        Icon icon = item.getIcon();
        if (icon == null) {
            return null;
        }
        ButtonModel model = item.getModel();
        Icon state = null;
        if (!model.isEnabled()) {
            state = model.isSelected() ? item.getDisabledSelectedIcon() : item.getDisabledIcon();
        } else if (model.isPressed() && model.isArmed()) {
            state = item.getPressedIcon();
            if (state == null && model.isSelected()) {
                state = item.getSelectedIcon();
            }
        } else if (model.isSelected()) {
            state = item.getSelectedIcon();
        }
        return state != null ? state : icon;
    }

    private static String formatAccelerator(KeyStroke accelerator, String delimiter) {
        if (accelerator == null) {
            return "";
        }
        String sep = delimiter != null ? delimiter : "+";
        StringBuilder sb = new StringBuilder();
        int modifiers = accelerator.getModifiers();
        if (modifiers > 0) {
            String modText = InputEvent.getModifiersExText(modifiers);
            if (modText != null && !modText.isEmpty()) {
                sb.append(modText).append(sep);
            }
        }
        int keyCode = accelerator.getKeyCode();
        if (keyCode != 0) {
            sb.append(KeyEvent.getKeyText(keyCode));
        } else if (accelerator.getKeyChar() != KeyEvent.CHAR_UNDEFINED) {
            sb.append(accelerator.getKeyChar());
        }
        return sb.toString();
    }

    private static int measureTextHeight(FontMetrics fm, String displayText, View htmlView) {
        if (htmlView != null) {
            return (int) Math.ceil(htmlView.getPreferredSpan(View.Y_AXIS));
        }
        if (displayText == null || displayText.isEmpty() || fm == null) {
            return 0;
        }
        return fm.getHeight();
    }

    private static int getLeadingGap(String prefix) {
        Object value = UIManager.get(prefix + ".leadingGap");
        return value instanceof Number number ? Math.max(0, number.intValue()) : 4;
    }

    private static int getAfterCheckGap(String prefix, int defaultGap) {
        Object value = UIManager.get(prefix + ".afterCheckIconGap");
        return value instanceof Number number ? Math.max(0, number.intValue()) : defaultGap;
    }

    private static int getMinTextOffset(String prefix) {
        Object value = UIManager.get(prefix + ".minimumTextOffset");
        return value instanceof Number number ? Math.max(0, number.intValue()) : 0;
    }

    private static int centerY(Rectangle viewR, int height) {
        return viewR.y + Math.max(0, (viewR.height - height) / 2);
    }

    private static void mirrorRect(Rectangle viewR, Rectangle rect) {
        if (rect.width > 0 || rect.height > 0) {
            rect.x = viewR.x + viewR.width - (rect.x - viewR.x) - rect.width;
        }
    }

    private static Dimension makeOddSize(int width, int height, String prefix) {
        if (width % 2 == 0) {
            width++;
        }
        if (height % 2 == 0 && !Boolean.TRUE.equals(UIManager.get(prefix + ".evenHeight"))) {
            height++;
        }
        return new Dimension(width, height);
    }

    private static final class PopupColumns {
        int maxCheckWidth;
        int maxIconWidth;
        int maxTextWidth;
        int maxAccWidth;
        int maxArrowWidth;
    }
}
