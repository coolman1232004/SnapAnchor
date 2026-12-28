using SnapAnchor.Models;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Services;

internal static class RecognitionTools
{
    // OCR engines can return separate lines for each column. Reassemble physical rows first.
    internal static IEnumerable<List<RecognizedWord>> Rows(IEnumerable<RecognizedWord> words)
    {
        var row = new List<RecognizedWord>();
        double centre = 0;
        foreach (var word in words.Where(w => w.Height > 0 && w.Width > 0).OrderBy(w => w.Y + w.Height / 2.0))
        {
            var y = word.Y + word.Height / 2.0;
            if (row.Count > 0 && y - centre > Math.Min(word.Height, row[0].Height) * 0.6)
            {
                yield return row.OrderBy(w => w.X).ToList();
                row.Clear();
            }
            centre = row.Count == 0 ? y : (centre * row.Count + y) / (row.Count + 1);
            row.Add(word);
        }
        if (row.Count > 0) yield return row.OrderBy(w => w.X).ToList();
    }

    internal static string Table(IReadOnlyList<RecognizedWord> words)
    {
        if (words.Count == 0) return "";
        var gap = Math.Max(6, words.Select(w => w.Height).Order().ElementAt(words.Count / 2));
        var rows = new List<List<(int X, string Text)>>();
        foreach (var row in Rows(words))
        {
            var cells = new List<(int X, string Text)>();
            var right = 0;
            foreach (var word in row)
            {
                var text = Regex.Replace(word.Text, @"\s+", " ").Trim();
                if (cells.Count == 0 || word.X - right > gap) cells.Add((word.X, text));
                else cells[^1] = (cells[^1].X, cells[^1].Text + " " + text);
                right = word.X + word.Width;
            }
            rows.Add(cells);
        }
        var columns = new List<int>();
        foreach (var x in rows.SelectMany(row => row).Select(c => c.X).Order())
            if (columns.Count == 0 || x - columns[^1] > gap) columns.Add(x);
        if (columns.Count > 256 || (long)rows.Count * columns.Count > 100000) return "";
        return string.Join(Environment.NewLine, rows.Select(row =>
        {
            var fields = new string[columns.Count];
            foreach (var cell in row)
            {
                var i = columns.FindLastIndex(x => x <= cell.X);
                // Treat untrusted OCR cells as text when pasting into a spreadsheet.
                fields[i] = SafeCell(cell.Text);
            }
            return string.Join('\t', fields);
        }));
    }

    internal static string SafeCell(string text)
    {
        text = Regex.Replace(text, @"[\t\r\n]+", " ").Trim();
        return text.Length > 0 && "=+-@".Contains(text[0]) ? "'" + text : text;
    }

    internal static string CleanParagraphs(string text)
    {
        var sections = Regex.Split(text.ReplaceLineEndings("\n").Trim(), @"\n[ \t]*\n+");
        return string.Join(Environment.NewLine + Environment.NewLine, sections.Select(section =>
        {
            var joined = Regex.Replace(section, @"[ \t]*\n[ \t]*", " ");
            return Regex.Replace(Regex.Replace(joined, @"[ \t]+", " "), @"(?<=[\p{IsCJKUnifiedIdeographs}，。！？]) (?=[\p{IsCJKUnifiedIdeographs}])", "");
        }));
    }

    private static readonly Regex Sensitive = new(
        @"[A-Za-z]{1,2}\s*\d{6}\s*\(\s*[A-Za-z0-9]\s*\)|\d{17}[Xx]|[\w.%+\-]+\s*@\s*[\w.\-]+(?:\s*\.\s*[\p{L}]{2,})|(?:\+?\d[\s().\-]*){7,}\d",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(400));

    internal static List<Int32Rect> FindSensitive(IReadOnlyList<RecognizedWord> words, int width, int height)
    {
        var areas = new List<Int32Rect>();
        foreach (var row in Rows(words))
        {
            var spans = new List<(int Start, int End, RecognizedWord Word)>();
            var line = new System.Text.StringBuilder();
            foreach (var word in row)
            {
                spans.Add((line.Length, line.Length + word.Text.Length, word));
                line.Append(word.Text).Append(' ');
            }
            foreach (Match match in Sensitive.Matches(line.ToString()))
            {
                var hits = spans.Where(s => s.End > match.Index && s.Start < match.Index + match.Length).Select(s => s.Word).ToArray();
                var pad = Math.Max(3, hits.Max(w => w.Height) / 4);
                var x = Math.Max(0, hits.Min(w => w.X) - pad);
                var y = Math.Max(0, hits.Min(w => w.Y) - pad);
                var right = Math.Min(width, hits.Max(w => w.X + w.Width) + pad);
                var bottom = Math.Min(height, hits.Max(w => w.Y + w.Height) + pad);
                if (right > x && bottom > y) areas.Add(new Int32Rect(x, y, right - x, bottom - y));
            }
        }
        return areas;
    }

    internal static BitmapSource Mask(BitmapSource source, IEnumerable<Int32Rect> areas)
    {
        var output = new WriteableBitmap(source.Format == PixelFormats.Bgra32 || source.Format == PixelFormats.Pbgra32
            ? source : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0));
        foreach (var area in areas)
        {
            var row = new int[area.Width];
            Array.Fill(row, unchecked((int)0xff000000));
            for (int y = area.Y; y < area.Y + area.Height; y++)
                output.WritePixels(new Int32Rect(area.X, y, area.Width, 1), row, area.Width * 4, 0);
        }
        output.Freeze();
        return output;
    }
}
