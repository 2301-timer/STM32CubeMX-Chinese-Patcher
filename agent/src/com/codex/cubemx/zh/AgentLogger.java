package com.codex.cubemx.zh;

import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardOpenOption;
import java.time.Instant;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;

public final class AgentLogger {
    private static final Set<String> REPORTED = ConcurrentHashMap.newKeySet();

    private AgentLogger() {
    }

    // Report each failure once. Never log translated content, arguments or user paths.
    public static void warn(String message, Throwable failure) {
        String reason = failure == null ? message : message + " (" + failure.getClass().getName() + ")";
        if (REPORTED.add(reason)) {
            info("WARN " + reason);
        }
    }

    static synchronized void info(String message) {
        try {
            var directory = Path.of(System.getProperty("user.home"), ".stm32cubemx");
            Files.createDirectories(directory);
            Files.writeString(directory.resolve("zh-agent.log"),
                Instant.now() + " " + message + System.lineSeparator(),
                StandardOpenOption.CREATE, StandardOpenOption.APPEND);
        } catch (Throwable failure) {
            System.err.println("[STM32CubeMX zh-agent] " + message + " (log unavailable)");
        }
    }
}
