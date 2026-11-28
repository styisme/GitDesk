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
    private static readonly Brush MonoFg = new SolidColorBrush(Color.FromRgb(0x24, 0x29, 0x2F));
    private static readonly Brush MetaFg = new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A));
    private static readonly Brush AddFg = new SolidColorBrush(Color.FromRgb(0x11, 0x63, 0x29));
    private static readonly Brush AddBg = new SolidColorBrush(Color.FromRgb(0xE6, 0xFF, 0xEC));
    private static readonly Brush DelFg = new SolidColorBrush(Color.FromRgb(0xA4, 0x0E, 0x26));
    private static readonly Brush DelBg = new SolidColorBrush(Color.FromRgb(0xFF, 0xEB, 0xE9));
    private static readonly Brush HunkFg = new SolidColorBrush(Color.FromRgb(0x0F, 0x6C, 0xBD));
    private static readonly Brush HunkBg = new SolidColorBrush(Color.FromRgb(0xEA, 0xF2, 0xFA));
    private static readonly Brush NoBg = Brushes.Transparent;

    public static void Fill(RichTextBox box, string text, int maxLines = 4000, string? emptyText = null)
    {
        box.Document.Blocks.Clear();

        if (string.IsNullOrWhiteSpace(text))
        {
            var message = emptyText ?? Services.Loc.T("Diff_Empty");
            if (!string.IsNullOrEmpty(message))
                box.Document.Blocks.Add(Line(message, MetaFg, NoBg));
            return;
        }

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (lines.Length > 0 && lines[^1].Length == 0) lines = lines[..^1];

        foreach (var line in lines.Take(maxLines))
        {
            var value = line.Length == 0 ? " " : line;

            if (line.StartsWith("@@", StringComparison.Ordinal))
                box.Document.Blocks.Add(Line(value, HunkFg, HunkBg));
            else if (line.StartsWith("+++", StringComparison.Ordinal) || line.StartsWith("---", StringComparison.Ordinal)
                     || line.StartsWith("diff --git", StringComparison.Ordinal) || line.StartsWith("index ", StringComparison.Ordinal)
                     || line.StartsWith("new file", StringComparison.Ordinal) || line.StartsWith("deleted file", StringComparison.Ordinal)
                     || line.StartsWith("similarity index", StringComparison.Ordinal) || line.StartsWith("rename ", StringComparison.Ordinal))
                box.Document.Blocks.Add(Line(value, MetaFg, NoBg));
            else if (line.StartsWith("+", StringComparison.Ordinal))
                box.Document.Blocks.Add(Line(value, AddFg, AddBg));
            else if (line.StartsWith("-", StringComparison.Ordinal))
                box.Document.Blocks.Add(Line(value, DelFg, DelBg));
            else
                box.Document.Blocks.Add(Line(value, MonoFg, NoBg));
        }

        if (lines.Length > maxLines)
            box.Document.Blocks.Add(Line(Services.Loc.F("Diff_TooLong", maxLines, lines.Length), MetaFg, NoBg));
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
}
