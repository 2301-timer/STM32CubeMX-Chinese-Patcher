package com.codex.cubemx.zh.ui;

import com.codex.cubemx.zh.UiInstaller;
import java.awt.Font;
import java.awt.Graphics;
import javax.swing.JComponent;
import javax.swing.JEditorPane;
import javax.swing.JLabel;
import javax.swing.JTextPane;
import javax.swing.plaf.basic.BasicTextPaneUI;
import javax.swing.text.BadLocationException;
import javax.swing.text.html.HTMLDocument;

/** ProjectBuilder also reads the document for its report. Paint just the known status lines. */
public final class GenerationMessageUI extends BasicTextPaneUI {
    private static final String SUCCESS = "The Code is successfully generated under :";
    private final JLabel display = new JLabel();

    public static void install(JComponent component) {
        if (component.getClass() == JTextPane.class && component.getUI() != null
                && component.getUI().getClass() == BasicTextPaneUI.class
                && message((JTextPane) component) != null) {
            ((JTextPane) component).setUI(new GenerationMessageUI());
        }
    }

    private static String message(JTextPane pane) {
        if (pane.isEditable() || !(pane.getDocument() instanceof HTMLDocument doc)
                || !Boolean.TRUE.equals(pane.getClientProperty(JEditorPane.HONOR_DISPLAY_PROPERTIES))
                || doc.getLength() > 120) {
            return null;
        }
        try {
            String value = doc.getText(0, doc.getLength()).strip();
            return switch (value) {
                case SUCCESS, "Project language : C", "Project language : Cpp", "Project language : C++" -> value;
                default -> null;
            };
        } catch (BadLocationException failure) {
            com.codex.cubemx.zh.AgentLogger.warn("code generation message unavailable", failure);
            return null;
        }
    }

    @Override
    protected void paintSafely(Graphics graphics) {
        var pane = (JTextPane) getComponent();
        var source = message(pane);
        var bounds = getVisibleEditorRect();
        if (source == null || bounds == null || pane.getSelectionStart() != pane.getSelectionEnd()) {
            super.paintSafely(graphics);
            return;
        }
        String translated = UiInstaller.translate(pane.getParent(), "label", source);
        if (translated.equals(source)) {
            super.paintSafely(graphics);
            return;
        }
        if (pane.isOpaque()) {
            paintBackground(graphics);
        }
        display.setText(translated);
        display.setForeground(pane.getForeground());
        display.setFont(source.equals(SUCCESS) ? pane.getFont().deriveFont(Font.BOLD) : pane.getFont());
        display.setSize(bounds.width, bounds.height);
        var copy = graphics.create(bounds.x, bounds.y, bounds.width, bounds.height);
        try {
            display.paint(copy);
        } finally {
            copy.dispose();
        }
    }
}
