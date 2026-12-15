package com.codex.cubemx.zh.renderer;

import com.codex.cubemx.zh.AgentLogger;
import java.awt.Component;
import java.awt.Dimension;
import java.awt.Graphics;
import java.awt.event.HierarchyEvent;
import java.awt.event.HierarchyListener;
import java.beans.PropertyChangeEvent;
import java.beans.PropertyChangeListener;
import java.lang.ref.WeakReference;
import java.util.ArrayList;
import java.util.Collections;
import java.util.IdentityHashMap;
import java.util.Map;
import java.util.Objects;
import java.util.Set;
import javax.swing.plaf.basic.BasicTableHeaderUI;
import javax.swing.JComponent;
import javax.swing.JTable;
import javax.swing.SwingUtilities;
import javax.swing.event.ChangeEvent;
import javax.swing.event.ListSelectionEvent;
import javax.swing.event.TableColumnModelEvent;
import javax.swing.event.TableColumnModelListener;
import javax.swing.plaf.TableHeaderUI;
import javax.swing.plaf.UIResource;
import javax.swing.table.JTableHeader;
import javax.swing.table.TableCellRenderer;
import javax.swing.table.TableColumn;
import javax.swing.table.TableColumnModel;

public final class HeaderRendererAdapter {
    private static final String ROLE = "table-header";
    private static final String TABLE_LISTENER_KEY = "com.codex.cubemx.zh.headerTableListener";
    private static final String HEADER_STATE_KEY = "com.codex.cubemx.zh.headerAdapterState";

    private HeaderRendererAdapter() {
    }

    public static void install(JComponent component) {
        if (component instanceof JTable table) {
            installOnTable(table);
        } else if (component instanceof JTableHeader header) {
            installOnHeader(header);
        }
    }

    private static void installOnTable(JTable table) {
        if (table.getClientProperty(TABLE_LISTENER_KEY) == null) {
            PropertyChangeListener listener = event -> {
                try {
                    String property = event.getPropertyName();
                    if ("tableHeader".equals(property)
                            || "columnModel".equals(property)
                            || "model".equals(property)
                            || "rowSorter".equals(property)
                            || "UI".equals(property)) {
                        JTableHeader header = table.getTableHeader();
                        if (header != null) {
                            installOnHeader(header);
                        }
                    }
                } catch (Throwable failure) {
                    AgentLogger.warn("table header resync failed", failure);
                }
            };
            table.putClientProperty(TABLE_LISTENER_KEY, listener);
            table.addPropertyChangeListener("tableHeader", listener);
            table.addPropertyChangeListener("columnModel", listener);
            table.addPropertyChangeListener("model", listener);
            table.addPropertyChangeListener("rowSorter", listener);
            table.addPropertyChangeListener("UI", listener);
        }

        JTableHeader header = table.getTableHeader();
        if (header != null) {
            installOnHeader(header);
        }
    }

    private static void installOnHeader(JTableHeader header) {
        Object existing = header.getClientProperty(HEADER_STATE_KEY);
        if (existing instanceof HeaderAdapterState state) {
            state.sync();
            return;
        }

        var state = new HeaderAdapterState(header);
        header.putClientProperty(HEADER_STATE_KEY, state);
        state.attach();
        state.sync();
    }

    private static TableCellRenderer wrap(TableCellRenderer delegate, JTableHeader header) {
        if (delegate == null || delegate instanceof TranslatingHeaderRenderer) {
            return delegate;
        }
        return delegate instanceof UIResource
            ? new UIResourceHeaderRenderer(delegate, header)
            : new TranslatingHeaderRenderer(delegate, header);
    }

    private static final class HeaderAdapterState
            implements PropertyChangeListener, TableColumnModelListener, HierarchyListener {
        private final JTableHeader header;
        private final Map<TableColumn, PropertyChangeListener> columnListeners = new IdentityHashMap<>();
        private final Set<TableColumn> updatingColumns = Collections.newSetFromMap(new IdentityHashMap<>());
        private TableColumnModel attachedModel;
        private boolean syncing;
        private boolean disabled;
        private boolean updatingUi;
        private boolean uiWrapDisabled;

        HeaderAdapterState(JTableHeader header) {
            this.header = header;
        }

        void attach() {
            header.addPropertyChangeListener("UI", this);
            header.addPropertyChangeListener("columnModel", this);
            header.addPropertyChangeListener("table", this);
            header.addPropertyChangeListener("ancestor", this);
            header.addPropertyChangeListener("font", this);
            header.addPropertyChangeListener("componentPopupMenu", this);
            header.addHierarchyListener(this);
        }

        void sync() {
            if (syncing || disabled) {
                return;
            }
            syncing = true;
            try {
                wrapDefaultRenderer();
                attachColumnModel(header.getColumnModel());
                syncColumns();
                wrapHeaderUi();
            } catch (Throwable failure) {
                disabled = true;
                AgentLogger.warn("header updates disabled", failure);
            } finally {
                syncing = false;
            }
        }

        void syncRenderers() {
            if (syncing || disabled) {
                return;
            }
            TableCellRenderer currentDefault = header.getDefaultRenderer();
            TableColumnModel currentModel = header.getColumnModel();
            boolean needsSync = (currentDefault != null && !(currentDefault instanceof TranslatingHeaderRenderer))
                || currentModel != attachedModel;
            if (!needsSync && currentModel != null) {
                int count = currentModel.getColumnCount();
                for (int index = 0; index < count; index++) {
                    TableColumn column = currentModel.getColumn(index);
                    if (column != null) {
                        TableCellRenderer currentColumn = column.getHeaderRenderer();
                        if (currentColumn != null && !(currentColumn instanceof TranslatingHeaderRenderer)) {
                            needsSync = true;
                            break;
                        }
                    }
                }
            }
            if (needsSync) {
                sync();
            }
        }

        @Override
        public void propertyChange(PropertyChangeEvent event) {
            if (syncing || disabled) {
                return;
            }
            String property = event.getPropertyName();
            if ("UI".equals(property)) {
                if (!(event.getNewValue() instanceof SyncingTableHeaderUI)) {
                    updateWrappedDelegateUis();
                    sync();
                }
            } else if ("columnModel".equals(property)
                    || "table".equals(property)
                    || "ancestor".equals(property)
                    || "font".equals(property)
                    || "componentPopupMenu".equals(property)) {
                sync();
            }
        }

        @Override
        public void hierarchyChanged(HierarchyEvent event) {
            if ((event.getChangeFlags() & (HierarchyEvent.SHOWING_CHANGED | HierarchyEvent.PARENT_CHANGED)) != 0) {
                sync();
            }
        }

        @Override
        public void columnAdded(TableColumnModelEvent event) {
            sync();
        }

        @Override
        public void columnRemoved(TableColumnModelEvent event) {
            sync();
        }

        @Override
        public void columnMoved(TableColumnModelEvent event) {
        }

        @Override
        public void columnMarginChanged(ChangeEvent event) {
        }

        @Override
        public void columnSelectionChanged(ListSelectionEvent event) {
        }

        private void wrapDefaultRenderer() {
            TableCellRenderer current = header.getDefaultRenderer();
            if (current != null && !(current instanceof TranslatingHeaderRenderer)) {
                header.setDefaultRenderer(wrap(current, header));
            }
        }

        private void wrapHeaderUi() {
            if (uiWrapDisabled) {
                return;
            }
            TableHeaderUI current = header.getUI();
            if (current == null || current.getClass() != BasicTableHeaderUI.class) {
                return;
            }
            try {
                header.setUI(new SyncingTableHeaderUI(this));
            } catch (Throwable failure) {
                uiWrapDisabled = true;
                AgentLogger.warn("table header UI wrapper disabled", failure);
            }
        }

        private void attachColumnModel(TableColumnModel currentModel) {
            if (attachedModel == currentModel) {
                return;
            }
            if (attachedModel != null) {
                attachedModel.removeColumnModelListener(this);
            }
            detachAllColumns();
            attachedModel = currentModel;
            if (attachedModel != null) {
                attachedModel.addColumnModelListener(this);
            }
        }

        private void syncColumns() {
            if (attachedModel == null) {
                detachAllColumns();
                return;
            }

            Set<TableColumn> active = Collections.newSetFromMap(new IdentityHashMap<>());
            int count = attachedModel.getColumnCount();
            for (int index = 0; index < count; index++) {
                TableColumn column = attachedModel.getColumn(index);
                if (column == null) {
                    continue;
                }
                active.add(column);
                attachColumn(column);
                wrapColumnRenderer(column);
            }

            if (columnListeners.size() > active.size()) {
                var stale = new ArrayList<TableColumn>();
                for (TableColumn tracked : columnListeners.keySet()) {
                    if (!active.contains(tracked)) {
                        stale.add(tracked);
                    }
                }
                for (TableColumn removed : stale) {
                    PropertyChangeListener listener = columnListeners.remove(removed);
                    if (listener != null) {
                        removed.removePropertyChangeListener(listener);
                    }
                }
            }
        }

        private void attachColumn(TableColumn column) {
            if (columnListeners.containsKey(column)) {
                return;
            }
            PropertyChangeListener listener = event -> {
                if (!disabled && "headerRenderer".equals(event.getPropertyName())) {
                    wrapColumnRenderer(column);
                }
            };
            columnListeners.put(column, listener);
            column.addPropertyChangeListener(listener);
        }

        private void detachAllColumns() {
            for (var entry : columnListeners.entrySet()) {
                entry.getKey().removePropertyChangeListener(entry.getValue());
            }
            columnListeners.clear();
        }

        private void wrapColumnRenderer(TableColumn column) {
            if (!updatingColumns.add(column)) {
                return;
            }
            try {
                TableCellRenderer current = column.getHeaderRenderer();
                if (current != null && !(current instanceof TranslatingHeaderRenderer)) {
                    column.setHeaderRenderer(wrap(current, header));
                }
            } catch (Throwable failure) {
                disabled = true;
                AgentLogger.warn("column renderer updates disabled", failure);
            } finally {
                updatingColumns.remove(column);
            }
        }

        private void updateWrappedDelegateUis() {
            if (updatingUi || disabled) {
                return;
            }
            updatingUi = true;
            try {
                Set<Component> updated = Collections.newSetFromMap(new IdentityHashMap<>());
                updateDelegateUi(header.getDefaultRenderer(), updated);
                if (attachedModel != null) {
                    for (int index = 0; index < attachedModel.getColumnCount(); index++) {
                        TableColumn column = attachedModel.getColumn(index);
                        if (column != null) {
                            updateDelegateUi(column.getHeaderRenderer(), updated);
                        }
                    }
                }
            } catch (Throwable failure) {
                disabled = true;
                AgentLogger.warn("header theme updates disabled", failure);
            } finally {
                updatingUi = false;
            }
        }

        private static void updateDelegateUi(TableCellRenderer renderer, Set<Component> updated) {
            if (renderer instanceof TranslatingHeaderRenderer wrapped
                    && wrapped.delegate instanceof Component delegateComponent
                    && updated.add(delegateComponent)) {
                try {
                    SwingUtilities.updateComponentTreeUI(delegateComponent);
                } catch (Throwable failure) {
                    AgentLogger.warn("table header delegate UI update failed", failure);
                }
            }
        }
    }

    // JTableHeader.setDefaultRenderer does not fire a PropertyChangeEvent. Re-sync right before measure/paint.
    // Swing emits no property event when the default renderer changes. Rebind before layout
    // and paint on the stock UI only. Third-party header UIs retain their type and listeners.
    private static final class SyncingTableHeaderUI extends BasicTableHeaderUI {
        private final HeaderAdapterState state;

        SyncingTableHeaderUI(HeaderAdapterState state) {
            this.state = state;
        }

        @Override
        public void paint(Graphics g, JComponent c) {
            state.syncRenderers();
            super.paint(g, c);
        }

        @Override
        public Dimension getPreferredSize(JComponent c) {
            state.syncRenderers();
            return super.getPreferredSize(c);
        }
    }

    private static class TranslatingHeaderRenderer implements TableCellRenderer {
        private final TableCellRenderer delegate;
        private final WeakReference<JTableHeader> headerRef;
        private final RendererText text = new RendererText();

        TranslatingHeaderRenderer(TableCellRenderer delegate, JTableHeader header) {
            this.delegate = Objects.requireNonNull(delegate, "delegate");
            this.headerRef = new WeakReference<>(header);
        }

        @Override
        public Component getTableCellRendererComponent(
                JTable table, Object value, boolean selected, boolean focus, int row, int column) {
            text.restore();
            var rendered = delegate.getTableCellRendererComponent(table, value, selected, focus, row, column);
            return text.apply(rendered, table == null ? headerRef.get() : table, ROLE);
        }
    }

    private static final class UIResourceHeaderRenderer extends TranslatingHeaderRenderer implements UIResource {
        UIResourceHeaderRenderer(TableCellRenderer delegate, JTableHeader header) {
            super(delegate, header);
        }
    }
}
