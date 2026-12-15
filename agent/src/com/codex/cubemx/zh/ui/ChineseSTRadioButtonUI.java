package com.codex.cubemx.zh.ui;

import java.awt.Color;
import java.awt.Dimension;
import java.awt.Graphics;
import java.awt.Rectangle;
import javax.swing.Icon;
import javax.swing.JComponent;
import javax.swing.plaf.ComponentUI;
import com.st.microxplorer.stobjectsui.STRadioButtonUI;

public class ChineseSTRadioButtonUI extends STRadioButtonUI implements RadioButtonPaintSupport.Host {
    public static ComponentUI createUI(JComponent c) {
        return new ChineseSTRadioButtonUI();
    }

    @Override
    public void uninstallUI(JComponent c) {
        DisplayTextSupport.clearHtmlView(c);
        super.uninstallUI(c);
    }

    @Override
    public synchronized void paint(Graphics g, JComponent c) {
        RadioButtonPaintSupport.paint(this, g, c);
    }

    @Override
    public Dimension getPreferredSize(JComponent c) {
        return RadioButtonPaintSupport.getPreferredSize(this, c);
    }

    @Override
    public Dimension getMinimumSize(JComponent c) {
        return RadioButtonPaintSupport.getMinimumSize(this, c);
    }

    @Override
    public Dimension getMaximumSize(JComponent c) {
        return RadioButtonPaintSupport.getMaximumSize(this, c);
    }

    @Override
    public Icon defaultIcon() {
        return getDefaultIcon();
    }

    @Override
    public Color disabledTextColor() {
        return javax.swing.UIManager.getColor("Button.disabledText");
    }

    @Override
    public void paintRadioFocus(Graphics g, Rectangle textRect, Dimension size) {
        paintFocus(g, textRect, size);
    }
}
