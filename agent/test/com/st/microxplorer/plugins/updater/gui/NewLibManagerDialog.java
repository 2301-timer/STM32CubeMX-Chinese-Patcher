package com.st.microxplorer.plugins.updater.gui;

import javax.swing.JDialog;

public final class NewLibManagerDialog extends JDialog {
    private int titleReads;

    @Override
    public String getTitle() {
        titleReads++;
        return super.getTitle();
    }

    public int getTitleReads() {
        return titleReads;
    }
}
