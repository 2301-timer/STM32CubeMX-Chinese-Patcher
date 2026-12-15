package com.codex.cubemx.zh;

import java.awt.EventQueue;
import java.lang.instrument.Instrumentation;
import java.net.URISyntaxException;
import java.nio.file.Path;

public final class CubeMxZhAgent {
    private CubeMxZhAgent() {
    }

    public static void premain(String agentArgs, Instrumentation instrumentation) {
        try {
            var dictionary = TranslationDictionary.load(resolveDictionaryPath(agentArgs));
            AgentLogger.info("agent starting; dictionary entries=" + dictionary.size());
            var engine = new TranslationEngine(dictionary);
            EventQueue.invokeLater(() -> {
                try {
                    UiInstaller.install(engine);
                    AgentLogger.info("agent installed on AWT event dispatch thread");
                } catch (Throwable failure) {
                    AgentLogger.warn("UI installation failed", failure);
                }
            });
        } catch (Throwable failure) {
            AgentLogger.warn("agent startup failed", failure);
        }
    }

    static Path resolveDictionaryPath(String agentArgs) throws URISyntaxException {
        if (agentArgs != null && !agentArgs.isBlank()) {
            return Path.of(agentArgs).toAbsolutePath().normalize();
        }
        var jar = CubeMxZhAgent.class.getProtectionDomain().getCodeSource().getLocation();
        return Path.of(jar.toURI()).resolveSibling("translations.tsv").toAbsolutePath().normalize();
    }
}
