package com.codex.cubemx.zh.ui;

import com.codex.cubemx.zh.AgentLogger;
import com.codex.cubemx.zh.UiInstaller;
import java.awt.Color;
import java.awt.Component;
import java.awt.ComponentOrientation;
import java.awt.Font;
import java.awt.event.ContainerEvent;
import java.awt.event.ContainerListener;
import java.beans.PropertyChangeEvent;
import java.beans.PropertyChangeListener;
import java.util.Objects;
import javax.swing.Icon;
import javax.swing.JComponent;
import javax.swing.JLabel;
import javax.swing.JTabbedPane;
import javax.swing.event.ChangeEvent;
import javax.swing.event.ChangeListener;

public final class TabHeaderAdapter {
    private static final String ROLE = "tab";
    private static final String STATE_KEY = "com.codex.cubemx.zh.tabHeaderState";

    private TabHeaderAdapter() {
    }

    public static void install(JComponent component) {
        if (!(component instanceof JTabbedPane tabs)) {
            return;
        }

        Object existing = tabs.getClientProperty(STATE_KEY);
        if (existing instanceof TabAdapterState state) {
            state.syncAll();
            return;
        }

        var state = new TabAdapterState(tabs);
        tabs.putClientProperty(STATE_KEY, state);
        state.attach();
        state.syncAll();
    }

    private static String translateSafely(JTabbedPane tabs, String text) {
        if (text == null || text.isEmpty()) {
            return text;
        }
        try {
            return UiInstaller.translate(tabs, ROLE, text);
        } catch (Throwable failure) {
            AgentLogger.warn("tab header translation failed", failure);
            return text;
        }
    }

    private static final class TabAdapterState
            implements PropertyChangeListener, ContainerListener, ChangeListener {
        private final JTabbedPane tabs;
        private boolean syncing;
        private boolean disabled;

        TabAdapterState(JTabbedPane tabs) {
            this.tabs = tabs;
        }

        void attach() {
            tabs.addPropertyChangeListener("indexForTitle", this);
            tabs.addPropertyChangeListener("indexForTabComponent", this);
            tabs.addPropertyChangeListener("indexForNullComponent", this);
            tabs.addPropertyChangeListener("mnemonicAt", this);
            tabs.addPropertyChangeListener("enabled", this);
            tabs.addPropertyChangeListener("font", this);
            tabs.addPropertyChangeListener("foreground", this);
            tabs.addPropertyChangeListener("background", this);
            tabs.addPropertyChangeListener("componentOrientation", this);
            tabs.addPropertyChangeListener("UI", this);
            tabs.addContainerListener(this);
            tabs.addChangeListener(this);
        }

        @Override
        public void propertyChange(PropertyChangeEvent event) {
            String property = event.getPropertyName();
            if (("indexForTitle".equals(property) || "indexForTabComponent".equals(property))
                    && event.getNewValue() instanceof Integer index) {
                syncSingle(index);
            } else {
                syncAll();
            }
        }

        @Override
        public void componentAdded(ContainerEvent event) {
            syncAll();
        }

        @Override
        public void componentRemoved(ContainerEvent event) {
            syncAll();
        }

        @Override
        public void stateChanged(ChangeEvent event) {
            syncAll();
        }

        void syncAll() {
            if (syncing || disabled) {
                return;
            }
            syncing = true;
            try {
                int count = tabs.getTabCount();
                for (int index = 0; index < count; index++) {
                    syncTab(index);
                }
            } catch (Throwable failure) {
                disabled = true;
                AgentLogger.warn("tab header updates disabled", failure);
            } finally {
                syncing = false;
            }
        }

        private void syncSingle(int index) {
            if (syncing || disabled) {
                return;
            }
            syncing = true;
            try {
                if (index >= 0 && index < tabs.getTabCount()) {
                    syncTab(index);
                }
            } catch (Throwable failure) {
                disabled = true;
                AgentLogger.warn("tab header updates disabled", failure);
            } finally {
                syncing = false;
            }
        }

        private void syncTab(int index) {
            Component existing = tabs.getTabComponentAt(index);
            if (existing != null && !(existing instanceof TranslatedTabLabel)) {
                return;
            }

            String sourceTitle = tabs.getTitleAt(index);
            String translatedTitle = translateSafely(tabs, sourceTitle);
            if (Objects.equals(sourceTitle, translatedTitle)) {
                if (existing instanceof TranslatedTabLabel) {
                    tabs.setTabComponentAt(index, null);
                }
                return;
            }

            String translatedToolTip = translateSafely(tabs, tabs.getToolTipTextAt(index));
            TranslatedTabLabel label = existing instanceof TranslatedTabLabel reused
                ? reused
                : new TranslatedTabLabel();
            label.syncFrom(tabs, index, translatedTitle, translatedToolTip);
            if (existing == null) {
                tabs.setTabComponentAt(index, label);
            }
        }
    }

    private static final class TranslatedTabLabel extends JLabel {
        private Icon syncedDisabledIcon;

        TranslatedTabLabel() {
            super("", JLabel.CENTER);
            setOpaque(false);
        }

        void syncFrom(JTabbedPane tabs, int index, String text, String toolTip) {
            if (!Objects.equals(getText(), text)) {
                setText(text);
            }
            Icon icon = tabs.getIconAt(index);
            if (getIcon() != icon) {
                setIcon(icon);
            }
            Icon disabledIcon = tabs.getDisabledIconAt(index);
            if (syncedDisabledIcon != disabledIcon) {
                syncedDisabledIcon = disabledIcon;
                setDisabledIcon(disabledIcon);
            }
            boolean enabled = tabs.isEnabled() && tabs.isEnabledAt(index);
            if (isEnabled() != enabled) {
                setEnabled(enabled);
            }
            Font font = tabs.getFont();
            if (!Objects.equals(getFont(), font)) {
                setFont(font);
            }
            Color foreground = tabs.getForegroundAt(index);
            if (!Objects.equals(getForeground(), foreground)) {
                setForeground(foreground);
            }
            Color background = tabs.getBackgroundAt(index);
            if (!Objects.equals(getBackground(), background)) {
                setBackground(background);
            }
            ComponentOrientation orientation = tabs.getComponentOrientation();
            if (!Objects.equals(getComponentOrientation(), orientation)) {
                setComponentOrientation(orientation);
            }
            if (!Objects.equals(getToolTipText(), toolTip)) {
                setToolTipText(toolTip);
            }
            int mnemonic = tabs.getMnemonicAt(index);
            if (getDisplayedMnemonic() != mnemonic) {
                setDisplayedMnemonic(mnemonic);
            }
        }
    }
}
