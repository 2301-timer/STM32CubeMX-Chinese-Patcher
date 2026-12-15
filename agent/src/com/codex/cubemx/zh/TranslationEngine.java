package com.codex.cubemx.zh;

import java.util.Locale;
import java.util.Objects;
import java.util.regex.Pattern;

public final class TranslationEngine {
    private static final Pattern CHIP_MODEL_PATTERN = Pattern.compile(
        "^(?:STM32|STM8)[A-Z]{1,2}[0-9][A-Z0-9-]{2,}$");
    private static final Pattern BOARD_MODEL_PATTERN = Pattern.compile(
        "^(?:(?:NUCLEO|DISCO|STEVAL|EVAL|P-NUCLEO|B-[A-Z0-9]+)-[A-Z0-9-]+|(?:STM32|32)[A-Z0-9]+DISCOVERY)$");
    private static final Pattern PIN_NAME_PATTERN = Pattern.compile(
        "^P[A-KLMZ](?:[0-9]|1[0-5])(?:[-/_][A-Za-z0-9_+-]+)*$");
    private static final Pattern MACRO_OR_SIGNAL_PATTERN = Pattern.compile(
        "^[A-Z][A-Z0-9]*(?:_[A-Z0-9]+)+$");
    private static final Pattern PERIPHERAL_SIGNAL_PATTERN = Pattern.compile(
        "^(?:GPIO|USART|UART|LPUART|SPI|I2C|I2S|TIM|LPTIM|ADC|DAC|DMA|BDMA|MDMA|GPDMA|HPDMA|LPDMA|CAN|FDCAN|USB|ETH|RCC|SYS|FMC|FSMC|SDMMC|SDIO|QUADSPI|OCTOSPI|XSPI|SAI|LTDC|DCMI|CRC|RNG|RTC|IWDG|WWDG|COMP|OPAMP|DFSDM|MDF|ADF)[0-9]*_[A-Za-z0-9_+-]+$");
    private static final Pattern PERIPHERAL_INSTANCE_PATTERN = Pattern.compile(
        "^(?:GPIO[A-KLMZ]|(?:USART|UART|LPUART|SPI|I2C|I2S|TIM|LPTIM|ADC|DAC|DMA|BDMA|MDMA|GPDMA|HPDMA|LPDMA|CAN|FDCAN|SDMMC|SDIO|OCTOSPI|QUADSPI|XSPI|SAI|DCMI|DFSDM|COMP|OPAMP|USB|FMC|FSMC)[0-9]+)$");
    private static final Pattern HEX_NUMBER_PATTERN = Pattern.compile(
        "^0[xX][0-9A-Fa-f]+$");
    private static final Pattern NUMBER_UNIT_PATTERN = Pattern.compile(
        "^[+-]?(?:[0-9]+(?:[.,][0-9]+)?)(?:\\s*(?:[kKmMgGuUnNpP]?Hz|[kKmMgG]?[bB](?:ytes?|its?|ps)?|[mMuUnN]?[vVaAsSwW]|[mMuUnN]?F|\u03a9|Ohm|\u00b0C|%))?$");
    private static final Pattern WINDOWS_DRIVE_PATH_PATTERN = Pattern.compile(
        "^[A-Za-z]:[\\\\/].*$");
    private static final Pattern UNC_PATH_PATTERN = Pattern.compile(
        "^\\\\\\\\[^\\\\]+\\\\.*$");
    private static final Pattern UNIX_PATH_PATTERN = Pattern.compile(
        "^(?:/|~/)(?:[^\\s<>]+)$");
    private static final Pattern BACKSLASH_PATH_PATTERN = Pattern.compile(
        "^[^\\s]*\\\\[^\\s]*$");
    private static final Pattern URL_PATTERN = Pattern.compile(
        "^(?:https?|ftp|file)://\\S+$", Pattern.CASE_INSENSITIVE);
    private static final Pattern CODE_FILENAME_PATTERN = Pattern.compile(
        "^[^\\s/\\\\]+\\.(?:ioc|c|h|cpp|hpp|s|ld|icf|sct|hex|bin|elf|axf|pack|pdsc|zip|jar|exe|dll|xml|json|yaml|yml|tsv|csv|pdf|txt|log|cfg|ini|cmake|mk)$",
        Pattern.CASE_INSENSITIVE);

    private static final Pattern HEADER_BREAK = Pattern.compile("(?i)<br\\s*/?>");
    private final TranslationDictionary dictionary;

    public TranslationEngine(TranslationDictionary dictionary) {
        this.dictionary = Objects.requireNonNull(dictionary, "dictionary");
    }

    public TranslationDictionary dictionary() {
        return dictionary;
    }

    public String translate(TranslationContext context, String text) {
        if (text == null || text.isEmpty()) {
            return text;
        }
        var effectiveContext = context != null ? context : TranslationContext.unknown();
        if (effectiveContext.isProtected()) {
            return text;
        }

        var start = findTrimStart(text);
        var end = findTrimEnd(text, start);
        if (start == end) {
            return text;
        }
        var trimmed = (start == 0 && end == text.length()) ? text : text.substring(start, end);

        // Scale labels mix fixed legends with live clock values. Never apply global or template rules.
        if (effectiveContext.isClockCaption()) {
            if (isProtectedText(trimmed) || !trimmed.contains(" ")) {
                return text;
            }
            String caption = dictionary.findExact("clock-config", trimmed);
            return caption == null ? text : text.substring(0, start) + caption + text.substring(end);
        }

        if (isHtml(trimmed)) {
            return translateHtml(effectiveContext, text, start, end, trimmed);
        }
        return translatePlainText(effectiveContext, text, start, end, trimmed);
    }

    private String translatePlainText(
        TranslationContext context,
        String original,
        int start,
        int end,
        String trimmed) {
        // Level 1: hardware identifiers, numbers, file paths, already translated text.
        if (isProtectedText(trimmed)) {
            return original;
        }

        var scopes = context.scopes();

        // Level 2: active area / role scope exact match.
        for (var scope : scopes) {
            var hit = dictionary.findExact(scope, original);
            if (hit != null) {
                return hit;
            }
        }

        // Level 3: active scope normalized match (whitespace & trailing punctuation).
        for (var scope : scopes) {
            var hit = matchNormalized(scope, original, start, end, trimmed);
            if (hit != null) {
                return hit;
            }
        }

        // Level 4: active scope pre-compiled template match.
        for (var scope : scopes) {
            var hit = matchTemplate(scope, original, start, end, trimmed);
            if (hit != null) {
                return hit;
            }
        }

        // Level 5: global unambiguous dictionary fallback (exact -> normalized -> template).
        var globalExact = dictionary.findExact(TranslationDictionary.GLOBAL_SCOPE, original);
        if (globalExact != null) {
            return globalExact;
        }
        var globalNormalized = matchNormalized(
            TranslationDictionary.GLOBAL_SCOPE, original, start, end, trimmed);
        if (globalNormalized != null) {
            return globalNormalized;
        }
        var globalTemplate = matchTemplate(
            TranslationDictionary.GLOBAL_SCOPE, original, start, end, trimmed);
        if (globalTemplate != null) {
            return globalTemplate;
        }

        return original;
    }

    private String matchNormalized(
        String scope,
        String original,
        int start,
        int end,
        String trimmed) {
        var hasOuterWhitespace = start > 0 || end < original.length();
        var leading = hasOuterWhitespace ? original.substring(0, start) : "";
        var trailing = hasOuterWhitespace ? original.substring(end) : "";

        if (hasOuterWhitespace) {
            var trimmedExact = dictionary.findExact(scope, trimmed);
            if (trimmedExact != null) {
                return leading + trimmedExact + trailing;
            }
        }

        var collapsed = TranslationDictionary.normalizeWhitespace(trimmed);
        var normalizedHit = dictionary.findNormalized(scope, collapsed);
        if (normalizedHit != null) {
            return leading + normalizedHit + trailing;
        }
        if (!collapsed.equals(trimmed)) {
            var collapsedExact = dictionary.findExact(scope, collapsed);
            if (collapsedExact != null) {
                return leading + collapsedExact + trailing;
            }
        }

        var punctStart = findTrailingPunctuationStart(trimmed);
        if (punctStart < 0) {
            return null;
        }

        var coreEnd = punctStart;
        while (coreEnd > 0
            && TranslationDictionary.isLayoutWhitespace(trimmed.charAt(coreEnd - 1))) {
            coreEnd--;
        }
        if (coreEnd == 0) {
            return null;
        }

        var core = trimmed.substring(0, coreEnd);
        if (isProtectedText(core)) {
            return null;
        }
        var suffix = trimmed.substring(coreEnd);

        var coreExact = dictionary.findExact(scope, core);
        if (coreExact != null) {
            return leading + coreExact + suffix + trailing;
        }

        var collapsedCore = TranslationDictionary.normalizeWhitespace(core);
        var coreNormalized = dictionary.findNormalized(scope, collapsedCore);
        if (coreNormalized != null) {
            return leading + coreNormalized + suffix + trailing;
        }
        if (!collapsedCore.equals(core)) {
            var collapsedCoreExact = dictionary.findExact(scope, collapsedCore);
            if (collapsedCoreExact != null) {
                return leading + collapsedCoreExact + suffix + trailing;
            }
        }
        return null;
    }

    private String matchTemplate(
        String scope,
        String original,
        int start,
        int end,
        String trimmed) {
        var hit = dictionary.findTemplate(scope, trimmed);
        if (hit == null) {
            return null;
        }
        if (start == 0 && end == original.length()) {
            return hit;
        }
        return original.substring(0, start) + hit + original.substring(end);
    }

    // Level 6: whole-HTML exact match first, then safe text-node translation preserving markup.
    private String translateHtml(
        TranslationContext context,
        String original,
        int start,
        int end,
        String trimmed) {
        var scopes = context.scopes();
        var hasOuterWhitespace = start > 0 || end < original.length();

        for (var scope : scopes) {
            var direct = dictionary.findExact(scope, original);
            if (direct != null) {
                return direct;
            }
            if (hasOuterWhitespace) {
                var trimmedDirect = dictionary.findExact(scope, trimmed);
                if (trimmedDirect != null) {
                    return original.substring(0, start) + trimmedDirect + original.substring(end);
                }
            }
        }

        var globalDirect = dictionary.findExact(TranslationDictionary.GLOBAL_SCOPE, original);
        if (globalDirect != null) {
            return globalDirect;
        }
        if (hasOuterWhitespace) {
            var globalTrimmed = dictionary.findExact(TranslationDictionary.GLOBAL_SCOPE, trimmed);
            if (globalTrimmed != null) {
                return original.substring(0, start) + globalTrimmed + original.substring(end);
            }
        }

        // ST wraps long headings over two lines. Try the complete phrase before individual nodes.
        // Keep explicit HTML translations above and never flatten markup other than line breaks.
        if (TranslationContext.ROLE_TABLE_HEADER.equals(context.role())
                && trimmed.regionMatches(true, trimmed.length() - 7, "</html>", 0, 7)) {
            int left = start + 6;
            int right = end - 7;
            if (original.regionMatches(true, left, "<center>", 0, 8)
                    && original.regionMatches(true, right - 9, "</center>", 0, 9)) {
                left += 8;
                right -= 9;
            }
            if (left < right) {
                String body = original.substring(left, right);
                String joined = HEADER_BREAK.matcher(body).replaceAll(" ");
                if (!joined.isBlank() && !joined.equals(body) && !joined.contains("<")) {
                    String plain = TranslationDictionary.normalizeWhitespace(decodeBasicHtmlEntities(joined));
                    String translated = translatePlainText(context, plain, 0, plain.length(), plain);
                    if (!plain.equals(translated)) {
                        return original.substring(0, left) + encodeBasicHtmlEntities(translated) + original.substring(right);
                    }
                }
            }
        }
        return translateHtmlNodes(context, original);
    }

    private String translateHtmlNodes(TranslationContext context, String html) {
        var length = html.length();
        var builder = new StringBuilder(length);
        var changed = false;
        var inScript = false;
        var inStyle = false;
        var index = 0;

        while (index < length) {
            var tagStart = html.indexOf('<', index);
            if (tagStart < 0) {
                var tail = html.substring(index);
                var translated = (!inScript && !inStyle)
                    ? translateHtmlTextNode(context, tail)
                    : tail;
                if (!translated.equals(tail)) {
                    changed = true;
                }
                builder.append(translated);
                break;
            }

            if (tagStart > index) {
                var textNode = html.substring(index, tagStart);
                var translated = (!inScript && !inStyle)
                    ? translateHtmlTextNode(context, textNode)
                    : textNode;
                if (!translated.equals(textNode)) {
                    changed = true;
                }
                builder.append(translated);
            }

            var tagEnd = findHtmlTagEnd(html, tagStart);
            if (tagEnd < 0) {
                // Malformed unclosed tag: copy remaining content verbatim.
                builder.append(html, tagStart, length);
                break;
            }

            var tag = html.substring(tagStart, tagEnd + 1);
            builder.append(tag);

            var tagName = extractHtmlTagName(tag);
            if ("script".equals(tagName)) {
                if (isClosingTag(tag)) {
                    inScript = false;
                } else if (!tag.endsWith("/>")) {
                    inScript = true;
                }
            } else if ("style".equals(tagName)) {
                if (isClosingTag(tag)) {
                    inStyle = false;
                } else if (!tag.endsWith("/>")) {
                    inStyle = true;
                }
            }

            index = tagEnd + 1;
        }

        return changed ? builder.toString() : html;
    }

    private String translateHtmlTextNode(TranslationContext context, String segment) {
        var start = findTrimStart(segment);
        var end = findTrimEnd(segment, start);
        if (start == end) {
            return segment;
        }
        var trimmed = (start == 0 && end == segment.length())
            ? segment
            : segment.substring(start, end);

        var direct = translatePlainText(context, segment, start, end, trimmed);
        if (!direct.equals(segment)) {
            return direct;
        }

        // CubeMX prefixes HTML instructions with spacing and a left arrow. Leave these entities
        // encoded so Swing retains the original alignment and only translate the text after them.
        int prefixEnd = start;
        while (prefixEnd < end) {
            if (segment.startsWith("&nbsp;", prefixEnd)) {
                prefixEnd += 6;
            } else if (segment.startsWith("&#x25C4;", prefixEnd)) {
                prefixEnd += 8;
            } else if (TranslationDictionary.isLayoutWhitespace(segment.charAt(prefixEnd))) {
                prefixEnd++;
            } else {
                break;
            }
        }
        if (prefixEnd > start && prefixEnd < end) {
            String translation = translatePlainText(context, segment, prefixEnd, end, segment.substring(prefixEnd, end));
            if (!translation.equals(segment)) {
                return translation;
            }
        }

        if (segment.indexOf('&') < 0) {
            return segment;
        }
        var decoded = decodeBasicHtmlEntities(trimmed);
        if (decoded.equals(trimmed)) {
            return segment;
        }
        var decodedTranslated = translatePlainText(context, decoded, 0, decoded.length(), decoded);
        if (decodedTranslated.equals(decoded)) {
            return segment;
        }
        return segment.substring(0, start)
            + encodeBasicHtmlEntities(decodedTranslated)
            + segment.substring(end);
    }

    static boolean isProtectedText(String trimmed) {
        if (trimmed == null || trimmed.isEmpty()) {
            return true;
        }
        var hasAsciiLetter = false;
        for (var i = 0; i < trimmed.length(); i++) {
            var ch = trimmed.charAt(i);
            if (isCjk(ch)) {
                return true;
            }
            if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) {
                hasAsciiLetter = true;
            }
        }
        if (!hasAsciiLetter) {
            return true;
        }

        return CHIP_MODEL_PATTERN.matcher(trimmed).matches()
            || BOARD_MODEL_PATTERN.matcher(trimmed).matches()
            || PIN_NAME_PATTERN.matcher(trimmed).matches()
            || MACRO_OR_SIGNAL_PATTERN.matcher(trimmed).matches()
            || PERIPHERAL_SIGNAL_PATTERN.matcher(trimmed).matches()
            || PERIPHERAL_INSTANCE_PATTERN.matcher(trimmed).matches()
            || HEX_NUMBER_PATTERN.matcher(trimmed).matches()
            || NUMBER_UNIT_PATTERN.matcher(trimmed).matches()
            || WINDOWS_DRIVE_PATH_PATTERN.matcher(trimmed).matches()
            || UNC_PATH_PATTERN.matcher(trimmed).matches()
            || UNIX_PATH_PATTERN.matcher(trimmed).matches()
            || BACKSLASH_PATH_PATTERN.matcher(trimmed).matches()
            || URL_PATTERN.matcher(trimmed).matches()
            || CODE_FILENAME_PATTERN.matcher(trimmed).matches();
    }

    private static boolean isHtml(String trimmed) {
        return trimmed.length() >= 6 && trimmed.regionMatches(true, 0, "<html>", 0, 6);
    }

    private static int findTrimStart(String text) {
        var index = 0;
        var length = text.length();
        while (index < length && TranslationDictionary.isLayoutWhitespace(text.charAt(index))) {
            index++;
        }
        return index;
    }

    private static int findTrimEnd(String text, int start) {
        var index = text.length();
        while (index > start && TranslationDictionary.isLayoutWhitespace(text.charAt(index - 1))) {
            index--;
        }
        return index;
    }

    private static int findTrailingPunctuationStart(String trimmed) {
        var length = trimmed.length();
        if (length >= 3 && trimmed.endsWith("...")) {
            return length - 3;
        }
        if (length >= 2 && trimmed.endsWith("..")) {
            return length - 2;
        }
        var last = trimmed.charAt(length - 1);
        if (last == ':' || last == '?' || last == '!') {
            return length - 1;
        }
        return -1;
    }

    private static int findHtmlTagEnd(String html, int tagStart) {
        if (html.startsWith("<!--", tagStart)) {
            var commentEnd = html.indexOf("-->", tagStart + 4);
            return commentEnd < 0 ? -1 : commentEnd + 2;
        }
        char quote = 0;
        for (var i = tagStart + 1; i < html.length(); i++) {
            var ch = html.charAt(i);
            if (quote != 0) {
                if (ch == quote) {
                    quote = 0;
                }
            } else if (ch == '"' || ch == '\'') {
                quote = ch;
            } else if (ch == '>') {
                return i;
            }
        }
        return -1;
    }

    private static boolean isClosingTag(String tag) {
        return tag.length() >= 3 && tag.charAt(1) == '/';
    }

    private static String extractHtmlTagName(String tag) {
        if (tag.length() < 3 || tag.startsWith("<!--")) {
            return "";
        }
        var start = tag.charAt(1) == '/' ? 2 : 1;
        var end = start;
        while (end < tag.length()) {
            var ch = tag.charAt(end);
            if (!Character.isLetterOrDigit(ch)) {
                break;
            }
            end++;
        }
        return tag.substring(start, end).toLowerCase(Locale.ROOT);
    }

    private static String decodeBasicHtmlEntities(String text) {
        return text
            .replace("&amp;", "&")
            .replace("&nbsp;", " ")
            .replace("&quot;", "\"")
            .replace("&#39;", "'")
            .replace("&apos;", "'");
    }

    private static String encodeBasicHtmlEntities(String text) {
        return text
            .replace("&", "&amp;")
            .replace("<", "&lt;")
            .replace(">", "&gt;");
    }

    private static boolean isCjk(char ch) {
        return (ch >= '\u4E00' && ch <= '\u9FFF')
            || (ch >= '\u3400' && ch <= '\u4DBF')
            || (ch >= '\uF900' && ch <= '\uFAFF');
    }
}
