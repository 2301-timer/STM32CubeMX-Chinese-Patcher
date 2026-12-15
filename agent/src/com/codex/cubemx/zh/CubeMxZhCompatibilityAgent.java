package com.codex.cubemx.zh;

import java.lang.instrument.Instrumentation;

public final class CubeMxZhCompatibilityAgent {
    private CubeMxZhCompatibilityAgent() {
    }

    public static void premain(String agentArgs, Instrumentation instrumentation) {
        CubeMxZhAgent.premain(agentArgs, instrumentation);
    }
}
