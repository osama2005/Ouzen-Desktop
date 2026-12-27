package com.ouzen.ui;

import java.util.Collections;
import java.util.List;
import java.util.Map;
import java.util.function.Function;

/**
 * JNI bridge bound by Rust (`crates/ouzen-app/src/jni_host.rs`) via RegisterNatives.
 * Supports an in-memory test handler so Java unit/render tests run without a native DLL.
 */
public final class NativeBridge {
    private static volatile Function<String, String> testInvokeHandler;
    private static volatile java.util.function.Supplier<String> testPollHandler;

    private NativeBridge() {}

    public static native String invoke(String requestJson);

    public static native String pollEvents();

    public static void setTestHandlers(
            Function<String, String> invokeHandler,
            java.util.function.Supplier<String> pollHandler) {
        testInvokeHandler = invokeHandler;
        testPollHandler = pollHandler;
    }

    public static Map<String, Object> call(String type) {
        return call(MiniJson.obj("type", type));
    }

    public static Map<String, Object> call(Map<String, Object> request) {
        String rawReq = MiniJson.stringify(request);
        String rawRes = testInvokeHandler != null ? testInvokeHandler.apply(rawReq) : invoke(rawReq);
        if (rawRes == null || rawRes.isEmpty()) {
            return MiniJson.obj("ok", false, "error", "Empty response from host");
        }
        try {
            return MiniJson.parseObject(rawRes);
        } catch (Exception e) {
            return MiniJson.obj("ok", false, "error", e.getMessage());
        }
    }

    public static List<Object> drainEvents() {
        String raw = testPollHandler != null ? testPollHandler.get() : pollEvents();
        if (raw == null || raw.isEmpty() || "[]".equals(raw)) {
            return Collections.emptyList();
        }
        try {
            return MiniJson.parseArray(raw);
        } catch (Exception e) {
            return Collections.emptyList();
        }
    }
}
