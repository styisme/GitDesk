using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace GitDesk.Windows.Views;

/// <summary>
/// 把 unified diff 文本渲染成带底色的富文本：新增行绿底、删除行红底、hunk 头浅蓝、文件头灰字。
/// 纯 TextBox 没法给行上色，所以差异面板统一用 RichTextBox。
/// </summary>
public static class DiffRenderer
{
    private static Brush Fg(string key, Brush fallback)
        => Application.Current?.TryFindResource(key) as Brush ?? fallback;
    private static Brush Bg(string key, Brush fallback)
        => Application.Current?.TryFindResource(key) as Brush ?? fallback;

    public static void Fill(RichTextBox box, string text, int maxLines = 4000, string? emptyText = null)
    {
        box.Document.Blocks.Clear();

        var metaFg = Fg("TextTertiaryBrush", new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)));
        var monoFg = Fg("TextBrush", new SolidColorBrush(Color.FromRgb(0x24, 0x29, 0x2F)));
        var addFg = Fg("DiffAddFgBrush", new SolidColorBrush(Color.FromRgb(0x11, 0x63, 0x29)));
        var addBg = Bg("DiffAddBgBrush", new SolidColorBrush(Color.FromRgb(0xE6, 0xFF, 0xEC)));
        var delFg = Fg("DiffDelFgBrush", new SolidColorBrush(Color.FromRgb(0xA4, 0x0E, 0x26)));
        var delBg = Bg("DiffDelBgBrush", new SolidColorBrush(Color.FromRgb(0xFF, 0xEB, 0xE9)));
        var hunkFg = Fg("DiffMetaFgBrush", new SolidColorBrush(Color.FromRgb(0x0F, 0x6C, 0xBD)));
        var hunkBg = Bg("DiffHunkBgBrush", new SolidColorBrush(Color.FromRgb(0xEA, 0xF2, 0xFA)));
        var noBg = Brushes.Transparent;

        if (string.IsNullOrWhiteSpace(text))
        {
            var message = emptyText ?? Services.Loc.T("Diff_Empty");
            if (!string.IsNullOrEmpty(message))
                box.Document.Blocks.Add(Line(message, metaFg, noBg));
            return;
        }

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (lines.Length > 0 && lines[^1].Length == 0) lines = lines[..^1];

        foreach (var line in lines.Take(maxLines))
        {
            var value = line.Length == 0 ? " " : line;

            if (line.StartsWith("@@", StringComparison.Ordinal))
                box.Document.Blocks.Add(Line(value, hunkFg, hunkBg));
            else if (line.StartsWith("+++", StringComparison.Ordinal) || line.StartsWith("---", StringComparison.Ordinal)
                     || line.StartsWith("diff --git", StringComparison.Ordinal) || line.StartsWith("index ", StringComparison.Ordinal)
                     || line.StartsWith("new file", StringComparison.Ordinal) || line.StartsWith("deleted file", StringComparison.Ordinal)
                     || line.StartsWith("similarity index", StringComparison.Ordinal) || line.StartsWith("rename ", StringComparison.Ordinal))
                box.Document.Blocks.Add(Line(value, metaFg, noBg));
            else if (line.StartsWith("+", StringComparison.Ordinal))
                box.Document.Blocks.Add(Line(value, addFg, addBg));
            else if (line.StartsWith("-", StringComparison.Ordinal))
                box.Document.Blocks.Add(Line(value, delFg, delBg));
            else
                box.Document.Blocks.Add(Line(value, monoFg, noBg));
        }

        if (lines.Length > maxLines)
            box.Document.Blocks.Add(Line(Services.Loc.F("Diff_TooLong", maxLines, lines.Length), metaFg, noBg));
    }

    private static Paragraph Line(string text, Brush fg, Brush bg)
    {
        var run = new Run(text) { Foreground = fg };
        var paragraph = new Paragraph(run)
        {
            Margin = new Thickness(0),
            Padding = new Thickness(4, 0, 4, 0),
            Background = bg,
            LineHeight = 17
        };
        return paragraph;
    }

    /// <summary>并排渲染：左右两栏按行对齐，删除与新增成对显示，改动词汇用更深底色。</summary>
    public static void FillSideBySide(RichTextBox left, RichTextBox right, string text, int maxLines = 4000, string? emptyText = null)
    {
        left.Document.Blocks.Clear();
        right.Document.Blocks.Clear();

        var metaFg = Fg("TextTertiaryBrush", new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)));
        var monoFg = Fg("TextBrush", new SolidColorBrush(Color.FromRgb(0x24, 0x29, 0x2F)));
        var addFg = Fg("DiffAddFgBrush", new SolidColorBrush(Color.FromRgb(0x11, 0x63, 0x29)));
        var addBg = Bg("DiffAddBgBrush", new SolidColorBrush(Color.FromRgb(0xE6, 0xFF, 0xEC)));
        var delFg = Fg("DiffDelFgBrush", new SolidColorBrush(Color.FromRgb(0xA4, 0x0E, 0x26)));
        var delBg = Bg("DiffDelBgBrush", new SolidColorBrush(Color.FromRgb(0xFF, 0xEB, 0xE9)));
        var addWord = Bg("DiffWordAddBgBrush", addBg);
        var delWord = Bg("DiffWordDelBgBrush", delBg);
        var noBg = Brushes.Transparent;

        if (string.IsNullOrWhiteSpace(text))
        {
            var message = emptyText ?? Services.Loc.T("Diff_Empty");
            left.Document.Blocks.Add(Line(message, metaFg, noBg));
            right.Document.Blocks.Add(Line("", metaFg, noBg));
            return;
        }

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var rows = new List<(string? Left, char LeftKind, string? Right, char RightKind)>();
        var started = false;
        var i = 0;
        while (i < lines.Length && rows.Count < maxLines)
        {
            var raw = lines[i];
            if (!raw.StartsWith("@@", StringComparison.Ordinal)) { i++; continue; }
            started = true;
            rows.Add((raw, ' ', raw, ' '));
            i++;
            while (i < lines.Length && !lines[i].StartsWith("@@", StringComparison.Ordinal))
            {
                if (lines[i].Length == 0) { i++; continue; }
                var kind = lines[i][0];
                var value = lines[i].Length > 1 ? lines[i][1..] : "";
                if (kind is '-' or '+')
                {
                    var dels = new List<string>();
                    var adds = new List<string>();
                    while (i < lines.Length && lines[i].Length > 0 && lines[i][0] is '-' or '+')
                    {
                        if (lines[i][0] == '-') dels.Add(lines[i].Length > 1 ? lines[i][1..] : "");
                        else adds.Add(lines[i].Length > 1 ? lines[i][1..] : "");
                        i++;
                    }
                    var count = Math.Max(dels.Count, adds.Count);
                    for (var n = 0; n < count; n++)
                    {
                        var d = n < dels.Count ? dels[n] : null;
                        var a = n < adds.Count ? adds[n] : null;
                        rows.Add((n < dels.Count ? d : null, '-', n < adds.Count ? a : null, '+'));
                    }
                }
                else
                {
                    rows.Add((value, ' ', value, ' '));
                    i++;
                }
            }
        }

        if (!started)
        {
            left.Document.Blocks.Add(Line(string.IsNullOrWhiteSpace(text) ? (emptyText ?? "") : text, metaFg, noBg));
            right.Document.Blocks.Add(Line("", metaFg, noBg));
            return;
        }

        foreach (var row in rows.Take(maxLines))
        {
            left.Document.Blocks.Add(SideLine(row.Left, row.LeftKind, row.Right,
                row.LeftKind == '-' ? delFg : monoFg, row.LeftKind == '-' ? delBg : noBg, delWord));
            right.Document.Blocks.Add(SideLine(row.Right, row.RightKind, row.Left,
                row.RightKind == '+' ? addFg : monoFg, row.RightKind == '+' ? addBg : noBg, addWord));
        }

        left.ScrollToHome();
        right.ScrollToHome();
    }

    private static Paragraph SideLine(string? value, char kind, string? counterpart, Brush fg, Brush bg, Brush wordBg)
    {
        var paragraph = new Paragraph
        {
            Margin = new Thickness(0),
            Padding = new Thickness(4, 0, 4, 0),
            Background = bg,
            LineHeight = 17
        };
        paragraph.FontFamily = Application.Current?.TryFindResource("MonoFont") as FontFamily
                               ?? new FontFamily("Consolas");

        if (value is null)
        {
            paragraph.Background = Brushes.Transparent;
            paragraph.Inlines.Add(new Run(" "));
            return paragraph;
        }

        var sign = kind == ' ' ? " " : kind.ToString();
        if (kind == ' ' || counterpart is null)
        {
            paragraph.Inlines.Add(new Run(sign + value) { Foreground = fg });
            return paragraph;
        }

        // 以字符级公共前后缀近似“词级”高亮：只把真正变化的一段加深底色。
        var prefix = 0;
        var max = Math.Min(value.Length, counterpart.Length);
        while (prefix < max && value[prefix] == counterpart[prefix]) prefix++;
        var suffix = 0;
        while (suffix < value.Length - prefix && suffix < counterpart.Length - prefix
               && value[value.Length - 1 - suffix] == counterpart[counterpart.Length - 1 - suffix]) suffix++;

        var before = value[..prefix];
        var changed = value[prefix..(value.Length - suffix)];
        var after = value[(value.Length - suffix)..];
        paragraph.Inlines.Add(new Run(sign + before) { Foreground = fg });
        if (changed.Length > 0)
            paragraph.Inlines.Add(new Run(changed) { Foreground = fg, Background = wordBg, FontWeight = FontWeights.SemiBold });
        if (after.Length > 0)
            paragraph.Inlines.Add(new Run(after) { Foreground = fg });
        return paragraph;
    }
}
