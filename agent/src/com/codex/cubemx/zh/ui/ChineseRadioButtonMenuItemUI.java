package com.codex.cubemx.zh.ui;

import java.awt.Color;
import java.awt.Dimension;
import java.awt.Font;
import java.awt.Graphics;
import java.awt.Rectangle;
import javax.swing.Icon;
import javax.swing.JComponent;
import javax.swing.JMenuItem;
import javax.swing.plaf.ComponentUI;
import javax.swing.plaf.basic.BasicRadioButtonMenuItemUI;

public class ChineseRadioButtonMenuItemUI extends BasicRadioButtonMenuItemUI implements MenuItemPaintSupport.Host {
    public static ComponentUI createUI(JComponent c) {
        return new ChineseRadioButtonMenuItemUI();
    }

    @Override
    public void uninstallUI(JComponent c) {
        DisplayTextSupport.clearHtmlView(c);
        super.uninstallUI(c);
    }

    @Override
    protected Dimension getPreferredMenuItemSize(
            JComponent c, Icon checkIcon, Icon arrowIcon, int defaultTextIconGap) {
        return MenuItemPaintSupport.getPreferredMenuItemSize(this, c, checkIcon, arrowIcon, defaultTextIconGap);
    }

    @Override
    protected void paintMenuItem(
            Graphics g, JComponent c, Icon checkIcon, Icon arrowIcon,
            Color background, Color foreground, int defaultTextIconGap) {
        MenuItemPaintSupport.paintMenuItem(
            this, g, c, checkIcon, arrowIcon, background, foreground, defaultTextIconGap);
    }

    @Override
    public Dimension getMinimumSize(JComponent c) {
        return MenuItemPaintSupport.getMinimumSize(this, c);
    }

    @Override
    public Dimension getMaximumSize(JComponent c) {
        return MenuItemPaintSupport.getMaximumSize(this, c);
    }

    @Override
    public String propertyPrefix() {
        return getPropertyPrefix();
    }

    @Override
    public String acceleratorDelimiter() {
        return acceleratorDelimiter;
    }

    @Override
    public Font acceleratorFont() {
        return acceleratorFont;
    }

    @Override
    public Color disabledForeground() {
        return disabledForeground;
    }

    @Override
    public Color acceleratorForeground() {
        return acceleratorForeground;
    }

    @Override
    public Color acceleratorSelectionForeground() {
        return acceleratorSelectionForeground;
    }

    @Override
    public Color selectionForeground() {
        return selectionForeground;
    }

    @Override
    public Icon checkIcon() {
        return checkIcon;
    }

    @Override
    public Icon arrowIcon() {
        return arrowIcon;
    }

    @Override
    public void paintMenuBackground(Graphics g, JMenuItem item, Color bgColor) {
        paintBackground(g, item, bgColor);
    }

    @Override
    public void paintMenuText(Graphics g, JMenuItem item, Rectangle textRect, String text) {
        paintText(g, item, textRect, text);
    }
}
