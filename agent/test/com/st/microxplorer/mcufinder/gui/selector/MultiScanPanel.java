package com.st.microxplorer.mcufinder.gui.selector;

import javax.swing.JPanel;
import javax.swing.JTextField;

public final class MultiScanPanel extends JPanel {
    private final JTextField count = new JTextField();

    public MultiScanPanel() {
        count.setEditable(false);
        count.setOpaque(false);
        count.setBorder(null);
        add(count);
    }

    public JTextField getNbItemText() {
        return count;
    }
}
