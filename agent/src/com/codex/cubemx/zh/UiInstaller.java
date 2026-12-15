package com.codex.cubemx.zh;

import com.codex.cubemx.zh.compat.CubeMxCapabilities;
import com.codex.cubemx.zh.renderer.HeaderRendererAdapter;
import com.codex.cubemx.zh.renderer.ListRendererAdapter;
import com.codex.cubemx.zh.ui.BorderAdapter;
import com.codex.cubemx.zh.ui.GenerationMessageUI;
import com.codex.cubemx.zh.ui.SelectorAdapter;
import com.codex.cubemx.zh.ui.TabHeaderAdapter;
import java.awt.AWTEvent;
import java.awt.Component;
import java.awt.Container;
import java.awt.EventQueue;
import java.awt.Toolkit;
import java.awt.Window;
import java.awt.event.ContainerEvent;
import java.awt.event.WindowEvent;
import java.util.Collections;
import java.util.IdentityHashMap;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;
import javax.swing.CellRendererPane;
import javax.swing.JCheckBox;
import javax.swing.JComponent;
import javax.swing.JDialog;
import javax.swing.JFrame;
import javax.swing.JMenu;
import javax.swing.UIManager;
import javax.swing.text.JTextComponent;

public final class UiInstaller {
    private static final String PROJECT_CHECKBOX =
        "com.st.microxplorer.plugins.projectmanager.gui.WhiteTextCheckBox";
    private static final Object PROJECT_CHECKBOX_BOUND = new Object();
    private static final Set<String> DISABLED = ConcurrentHashMap.newKeySet();
    private static volatile TranslationEngine engine;
    private static volatile Map<String, String> originalUis = Map.of();
    private final Set<Component> pending = Collections.newSetFromMap(new IdentityHashMap<>());
    private boolean scheduled;

    private UiInstaller() {
    }

    static void install(TranslationEngine translations) {
        if (!EventQueue.isDispatchThread()) {
            throw new IllegalStateException("UI installation requires the EDT");
        }
        if (engine != null) {
            return;
        }
        engine = translations;
        var installer = new UiInstaller();
        bindDefaults();
        UIManager.addPropertyChangeListener(event -> {
            if ("lookAndFeel".equals(event.getPropertyName())) {
                // The host can call updateComponentTreeUI immediately after setLookAndFeel.
                bindDefaults();
            }
        });
        Toolkit.getDefaultToolkit().addAWTEventListener(installer::onEvent,
            AWTEvent.WINDOW_EVENT_MASK | AWTEvent.CONTAINER_EVENT_MASK);
        for (var window : Window.getWindows()) {
            if (window.isDisplayable()) {
                installer.enqueue(window);
            }
        }
    }

    private static void bindDefaults() {
        try {
            originalUis = CubeMxCapabilities.bindDefaults();
        } catch (Throwable failure) {
            originalUis = Map.of();
            AgentLogger.warn("look and feel binding failed", failure);
        }
    }

    public static String translate(Component component, String role, String text) {
        var current = engine;
        if (role == null) {
            role = "";
        }
        if (current == null || text == null || text.isBlank() || DISABLED.contains(role)) {
            return text;
        }
        try {
            return current.translate(TranslationContext.of(component, role), text);
        } catch (Throwable failure) {
            DISABLED.add(role);
            AgentLogger.warn("translation disabled: " + role, failure);
            return text;
        }
    }

    private void onEvent(AWTEvent event) {
        try {
            if (event.getID() == ContainerEvent.COMPONENT_ADDED
                    && event instanceof ContainerEvent added
                    && !(added.getContainer() instanceof CellRendererPane)) {
                enqueue(added.getChild());
            } else if (event instanceof WindowEvent window) {
                if (event.getID() == WindowEvent.WINDOW_OPENED) {
                    enqueue(window.getWindow());
                } else if (event.getID() == WindowEvent.WINDOW_CLOSED) {
                    pending.removeIf(child -> child == window.getWindow()
                        || window.getWindow().isAncestorOf(child));
                }
            }
        } catch (Throwable failure) {
            AgentLogger.warn("component event failed", failure);
        }
    }

    private void enqueue(Component child) {
        if (!EventQueue.isDispatchThread()) {
            EventQueue.invokeLater(() -> enqueue(child));
            return;
        }
        pending.add(child);
        if (!scheduled) {
            scheduled = true;
            EventQueue.invokeLater(this::flush);
        }
    }

    private void flush() {
        scheduled = false;
        try {
            var batch = pending.toArray(Component[]::new);
            pending.clear();
            Set<Component> visited = Collections.newSetFromMap(new IdentityHashMap<>());
            for (Component child : batch) {
                if (child.getParent() != null || child instanceof Window) {
                    visit(child, visited);
                }
            }
        } catch (Throwable failure) {
            AgentLogger.warn("component batch failed", failure);
        }
    }

    static void installTree(Component root) {
        visit(root, Collections.newSetFromMap(new IdentityHashMap<>()));
    }

    private static void visit(Component child, Set<Component> visited) {
        if (child instanceof CellRendererPane || !visited.add(child)) {
            return;
        }
        try {
            if (child instanceof JTextComponent text) {
                adapt("selector-count", SelectorAdapter::installCount, text);
                adapt("generation-message", GenerationMessageUI::install, text);
                return;
            }
            if (child instanceof Window window) {
                localizeTitle(window);
            } else if (child instanceof JComponent component) {
                var ui = component.getUI();
                if (ui != null && ui.getClass().getName().equals(originalUis.get(component.getUIClassID()))) {
                    component.updateUI();
                }
                if (component instanceof JCheckBox && PROJECT_CHECKBOX.equals(component.getClass().getName())) {
                    adapt("project-checkbox", UiInstaller::bindProjectCheckbox, component);
                }
                adapt("header", HeaderRendererAdapter::install, component);
                adapt("list", ListRendererAdapter::install, component);
                adapt("tabs", TabHeaderAdapter::install, component);
                adapt("border", BorderAdapter::install, component);
                if ("swingx/TaskPaneUI".equals(component.getUIClassID())) {
                    adapt("selector-pane", SelectorAdapter::installPane, component);
                }
            }
            if (child instanceof JMenu menu) {
                for (var item : menu.getMenuComponents()) {
                    visit(item, visited);
                }
            }
            if (child instanceof Container container) {
                for (var item : container.getComponents()) {
                    visit(item, visited);
                }
            }
        } catch (Throwable failure) {
            AgentLogger.warn("component initialization failed", failure);
        }
    }

    private static void adapt(String name, java.util.function.Consumer<JComponent> adapter, JComponent target) {
        if (!DISABLED.contains(name)) {
            try {
                adapter.accept(target);
            } catch (Throwable failure) {
                DISABLED.add(name);
                AgentLogger.warn("adapter disabled: " + name, failure);
            }
        }
    }

    private static void bindProjectCheckbox(JComponent component) {
        var box = (JCheckBox) component;
        if (box.getClientProperty(PROJECT_CHECKBOX_BOUND) == null) {
            box.putClientProperty(PROJECT_CHECKBOX_BOUND, Boolean.TRUE);
            box.addPropertyChangeListener("UI", event -> {
                if (event.getNewValue() != null && (PROJECT_CHECKBOX + "$1").equals(event.getNewValue().getClass().getName())) {
                    EventQueue.invokeLater(() -> adapt("project-checkbox", UiInstaller::bindProjectCheckbox, box));
                }
            });
        }
        // The project plugin overrides updateUI after the L&F is installed. Its getForeground()
        // already supplies white for dark themes, so the regular ST delegate retains that colour.
        var ui = box.getUI();
        if (ui != null && (PROJECT_CHECKBOX + "$1").equals(ui.getClass().getName())
                && ui.getClass().getSuperclass().getName().equals(originalUis.get("CheckBoxUI"))
                && UIManager.getUI(box) instanceof javax.swing.plaf.ButtonUI replacement
                && ui.getClass().getSuperclass().isInstance(replacement)) {
            box.setUI(replacement);
        }
    }

    private static void localizeTitle(Window window) {
        // Never even read the title of an unknown dialog: the updater holds its monitor while checking.
        String type = window.getClass().getName();
        if (window.getClass() == JFrame.class) {
            var frame = (JFrame) window;
            String source = frame.getTitle();
            String title = translate(frame, "window", source);
            if (!java.util.Objects.equals(title, source)) {
                frame.setTitle(title);
            }
        } else if (window instanceof JDialog dialog && (window.getClass() == JDialog.class
                || type.equals("com.st.microxplorer.mcufinder.gui.selector.MultiSelectorDialog"))) {
            String source = dialog.getTitle();
            String title = translate(dialog, "window", source);
            if (!java.util.Objects.equals(title, source)) {
                dialog.setTitle(title);
            }
        }
    }
}
