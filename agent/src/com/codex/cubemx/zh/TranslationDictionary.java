package com.codex.cubemx.zh;

import java.io.BufferedReader;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Objects;
import java.util.regex.Pattern;

public final class TranslationDictionary {
    public static final String GLOBAL_SCOPE = "global";

    private static final Pattern PLACEHOLDER_PATTERN = Pattern.compile("\\{([0-9]+|count)\\}");
    private static final String COUNT_CAPTURE_REGEX = "([0-9]+)";
    private static final String TOKEN_CAPTURE_REGEX =
        "([+-]?[0-9]+(?:[.,][0-9]+)*|[A-Za-z0-9][A-Za-z0-9._+-]{0,23})";

    private final Map<String, ScopeBucket> buckets;
    private final int entryCount;

    private TranslationDictionary(Map<String, ScopeBucket> buckets, int entryCount) {
        this.buckets = buckets;
        this.entryCount = entryCount;
    }

    public static TranslationDictionary load(Path path) throws IOException {
        Objects.requireNonNull(path, "path");
        try (var reader = Files.newBufferedReader(path, StandardCharsets.UTF_8)) {
            return load(reader);
        }
    }

    static TranslationDictionary load(BufferedReader reader) throws IOException {
        Objects.requireNonNull(reader, "reader");
        var builders = new LinkedHashMap<String, ScopeBucketBuilder>();
        var totalEntries = 0;
        var lineNumber = 0;
        String line;

        while ((line = reader.readLine()) != null) {
            lineNumber++;
            if (lineNumber == 1 && !line.isEmpty() && line.charAt(0) == '\uFEFF') {
                line = line.substring(1);
            }
            if (line.isBlank() || line.stripLeading().startsWith("#")) {
                continue;
            }

            var columns = line.split("\t", -1);
            if (columns.length < 2 || columns.length > 4) {
                throw new IOException(
                    "Invalid dictionary entry at line " + lineNumber + ": expected 2 to 4 columns");
            }

            var source = unescape(columns[0], lineNumber);
            var target = unescape(columns[1], lineNumber);
            if (source.isEmpty()) {
                throw new IOException("Empty source key at line " + lineNumber);
            }
            if (target.isEmpty()) {
                throw new IOException("Empty translation target at line " + lineNumber);
            }

            var scope = columns.length >= 3 && !columns[2].isBlank()
                ? parseScope(columns[2], lineNumber)
                : GLOBAL_SCOPE;
            var mode = columns.length == 4 && !columns[3].isBlank()
                ? parseMode(columns[3], lineNumber)
                : inferMode(source);

            var bucket = builders.computeIfAbsent(scope, ignored -> new ScopeBucketBuilder());
            bucket.add(scope, mode, source, target, lineNumber);
            totalEntries++;
        }

        if (totalEntries == 0) {
            throw new IOException("Dictionary contains no translations");
        }
        var frozen = new LinkedHashMap<String, ScopeBucket>(builders.size());
        for (var entry : builders.entrySet()) {
            frozen.put(entry.getKey(), entry.getValue().build());
        }
        return new TranslationDictionary(Collections.unmodifiableMap(frozen), totalEntries);
    }

    public int size() {
        return entryCount;
    }

    public String translate(String text) {
        if (text == null || text.isEmpty()) {
            return text;
        }
        var direct = findExact(GLOBAL_SCOPE, text);
        if (direct != null) {
            return direct;
        }
        var start = 0;
        var end = text.length();
        while (start < end && isLayoutWhitespace(text.charAt(start))) {
            start++;
        }
        while (end > start && isLayoutWhitespace(text.charAt(end - 1))) {
            end--;
        }
        if (start == 0 && end == text.length()) {
            return text;
        }
        var trimmed = text.substring(start, end);
        var trimmedHit = findExact(GLOBAL_SCOPE, trimmed);
        if (trimmedHit == null) {
            return text;
        }
        return text.substring(0, start) + trimmedHit + text.substring(end);
    }

    String findExact(String scope, String text) {
        var bucket = buckets.get(scope);
        return bucket == null ? null : bucket.exact.get(text);
    }

    String findNormalized(String scope, String normalizedKey) {
        var bucket = buckets.get(scope);
        return bucket == null ? null : bucket.normalized.get(normalizedKey);
    }

    String findTemplate(String scope, String text) {
        var bucket = buckets.get(scope);
        if (bucket == null || bucket.templates.isEmpty()) {
            return null;
        }
        for (var rule : bucket.templates) {
            var translated = rule.apply(text);
            if (translated != null) {
                return translated;
            }
        }
        return null;
    }

    static String normalizeWhitespace(String text) {
        var length = text.length();
        var builder = new StringBuilder(length);
        var inWhitespace = false;
        for (var i = 0; i < length; i++) {
            var ch = text.charAt(i);
            if (isLayoutWhitespace(ch)) {
                if (builder.length() > 0) {
                    inWhitespace = true;
                }
            } else {
                if (inWhitespace) {
                    builder.append(' ');
                    inWhitespace = false;
                }
                builder.append(ch);
            }
        }
        return builder.toString();
    }

    static boolean isLayoutWhitespace(char value) {
        return Character.isWhitespace(value) || Character.isSpaceChar(value);
    }

    private static String parseScope(String rawScope, int lineNumber) throws IOException {
        var scope = rawScope.trim().toLowerCase(Locale.ROOT);
        if (scope.isEmpty()) {
            return GLOBAL_SCOPE;
        }
        for (var i = 0; i < scope.length(); i++) {
            var ch = scope.charAt(i);
            var valid = (ch >= 'a' && ch <= 'z')
                || (ch >= '0' && ch <= '9')
                || ch == '-'
                || ch == '_';
            if (!valid) {
                throw new IOException(
                    "Invalid scope '" + rawScope + "' at line " + lineNumber);
            }
        }
        return scope;
    }

    private static MatchMode parseMode(String rawMode, int lineNumber) throws IOException {
        return switch (rawMode.trim().toLowerCase(Locale.ROOT)) {
            case "exact" -> MatchMode.EXACT;
            case "normalized" -> MatchMode.NORMALIZED;
            case "template" -> MatchMode.TEMPLATE;
            case "html" -> MatchMode.HTML;
            default -> throw new IOException(
                "Invalid match mode '" + rawMode + "' at line " + lineNumber);
        };
    }

    private static MatchMode inferMode(String source) {
        if (PLACEHOLDER_PATTERN.matcher(source).find()) {
            return MatchMode.TEMPLATE;
        }
        if (source.length() >= 6 && source.regionMatches(true, 0, "<html>", 0, 6)) {
            return MatchMode.HTML;
        }
        return MatchMode.EXACT;
    }

    private static String unescape(String text, int lineNumber) throws IOException {
        if (text.indexOf('\\') < 0) {
            return text;
        }
        var builder = new StringBuilder(text.length());
        for (var i = 0; i < text.length(); i++) {
            var ch = text.charAt(i);
            if (ch != '\\') {
                builder.append(ch);
                continue;
            }
            if (i + 1 >= text.length()) {
                throw new IOException("Dangling escape sequence at line " + lineNumber);
            }
            var next = text.charAt(++i);
            switch (next) {
                case 't' -> builder.append('\t');
                case 'n' -> builder.append('\n');
                case 'r' -> builder.append('\r');
                case '\\' -> builder.append('\\');
                default -> throw new IOException(
                    "Unsupported escape '\\" + next + "' at line " + lineNumber);
            }
        }
        return builder.toString();
    }

    enum MatchMode {
        EXACT,
        NORMALIZED,
        TEMPLATE,
        HTML
    }

    private static final class ScopeBucketBuilder {
        private final Map<String, String> exact = new LinkedHashMap<>();
        private final Map<String, String> normalized = new LinkedHashMap<>();
        private final Map<String, TemplateRule> templates = new LinkedHashMap<>();

        void add(String scope, MatchMode mode, String source, String target, int lineNumber)
            throws IOException {
            switch (mode) {
                case EXACT, HTML -> {
                    if (exact.putIfAbsent(source, target) != null) {
                        throw new IOException(
                            "Duplicate dictionary entry at line " + lineNumber
                                + " (scope=" + scope + "): " + source);
                    }
                }
                case NORMALIZED -> {
                    var normalizedKey = normalizeWhitespace(source);
                    if (normalizedKey.isEmpty()) {
                        throw new IOException(
                            "Empty normalized key at line " + lineNumber);
                    }
                    if (normalized.putIfAbsent(normalizedKey, target) != null) {
                        throw new IOException(
                            "Duplicate normalized entry at line " + lineNumber
                                + " (scope=" + scope + "): " + source);
                    }
                }
                case TEMPLATE -> {
                    if (templates.containsKey(source)) {
                        throw new IOException(
                            "Duplicate template entry at line " + lineNumber
                                + " (scope=" + scope + "): " + source);
                    }
                    templates.put(source, TemplateRule.compile(source, target, lineNumber));
                }
            }
        }

        ScopeBucket build() {
            return new ScopeBucket(
                Collections.unmodifiableMap(new LinkedHashMap<>(exact)),
                Collections.unmodifiableMap(new LinkedHashMap<>(normalized)),
                List.copyOf(templates.values()));
        }
    }

    private static final class ScopeBucket {
        final Map<String, String> exact;
        final Map<String, String> normalized;
        final List<TemplateRule> templates;

        ScopeBucket(
            Map<String, String> exact,
            Map<String, String> normalized,
            List<TemplateRule> templates) {
            this.exact = exact;
            this.normalized = normalized;
            this.templates = templates;
        }
    }

    private static final class TemplateRule {
        private final Pattern pattern;
        private final String literalPrefix;
        private final String literalSuffix;
        private final String[] targetLiterals;
        private final int[] targetGroupIndices;

        private TemplateRule(
            Pattern pattern,
            String literalPrefix,
            String literalSuffix,
            String[] targetLiterals,
            int[] targetGroupIndices) {
            this.pattern = pattern;
            this.literalPrefix = literalPrefix;
            this.literalSuffix = literalSuffix;
            this.targetLiterals = targetLiterals;
            this.targetGroupIndices = targetGroupIndices;
        }

        static TemplateRule compile(String source, String target, int lineNumber)
            throws IOException {
            var sourceMatcher = PLACEHOLDER_PATTERN.matcher(source);
            var regex = new StringBuilder(source.length() + 32);
            var placeholderToGroup = new HashMap<String, Integer>();
            var literalPrefix = "";
            var literalSuffix = "";
            var literalChars = 0;
            var groupIndex = 0;
            var lastEnd = 0;

            while (sourceMatcher.find()) {
                var literal = source.substring(lastEnd, sourceMatcher.start());
                if (groupIndex == 0) {
                    literalPrefix = literal;
                }
                literalChars += countNonWhitespace(literal);
                if (!literal.isEmpty()) {
                    regex.append(Pattern.quote(literal));
                }

                var token = sourceMatcher.group(0);
                var name = sourceMatcher.group(1);
                groupIndex++;
                placeholderToGroup.putIfAbsent(token, groupIndex);
                regex.append("count".equals(name) ? COUNT_CAPTURE_REGEX : TOKEN_CAPTURE_REGEX);
                lastEnd = sourceMatcher.end();
            }

            if (groupIndex == 0) {
                throw new IOException(
                    "Template entry has no placeholders at line " + lineNumber + ": " + source);
            }

            literalSuffix = source.substring(lastEnd);
            literalChars += countNonWhitespace(literalSuffix);
            if (!literalSuffix.isEmpty()) {
                regex.append(Pattern.quote(literalSuffix));
            }
            if (literalChars == 0) {
                throw new IOException(
                    "Template entry must include literal text at line " + lineNumber + ": " + source);
            }

            var targetLiterals = new ArrayList<String>();
            var targetGroups = new ArrayList<Integer>();
            var targetMatcher = PLACEHOLDER_PATTERN.matcher(target);
            var targetLastEnd = 0;
            while (targetMatcher.find()) {
                var token = targetMatcher.group(0);
                var mappedGroup = placeholderToGroup.get(token);
                if (mappedGroup == null) {
                    throw new IOException(
                        "Template target references unknown placeholder " + token
                            + " at line " + lineNumber);
                }
                targetLiterals.add(target.substring(targetLastEnd, targetMatcher.start()));
                targetGroups.add(mappedGroup);
                targetLastEnd = targetMatcher.end();
            }
            targetLiterals.add(target.substring(targetLastEnd));

            var groupArray = new int[targetGroups.size()];
            for (var i = 0; i < targetGroups.size(); i++) {
                groupArray[i] = targetGroups.get(i);
            }

            return new TemplateRule(
                Pattern.compile(regex.toString()),
                literalPrefix,
                literalSuffix,
                targetLiterals.toArray(String[]::new),
                groupArray);
        }

        String apply(String input) {
            if (!input.startsWith(literalPrefix) || !input.endsWith(literalSuffix)) {
                return null;
            }
            var matcher = pattern.matcher(input);
            if (!matcher.matches()) {
                return null;
            }
            var builder = new StringBuilder(input.length() + 16);
            for (var i = 0; i < targetLiterals.length; i++) {
                builder.append(targetLiterals[i]);
                if (i < targetGroupIndices.length) {
                    builder.append(matcher.group(targetGroupIndices[i]));
                }
            }
            return builder.toString();
        }

        private static int countNonWhitespace(String text) {
            var count = 0;
            for (var i = 0; i < text.length(); i++) {
                if (!isLayoutWhitespace(text.charAt(i))) {
                    count++;
                }
            }
            return count;
        }
    }
}
