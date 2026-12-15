package com.codex.cubemx.zh.compat;

import com.codex.cubemx.zh.AgentLogger;
import java.awt.Graphics;
import java.awt.Rectangle;
import java.lang.reflect.Modifier;
import java.util.HashMap;
import java.util.Map;
import javax.swing.AbstractButton;
import javax.swing.JComponent;
import javax.swing.UIManager;
import javax.swing.plaf.ComponentUI;
import javax.swing.plaf.basic.BasicButtonUI;
import javax.swing.plaf.metal.MetalLookAndFeel;

public final class CubeMxCapabilities {
    private static final String ST_LOOK_AND_FEEL = "com.st.microxplorer.customgui.STLookAndFeel";
    private static final String ST_BUTTON = "com.st.microxplorer.stobjectsui.STButtonUI";
    private static final String UI_PACKAGE = "com.codex.cubemx.zh.ui.Chinese";
    private static final String[] KEYS = {
        "LabelUI", "ButtonUI", "ToggleButtonUI", "CheckBoxUI", "RadioButtonUI",
        "MenuUI", "MenuItemUI", "CheckBoxMenuItemUI", "RadioButtonMenuItemUI"
    };

    private CubeMxCapabilities() {
    }

    // Only change the active L&F table. Developer defaults and unrelated custom UIs win.
    public static Map<String, String> bindDefaults() {
        var lookAndFeel = UIManager.getLookAndFeel();
        var defaults = UIManager.getLookAndFeelDefaults();
        boolean st = ST_LOOK_AND_FEEL.equals(lookAndFeel.getClass().getName())
            && lookAndFeel instanceof MetalLookAndFeel;
        if (!st && lookAndFeel.getClass() != MetalLookAndFeel.class) {
            AgentLogger.warn("unknown look and feel; using standard delegates only", null);
        }

        var originals = new HashMap<String, String>();
        for (String key : KEYS) {
            try {
                String original = defaults.getString(key);
                if (original == null || original.startsWith(UI_PACKAGE)) {
                    continue;
                }
                String adapter;
                if (st && ST_BUTTON.equals(original)) {
                    checkSTButton();
                    adapter = UI_PACKAGE + "STButtonUI";
                } else if (st && ("CheckBoxUI".equals(key) || "RadioButtonUI".equals(key))
                        && original.equals("com.st.microxplorer.stobjectsui.ST" + key)) {
                    Class.forName(original).asSubclass(javax.swing.plaf.basic.BasicRadioButtonUI.class)
                        .getConstructor();
                    adapter = UI_PACKAGE + "ST" + key;
                } else if (original.equals("javax.swing.plaf.metal.Metal" + key)
                        || original.equals("javax.swing.plaf.basic.Basic" + key)) {
                    adapter = UI_PACKAGE + key;
                } else {
                    continue;
                }
                // Resolve before registration: a missing optional class must never break getUI().
                var type = Class.forName(adapter).asSubclass(ComponentUI.class);
                var factory = type.getMethod("createUI", JComponent.class);
                if (factory.getDeclaringClass() != type || !Modifier.isStatic(factory.getModifiers())
                        || !ComponentUI.class.isAssignableFrom(factory.getReturnType())) {
                    throw new NoSuchMethodException("createUI");
                }
                defaults.put(adapter, type);
                defaults.put(key, adapter);
                originals.put(key, original);
            } catch (Throwable failure) {
                AgentLogger.warn("delegate unavailable: " + key, failure);
            }
        }
        return Map.copyOf(originals);
    }

    private static void checkSTButton() throws ReflectiveOperationException {
        var type = Class.forName(ST_BUTTON).asSubclass(BasicButtonUI.class);
        type.getConstructor();
        for (Class<?> component : new Class<?>[] { AbstractButton.class, JComponent.class }) {
            var paint = type.getDeclaredMethod("paintText",
                Graphics.class, component, Rectangle.class, String.class);
            int flags = paint.getModifiers();
            if (paint.getReturnType() != void.class || Modifier.isFinal(flags) || Modifier.isStatic(flags)
                    || !(Modifier.isProtected(flags) || Modifier.isPublic(flags))) {
                throw new NoSuchMethodException("paintText");
            }
        }
    }
}
