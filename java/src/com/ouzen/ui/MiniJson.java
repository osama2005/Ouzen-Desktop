package com.ouzen.ui;

import java.util.*;

/**
 * Zero-dependency RFC 8259 JSON parser and serializer for JNI IPC and config handling.
 */
public final class MiniJson {
    private MiniJson() {}

    public static Map<String, Object> obj() {
        return new LinkedHashMap<>();
    }

    public static Map<String, Object> obj(Object... kv) {
        Map<String, Object> m = new LinkedHashMap<>();
        for (int i = 0; i + 1 < kv.length; i += 2) {
            m.put(String.valueOf(kv[i]), kv[i + 1]);
        }
        return m;
    }

    public static List<Object> arr(Object... items) {
        List<Object> list = new ArrayList<>(items.length);
        Collections.addAll(list, items);
        return list;
    }

    public static Object parse(String text) {
        if (text == null) {
            throw new IllegalArgumentException("JSON text is null");
        }
        Parser p = new Parser(text);
        p.skipWs();
        Object val = p.parseValue();
        p.skipWs();
        if (p.pos != p.len) {
            throw new IllegalArgumentException("Trailing characters at index " + p.pos);
        }
        return val;
    }

    @SuppressWarnings("unchecked")
    public static Map<String, Object> parseObject(String text) {
        Object v = parse(text);
        if (v instanceof Map<?, ?>) {
            return (Map<String, Object>) v;
        }
        throw new IllegalArgumentException("Expected JSON object");
    }

    @SuppressWarnings("unchecked")
    public static List<Object> parseArray(String text) {
        Object v = parse(text);
        if (v instanceof List<?>) {
            return (List<Object>) v;
        }
        throw new IllegalArgumentException("Expected JSON array");
    }

    public static String stringify(Object value) {
        StringBuilder sb = new StringBuilder(128);
        writeValue(sb, value);
        return sb.toString();
    }

    @SuppressWarnings("unchecked")
    public static Map<String, Object> asObj(Object v) {
        return v instanceof Map<?, ?> ? (Map<String, Object>) v : null;
    }

    @SuppressWarnings("unchecked")
    public static List<Object> asList(Object v) {
        return v instanceof List<?> ? (List<Object>) v : null;
    }

    public static Map<String, Object> getObj(Map<String, Object> m, String key) {
        return m == null ? null : asObj(m.get(key));
    }

    public static List<Object> getList(Map<String, Object> m, String key) {
        return m == null ? null : asList(m.get(key));
    }

    public static String str(Map<String, Object> m, String key, String fallback) {
        if (m == null) return fallback;
        Object v = m.get(key);
        return v == null ? fallback : String.valueOf(v);
    }

    public static boolean bool(Map<String, Object> m, String key, boolean fallback) {
        if (m == null) return fallback;
        Object v = m.get(key);
        if (v instanceof Boolean b) return b;
        return fallback;
    }

    public static int intVal(Map<String, Object> m, String key, int fallback) {
        if (m == null) return fallback;
        Object v = m.get(key);
        if (v instanceof Number n) return (int) Math.round(n.doubleValue());
        return fallback;
    }

    public static long longVal(Map<String, Object> m, String key, long fallback) {
        if (m == null) return fallback;
        Object v = m.get(key);
        if (v instanceof Number n) return Math.round(n.doubleValue());
        return fallback;
    }

    public static double dbl(Map<String, Object> m, String key, double fallback) {
        if (m == null) return fallback;
        Object v = m.get(key);
        if (v instanceof Number n) return n.doubleValue();
        return fallback;
    }

    private static void writeValue(StringBuilder sb, Object v) {
        if (v == null) {
            sb.append("null");
        } else if (v instanceof Boolean b) {
            sb.append(b ? "true" : "false");
        } else if (v instanceof Number n) {
            double d = n.doubleValue();
            if (!Double.isFinite(d)) {
                sb.append("null");
            } else if (v instanceof Integer || v instanceof Long || (d == Math.rint(d) && Math.abs(d) < 1e15)) {
                sb.append((long) Math.rint(d));
            } else {
                sb.append(n);
            }
        } else if (v instanceof String s) {
            writeString(sb, s);
        } else if (v instanceof Map<?, ?> m) {
            sb.append('{');
            boolean first = true;
            for (Map.Entry<?, ?> e : m.entrySet()) {
                if (!first) sb.append(',');
                first = false;
                writeString(sb, String.valueOf(e.getKey()));
                sb.append(':');
                writeValue(sb, e.getValue());
            }
            sb.append('}');
        } else if (v instanceof Collection<?> c) {
            sb.append('[');
            boolean first = true;
            for (Object item : c) {
                if (!first) sb.append(',');
                first = false;
                writeValue(sb, item);
            }
            sb.append(']');
        } else {
            writeString(sb, String.valueOf(v));
        }
    }

    private static void writeString(StringBuilder sb, String s) {
        sb.append('"');
        for (int i = 0; i < s.length(); i++) {
            char c = s.charAt(i);
            switch (c) {
                case '"' -> sb.append("\\\"");
                case '\\' -> sb.append("\\\\");
                case '\b' -> sb.append("\\b");
                case '\f' -> sb.append("\\f");
                case '\n' -> sb.append("\\n");
                case '\r' -> sb.append("\\r");
                case '\t' -> sb.append("\\t");
                default -> {
                    if (c < 0x20) {
                        sb.append(String.format("\\u%04x", (int) c));
                    } else {
                        sb.append(c);
                    }
                }
            }
        }
        sb.append('"');
    }

    private static final class Parser {
        private final String s;
        private final int len;
        private int pos;

        Parser(String s) {
            this.s = s;
            this.len = s.length();
        }

        void skipWs() {
            while (pos < len) {
                char c = s.charAt(pos);
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') {
                    pos++;
                } else {
                    break;
                }
            }
        }

        Object parseValue() {
            if (pos >= len) throw err("Unexpected end of JSON");
            return switch (s.charAt(pos)) {
                case '{' -> parseObj();
                case '[' -> parseArr();
                case '"' -> parseStr();
                case 't' -> expectLiteral("true", Boolean.TRUE);
                case 'f' -> expectLiteral("false", Boolean.FALSE);
                case 'n' -> expectLiteral("null", null);
                default -> parseNum();
            };
        }

        private Object expectLiteral(String lit, Object val) {
            if (s.startsWith(lit, pos)) {
                pos += lit.length();
                return val;
            }
            throw err("Invalid literal");
        }

        private Map<String, Object> parseObj() {
            pos++; // {
            Map<String, Object> m = new LinkedHashMap<>();
            skipWs();
            if (pos < len && s.charAt(pos) == '}') {
                pos++;
                return m;
            }
            while (true) {
                skipWs();
                if (pos >= len || s.charAt(pos) != '"') throw err("Expected object key string");
                String key = parseStr();
                skipWs();
                if (pos >= len || s.charAt(pos) != ':') throw err("Expected ':'");
                pos++;
                skipWs();
                m.put(key, parseValue());
                skipWs();
                if (pos >= len) throw err("Unterminated object");
                char c = s.charAt(pos++);
                if (c == '}') return m;
                if (c != ',') throw err("Expected ',' or '}'");
            }
        }

        private List<Object> parseArr() {
            pos++; // [
            List<Object> list = new ArrayList<>();
            skipWs();
            if (pos < len && s.charAt(pos) == ']') {
                pos++;
                return list;
            }
            while (true) {
                skipWs();
                list.add(parseValue());
                skipWs();
                if (pos >= len) throw err("Unterminated array");
                char c = s.charAt(pos++);
                if (c == ']') return list;
                if (c != ',') throw err("Expected ',' or ']'");
            }
        }

        private String parseStr() {
            pos++; // "
            StringBuilder sb = new StringBuilder();
            while (pos < len) {
                char c = s.charAt(pos++);
                if (c == '"') return sb.toString();
                if (c == '\\') {
                    if (pos >= len) throw err("Unterminated escape");
                    char e = s.charAt(pos++);
                    switch (e) {
                        case '"' -> sb.append('"');
                        case '\\' -> sb.append('\\');
                        case '/' -> sb.append('/');
                        case 'b' -> sb.append('\b');
                        case 'f' -> sb.append('\f');
                        case 'n' -> sb.append('\n');
                        case 'r' -> sb.append('\r');
                        case 't' -> sb.append('\t');
                        case 'u' -> {
                            if (pos + 4 > len) throw err("Invalid unicode escape");
                            int code = Integer.parseInt(s.substring(pos, pos + 4), 16);
                            pos += 4;
                            sb.append((char) code);
                        }
                        default -> throw err("Unknown escape: \\" + e);
                    }
                } else if (c < 0x20) {
                    throw err("Unescaped control character in string");
                } else {
                    sb.append(c);
                }
            }
            throw err("Unterminated string");
        }

        private Number parseNum() {
            int start = pos;
            if (pos < len && s.charAt(pos) == '-') pos++;
            if (pos >= len) throw err("Invalid number");
            if (s.charAt(pos) == '0') {
                pos++;
            } else if (Character.isDigit(s.charAt(pos))) {
                while (pos < len && Character.isDigit(s.charAt(pos))) pos++;
            } else {
                throw err("Invalid number");
            }
            boolean isFloat = false;
            if (pos < len && s.charAt(pos) == '.') {
                isFloat = true;
                pos++;
                if (pos >= len || !Character.isDigit(s.charAt(pos))) throw err("Invalid fraction");
                while (pos < len && Character.isDigit(s.charAt(pos))) pos++;
            }
            if (pos < len && (s.charAt(pos) == 'e' || s.charAt(pos) == 'E')) {
                isFloat = true;
                pos++;
                if (pos < len && (s.charAt(pos) == '+' || s.charAt(pos) == '-')) pos++;
                if (pos >= len || !Character.isDigit(s.charAt(pos))) throw err("Invalid exponent");
                while (pos < len && Character.isDigit(s.charAt(pos))) pos++;
            }
            String token = s.substring(start, pos);
            if (!isFloat) {
                try {
                    return Long.parseLong(token);
                } catch (NumberFormatException ignored) {
                    // fall through to Double
                }
            }
            return Double.parseDouble(token);
        }

        private IllegalArgumentException err(String msg) {
            return new IllegalArgumentException(msg + " at " + pos);
        }
    }
}
