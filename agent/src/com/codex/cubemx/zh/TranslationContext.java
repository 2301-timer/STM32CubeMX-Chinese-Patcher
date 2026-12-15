package com.codex.cubemx.zh;

import java.awt.Component;
import java.awt.TextComponent;
import java.awt.Window;
import java.util.ArrayList;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Locale;
import javax.swing.AbstractButton;
import javax.swing.CellEditor;
import javax.swing.CellRendererPane;
import javax.swing.JComponent;
import javax.swing.JDialog;
import javax.swing.JFrame;
import javax.swing.JLabel;
import javax.swing.JList;
import javax.swing.JMenuItem;
import javax.swing.JPopupMenu;
import javax.swing.JTabbedPane;
import javax.swing.JTable;
import javax.swing.JTree;
import javax.swing.ListCellRenderer;
import javax.swing.table.JTableHeader;
import javax.swing.table.TableCellRenderer;
import javax.swing.text.JTextComponent;
import javax.swing.tree.TreeCellRenderer;

public final class TranslationContext {
    public static final String ROLE_LABEL = "label";
    public static final String ROLE_BUTTON = "button";
    public static final String ROLE_MENU = "menu";
    public static final String ROLE_TAB = "tab";
    public static final String ROLE_TABLE_HEADER = "table-header";
    public static final String ROLE_LIST_ITEM = "list-item";
    public static final String ROLE_BORDER = "border";
    public static final String ROLE_WINDOW = "window";

    public static final String SKIP_TRANSLATION_PROPERTY = "com.codex.cubemx.zh.skipTranslation";
    public static final String SCOPE_PROPERTY = "com.codex.cubemx.zh.scope";

    private static final String PACKAGE_MANAGER_DIALOG =
        "com.st.microxplorer.plugins.updater.gui.NewLibManagerDialog";
    private static final String CLOCK_SCALE_LABEL_CLASS =
        "com.st.microxplorer.plugins.clock.gui.labelForScale";
    private static final String PINOUT_ENGINE_PREFIX =
        "com.st.microxplorer.plugins.pinoutconfig.engine.";
    private static final int MAX_ANCESTOR_DEPTH = 64;

    private static final TranslationContext UNKNOWN =
        new TranslationContext("", List.of(), false);

    private final String role;
    private final List<String> scopes;
    private final boolean protectedComponent;
    private final boolean clockCaption;

    private TranslationContext(String role, List<String> scopes, boolean protectedComponent) {
        this(role, scopes, protectedComponent, false);
    }

    private TranslationContext(String role, List<String> scopes, boolean protectedComponent, boolean clockCaption) {
        this.role = role;
        this.scopes = scopes;
        this.protectedComponent = protectedComponent;
        this.clockCaption = clockCaption;
    }

    public static TranslationContext unknown() {
        return UNKNOWN;
    }

    public static TranslationContext of(Component component, String role) {
        var normalizedRole = normalizeToken(role);
        if (component == null) {
            if (normalizedRole.isEmpty()) {
                return UNKNOWN;
            }
            return new TranslationContext(normalizedRole, List.of(normalizedRole), false);
        }

        if (normalizedRole.isEmpty()) {
            normalizedRole = inferRole(component);
        }

        var isProtected = isProtectedComponent(component, normalizedRole);
        if (isProtected) {
            return new TranslationContext(normalizedRole, List.of(), true);
        }

        if (CLOCK_SCALE_LABEL_CLASS.equals(component.getClass().getName())) {
            return new TranslationContext(normalizedRole, List.of("clock-config"), false, true);
        }
        var discoveredScopes = discoverScopes(component, normalizedRole);
        return new TranslationContext(normalizedRole, discoveredScopes, false);
    }

    public String role() {
        return role;
    }

    public List<String> scopes() {
        return scopes;
    }

    public boolean isProtected() {
        return protectedComponent;
    }

    boolean isClockCaption() {
        return clockCaption;
    }

    public boolean isUnknown() {
        return !protectedComponent && role.isEmpty() && scopes.isEmpty();
    }

    private static boolean isProtectedComponent(Component component, String role) {
        var allowTableHeader = ROLE_TABLE_HEADER.equals(role);
        var allowListItem = ROLE_LIST_ITEM.equals(role);

        if (ROLE_WINDOW.equals(role)
            && PACKAGE_MANAGER_DIALOG.equals(component.getClass().getName())) {
            return true;
        }

        if (isSelfProtected(component, allowTableHeader, allowListItem)) {
            return true;
        }

        var current = component.getParent();
        for (var depth = 0; depth < MAX_ANCESTOR_DEPTH && current != null; depth++) {
            if (current instanceof JPopupMenu) {
                // Popup menus inherit area scope via invoker, never data-cell protection.
                break;
            }
            if (isAlwaysProtected(current)
                || current instanceof CellEditor
                || current instanceof TreeCellRenderer
                || current instanceof JTree) {
                return true;
            }
            if (!allowTableHeader
                && (current instanceof JTable || current instanceof TableCellRenderer)) {
                return true;
            }
            if (!allowListItem
                && (current instanceof ListCellRenderer<?> || current instanceof JList<?>)) {
                return true;
            }
            if (current instanceof CellRendererPane pane) {
                if (!allowTableHeader && !allowListItem) {
                    return true;
                }
                if (pane.getParent() instanceof JTable) {
                    return true;
                }
            }
            if (current instanceof Window) {
                break;
            }
            current = current.getParent();
        }
        return false;
    }

    private static boolean isSelfProtected(
        Component component,
        boolean allowTableHeader,
        boolean allowListItem) {
        if (isAlwaysProtected(component)
            || component instanceof CellEditor
            || component instanceof TreeCellRenderer
            || component instanceof JTree) {
            return true;
        }
        if (!allowTableHeader
            && (component instanceof JTable || component instanceof TableCellRenderer)) {
            return true;
        }
        if (!allowListItem
            && (component instanceof ListCellRenderer<?> || component instanceof JList<?>)) {
            return true;
        }
        return false;
    }

    private static boolean isAlwaysProtected(Component component) {
        if (component instanceof JTextComponent || component instanceof TextComponent) {
            return true;
        }
        if (component instanceof JComponent swingComponent
            && Boolean.TRUE.equals(swingComponent.getClientProperty(SKIP_TRANSLATION_PROPERTY))) {
            return true;
        }
        var className = component.getClass().getName();
        return className.startsWith("javafx.")
            || className.startsWith(PINOUT_ENGINE_PREFIX);
    }

    private static List<String> discoverScopes(Component component, String role) {
        var areaScopes = new LinkedHashSet<String>();
        var current = component;
        var hasExplicitOrClassArea = false;
        Window topWindow = null;

        for (var depth = 0; depth < MAX_ANCESTOR_DEPTH && current != null; depth++) {
            if (current instanceof JComponent swingComponent) {
                var property = swingComponent.getClientProperty(SCOPE_PROPERTY);
                if (property instanceof String rawScope) {
                    var scope = normalizeToken(rawScope);
                    if (!scope.isEmpty() && !TranslationDictionary.GLOBAL_SCOPE.equals(scope)) {
                        areaScopes.add(scope);
                        hasExplicitOrClassArea = true;
                    }
                }
            }

            var classScope = inferAreaScopeFromClassName(current.getClass().getName());
            if (classScope != null) {
                areaScopes.add(classScope);
                hasExplicitOrClassArea = true;
            }

            if (current instanceof Window window && topWindow == null) {
                topWindow = window;
            }

            if (current instanceof JPopupMenu popup) {
                current = popup.getInvoker();
            } else if (current instanceof JTableHeader header
                && header.getParent() == null
                && header.getTable() != null) {
                current = header.getTable();
            } else {
                current = current.getParent();
            }
        }

        if (!hasExplicitOrClassArea && topWindow != null) {
            var windowScope = inferAreaScopeFromWindowTitle(topWindow);
            if (windowScope != null) {
                areaScopes.add(windowScope);
            }
        }

        var ordered = new ArrayList<String>(areaScopes.size() + 2);
        ordered.addAll(areaScopes);
        if (!ROLE_TAB.equals(role) && isInsideTabComponent(component)) {
            if (!ordered.contains(ROLE_TAB)) {
                ordered.add(ROLE_TAB);
            }
        }
        if (!role.isEmpty()
            && !TranslationDictionary.GLOBAL_SCOPE.equals(role)
            && !ordered.contains(role)) {
            ordered.add(role);
        }
        return ordered.isEmpty() ? List.of() : List.copyOf(ordered);
    }

    private static boolean isInsideTabComponent(Component component) {
        var child = component;
        for (var depth = 0; depth < 4 && child != null; depth++) {
            var parent = child.getParent();
            if (parent instanceof JTabbedPane tabs) {
                // BasicTabbedPaneUI inserts its own TabContainer between headers and the pane.
                for (var candidate = component; candidate != tabs; candidate = candidate.getParent()) {
                    if (tabs.indexOfTabComponent(candidate) >= 0) {
                        return true;
                    }
                }
                return false;
            }
            child = parent;
        }
        return false;
    }

    private static String inferRole(Component component) {
        if (component instanceof JMenuItem) {
            return ROLE_MENU;
        }
        if (component instanceof AbstractButton) {
            return ROLE_BUTTON;
        }
        if (component instanceof JTableHeader) {
            return ROLE_TABLE_HEADER;
        }
        if (component instanceof JTabbedPane) {
            return ROLE_TAB;
        }
        if (component instanceof JLabel) {
            return ROLE_LABEL;
        }
        if (component instanceof Window) {
            return ROLE_WINDOW;
        }
        return "";
    }

    private static String inferAreaScopeFromClassName(String className) {
        if (className.startsWith("com.st.microxplorer.maingui.Home")) {
            return "home";
        }
        if (className.startsWith("com.st.microxplorer.mcufinder.gui.mcuselector.")) {
            return "mcu-selector";
        }
        if (className.startsWith("com.st.microxplorer.mcufinder.gui.boardselector.")) {
            return "board-selector";
        }
        if (className.startsWith("com.st.microxplorer.mcufinder.gui.exampleselector.")) {
            return "example-selector";
        }
        if (className.startsWith("com.st.microxplorer.mcufinder.crossselector.")) {
            return "cross-selector";
        }
        if (className.startsWith("com.st.microxplorer.plugins.updater.")) {
            return "package-manager";
        }
        if (className.startsWith("com.st.microxplorer.plugins.projectmanager.")) {
            return "project-manager";
        }
        if (className.startsWith("com.st.microxplorer.plugins.pinoutconfig.")
            || className.startsWith("com.st.microxplorer.plugins.pinoutandconfiguration.")
            || className.startsWith("com.st.microxplorer.plugins.ipmanager.")) {
            return "pinout-config";
        }
        if (className.startsWith("com.st.microxplorer.plugins.clock.")) {
            return "clock-config";
        }
        return null;
    }

    private static String inferAreaScopeFromWindowTitle(Window window) {
        String title = null;
        // A custom getTitle() may wait on a background updater. Only consult plain Swing windows.
        if (window.getClass() == JFrame.class) {
            title = ((JFrame) window).getTitle();
        } else if (window.getClass() == JDialog.class) {
            title = ((JDialog) window).getTitle();
        }
        if (title == null || title.isBlank()) {
            return null;
        }
        var lower = title.toLowerCase(Locale.ROOT);
        if (lower.contains("mcu/mpu selector") || lower.contains("mcu selector") || lower.contains("mcu/mpu 选择器")) {
            return "mcu-selector";
        }
        if (lower.contains("board selector") || lower.contains("开发板选择器")) {
            return "board-selector";
        }
        if (lower.contains("example selector") || lower.contains("示例选择器")) {
            return "example-selector";
        }
        if (lower.contains("cross selector") || lower.contains("交叉选择器")) {
            return "cross-selector";
        }
        if (lower.contains("embedded software packages")
            || lower.contains("packages manager")
            || lower.contains("connection & updates")
            || lower.contains("check update manager")) {
            return "package-manager";
        }
        if (lower.contains("project manager") || lower.contains("project settings")) {
            return "project-manager";
        }
        if (lower.contains("pinout")) {
            return "pinout-config";
        }
        if (lower.contains("clock configuration")) {
            return "clock-config";
        }
        return null;
    }

    private static String normalizeToken(String value) {
        if (value == null) {
            return "";
        }
        return value.trim().toLowerCase(Locale.ROOT);
    }
}
