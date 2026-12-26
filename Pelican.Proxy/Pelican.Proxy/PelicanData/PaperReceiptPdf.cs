using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using SkiaSharp;

namespace Pelican.Proxy.PelicanData;

public enum PaperPdfLayout
{
    Receipt,
    Certificate,
    Agreement
}

public interface IPaperReceiptPdf
{
    Task<byte[]> CreateAsync(JsonElement operations, CancellationToken cancellationToken,
        PaperPdfLayout layout = PaperPdfLayout.Receipt);
}

internal sealed class PaperReceiptPdf(ILogger<PaperReceiptPdf> logger) : IPaperReceiptPdf
{
    private const string DefaultFontName = "Times New Roman";
    private const double DefaultFontSize = 12;
    private const double A4WidthMillimeters = 210;
    private const double A4HeightMillimeters = 297;
    private const double MillimetersPerPixel = 25.4 / 96;
    private const double CellPaddingPixels = 5;
    private static readonly Regex UnbrokenText = new(@"[^ \t\r\n]+", RegexOptions.NonBacktracking);

    private static readonly Lazy<bool> FontSetup = new(() =>
    {
        GlobalFontSettings.FontResolver = new ReceiptFonts();
        return true;
    });

    public async Task<byte[]> CreateAsync(JsonElement operations, CancellationToken cancellationToken,
        PaperPdfLayout layout = PaperPdfLayout.Receipt)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(layout == PaperPdfLayout.Receipt ? 10 : 45));
        var token = timeout.Token;
        try
        {
            var input = operations.Clone();
            return await Task.Run(() =>
            {
                EnsureFonts();
                var renderer = new PdfDocumentRenderer { Document = CreateDocument(input, token, layout) };
                token.ThrowIfCancellationRequested();
                renderer.RenderDocument();
                using var pdf = renderer.PdfDocument;
                token.ThrowIfCancellationRequested();
                using var output = new MemoryStream();
                pdf.Save(output, false);
                return output.ToArray();
            }, token).WaitAsync(token);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested || error is not OperationCanceledException)
        {
            logger.LogError("PDF generation failed ({ErrorType}).", error.GetType().Name);
            throw new PaperReceiptPdfException(error);
        }
    }

    internal static void EnsureFonts() => _ = FontSetup.Value;

    internal static Document CreateDocument(JsonElement operations, CancellationToken cancellationToken = default,
        PaperPdfLayout layout = PaperPdfLayout.Receipt, Action<Paragraph, byte[], bool, Unit, Unit>? addInlineImage = null)
    {
        var document = new Document();
        document.Styles["Normal"]!.Font.Name = DefaultFontName;
        document.Styles["Normal"]!.Font.Size = DefaultFontSize;
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.PageWidth = Unit.FromMillimeter(A4WidthMillimeters);
        section.PageSetup.PageHeight = Unit.FromMillimeter(A4HeightMillimeters);
        var margins = PaperPdfMargins.Resolve(operations, layout);
        section.PageSetup.TopMargin = Unit.FromMillimeter(margins.Top);
        section.PageSetup.RightMargin = Unit.FromMillimeter(margins.Right);
        section.PageSetup.BottomMargin = Unit.FromMillimeter(margins.Bottom);
        section.PageSetup.LeftMargin = Unit.FromMillimeter(margins.Left);
        var contentWidth = A4WidthMillimeters - margins.Left - margins.Right;
        var imageHeightLimit = Math.Min(250, A4HeightMillimeters - margins.Top - margins.Bottom);

        var lines = ReadLines(operations, cancellationToken).ToArray();
        var ordered = new PaperReceiptContent.ListNumbering();
        for (var index = 0; index < lines.Length;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = lines[index++];
            if (line.PageBreak)
            {
                section.AddPageBreak();
                ordered = default;
            }
            else if (Attribute(line.Attributes, "table") is not null)
            {
                var start = index - 1;
                while (index < lines.Length && Attribute(lines[index].Attributes, "table") is not null)
                    index++;
                AddTable(section, lines[start..index], contentWidth, imageHeightLimit, cancellationToken, addInlineImage);
                ordered = default;
            }
            else
            {
                AddLine(section.AddParagraph, line, contentWidth, imageHeightLimit, ref ordered, addInlineImage);
            }
        }
        return document;
    }

    private static IEnumerable<Line> ReadLines(JsonElement operations, CancellationToken cancellationToken)
    {
        List<Run> runs = [];
        foreach (var operation in operations.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            operation.TryGetProperty("attributes", out var attributes);
            var insert = operation.GetProperty("insert");
            if (insert.ValueKind == JsonValueKind.String)
            {
                var parts = insert.GetString()!.Split('\n');
                for (var index = 0; index < parts.Length; index++)
                {
                    if (index > 0)
                    {
                        yield return new Line(runs, attributes);
                        runs = [];
                    }
                    if (parts[index].Length > 0)
                        runs.Add(new Run(parts[index], attributes));
                }
            }
            else if (PaperReceiptContent.IsPageBreakOperation(operation))
            {
                if (runs.Count > 0)
                    yield return new Line(runs, default);
                runs = [];
                yield return new Line(runs, default, true);
            }
            else if (PaperReceiptContent.IsLineBreak(insert))
                runs.Add(new Run("", attributes, Break: true));
            else if (insert.TryGetProperty("image", out var image) && PaperReceiptContent.IsSupportedOperation(operation))
                runs.Add(new Run(image.GetString()!, attributes, Image: true));
        }
        if (runs.Count > 0)
            yield return new Line(runs, default);
    }

    private static void AddTable(Section section, Line[] lines, double contentWidth, double imageHeightLimit,
        CancellationToken cancellationToken, Action<Paragraph, byte[], bool, Unit, Unit>? addInlineImage)
    {
        var rows = new List<List<Line>>();
        string? previous = null;
        foreach (var line in lines)
        {
            var rowKey = Attribute(line.Attributes, "table");
            if (rows.Count == 0 || previous != rowKey)
                rows.Add([]);
            rows[^1].Add(line);
            previous = rowKey;
        }

        var table = section.AddTable();
        table.Rows.LeftIndent = Unit.Zero;
        table.LeftPadding = table.RightPadding = Unit.FromMillimeter(CellPaddingPixels * MillimetersPerPixel);
        table.Rows.Alignment = Attribute(lines[0].Attributes, "tableAlignment") switch
        {
            "center" => RowAlignment.Center,
            "right" => RowAlignment.Right,
            _ => RowAlignment.Left
        };
        var count = rows.Max(row => row.Count);
        var widths = Enumerable.Range(0, count).Select(column => rows
            .Where(row => column < row.Count)
            .Select(row => TablePixels(row[column].Attributes, "tableColumnWidth") * MillimetersPerPixel)
            .FirstOrDefault(width => width > 0)).ToArray();
        var unspecified = widths.Count(width => width == 0);
        var fallback = Math.Max(contentWidth - widths.Sum(), contentWidth * unspecified / count) / Math.Max(1, unspecified);
        for (var column = 0; column < count; column++)
            if (widths[column] == 0) widths[column] = fallback;
        var scale = Math.Min(1, contentWidth / widths.Sum());
        foreach (var width in widths)
            table.AddColumn(Unit.FromMillimeter(width * scale));

        var covered = new HashSet<(int Row, int Column)>();
        for (var y = 0; y < rows.Count; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = table.AddRow();
            var height = rows[y].Max(line => TablePixels(line.Attributes, "tableRowHeight"));
            if (height > 0)
                row.Height = Unit.FromPoint(height * 0.75);
            for (var x = 0; x < rows[y].Count; x++)
            {
                if (covered.Contains((y, x))) continue;
                var line = rows[y][x];
                var cell = row.Cells[x];
                var colSpan = PaperReceiptContent.CellSpan(Attribute(line.Attributes, "tableColSpan"));
                var rowSpan = PaperReceiptContent.CellSpan(Attribute(line.Attributes, "tableRowSpan"));
                if (y + rowSpan <= rows.Count && x + colSpan <= rows[y].Count)
                {
                    var merge = Enumerable.Range(y, rowSpan)
                        .SelectMany(r => Enumerable.Range(x, colSpan).Select(c => (Row: r, Column: c)))
                        .Skip(1);
                    if (merge.All(p => p.Column < rows[p.Row].Count && !covered.Contains(p) &&
                        rows[p.Row][p.Column].Runs.Count == 0))
                    {
                        covered.UnionWith(merge);
                        cell.MergeRight = colSpan - 1;
                        cell.MergeDown = rowSpan - 1;
                    }
                }
                cell.VerticalAlignment = Attribute(line.Attributes, "tableVerticalAlign") switch
                {
                    "middle" => VerticalAlignment.Center,
                    "bottom" => VerticalAlignment.Bottom,
                    _ => VerticalAlignment.Top
                };
                var border = Attribute(line.Attributes, "tableBorder");
                cell.Borders.Width = border == "transparent" ? 0 : 0.75;
                cell.Borders.Style = border switch
                {
                    "dotted" => BorderStyle.Dot,
                    "dashed" => BorderStyle.DashSmallGap,
                    _ => BorderStyle.Single
                };
                var ordered = new PaperReceiptContent.ListNumbering();
                var cellWidth = widths.Skip(x).Take(cell.MergeRight + 1).Sum() * scale;
                var cellInsets = (2 * CellPaddingPixels + (border == "transparent" ? 0 : 1)) * MillimetersPerPixel;
                AddLine(cell.AddParagraph, line, Math.Max(1, cellWidth - cellInsets), imageHeightLimit, ref ordered, addInlineImage);
            }
        }
    }

    private static void AddLine(Func<Paragraph> add, Line line, double width, double imageHeightLimit,
        ref PaperReceiptContent.ListNumbering ordered, Action<Paragraph, byte[], bool, Unit, Unit>? addInlineImage)
    {
        List<Run> paragraph = [];
        foreach (var run in line.Runs)
        {
            if (!run.Break)
            {
                paragraph.Add(run);
                continue;
            }
            AddParagraph(add(), paragraph, Attribute(run.Attributes, "paragraphAlign") ?? Attribute(line.Attributes, "align"),
                Attribute(run.Attributes, "paragraphList"), Attribute(run.Attributes, "paragraphFirstLineIndent") == "1",
                width, imageHeightLimit, ref ordered, addInlineImage);
            paragraph.Clear();
        }
        var indentAttribute = Attribute(line.Attributes, "table") is null ? "firstLineIndent" : "cellFirstLineIndent";
        AddParagraph(add(), paragraph, Attribute(line.Attributes, "cellAlign") ?? Attribute(line.Attributes, "align"),
            Attribute(line.Attributes, "cellList") ?? Attribute(line.Attributes, "list"),
            Attribute(line.Attributes, indentAttribute) == "1", width, imageHeightLimit, ref ordered, addInlineImage,
            PaperReceiptContent.ListNumber(Attribute(line.Attributes, "listNumber")),
            Attribute(line.Attributes, "listLevel") == "2", line.Attributes);
    }

    private static void AddParagraph(Paragraph paragraph, List<Run> runs, string? alignment, string? list,
        bool firstLineIndented, double width, double imageHeightLimit, ref PaperReceiptContent.ListNumbering ordered,
        Action<Paragraph, byte[], bool, Unit, Unit>? addInlineImage, int? listNumber = null,
        bool nested = false, JsonElement lineAttributes = default)
    {
        if (firstLineIndented)
            paragraph.Format.FirstLineIndent = Unit.FromPoint(DefaultFontSize * 1.5);

        paragraph.Format.Alignment = alignment switch
        {
            "center" => ParagraphAlignment.Center,
            "right" => ParagraphAlignment.Right,
            "justify" => ParagraphAlignment.Justify,
            _ => ParagraphAlignment.Left
        };
        if (list == "ordered")
        {
            if (nested) paragraph.Format.LeftIndent = Unit.FromPoint(DefaultFontSize * 1.5);
            var marker = $"{ordered.Next(listNumber, nested)}.";
            if (PaperReceiptContent.HasListMarkerStyle(lineAttributes))
            {
                var formattedMarker = paragraph.AddFormattedText(marker);
                formattedMarker.Font.Bold = Attribute(lineAttributes, "listMarkerBold") == "1";
                formattedMarker.Font.Italic = Attribute(lineAttributes, "listMarkerItalic") == "1";
                ApplyFont(formattedMarker.Font, Attribute(lineAttributes, "listMarkerFont"),
                    Attribute(lineAttributes, "listMarkerSize"));
                paragraph.AddText(" ");
            }
            else
            {
                paragraph.AddText(marker + " ");
            }
        }
        else
        {
            ordered = default;
            if (list == "bullet") paragraph.AddText("• ");
        }
        foreach (var run in runs)
        {
            var indent = Math.Max(0, paragraph.Format.FirstLineIndent.Millimeter) + paragraph.Format.LeftIndent.Millimeter;
            var availableWidth = Math.Max(1, width - indent);
            if (run.Image)
            {
                AddImage(paragraph, run, availableWidth, imageHeightLimit, addInlineImage);
                continue;
            }
            var link = Attribute(run.Attributes, "link");
            var text = Uri.TryCreate(link, UriKind.Absolute, out var uri) &&
                uri.Scheme is "https" or "http" or "mailto" or "tel" or "sms"
                ? paragraph.AddHyperlink(uri.AbsoluteUri, HyperlinkType.Url).AddFormattedText()
                : paragraph.AddFormattedText();

            text.Font.Bold = Flag(run.Attributes, "bold");
            text.Font.Italic = Flag(run.Attributes, "italic");
            if (Flag(run.Attributes, "underline"))
                text.Font.Underline = Underline.Single;
            ApplyFont(text.Font, Attribute(run.Attributes, "font"), Attribute(run.Attributes, "size"));
            if (Attribute(run.Attributes, "color") is { Length: 7 } color && color[0] == '#' &&
                uint.TryParse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                text.Font.Color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            AddWrappedText(text, run.Text, Unit.FromMillimeter(availableWidth).Point);
        }
    }

    private static void ApplyFont(Font font, string? family, string? size)
    {
        font.Name = family switch
        {
            "arial" => "Arial",
            "georgia" => "Georgia",
            "verdana" => "Verdana",
            "courier" => "Courier New",
            _ => DefaultFontName
        };
        if (size is not null && size.EndsWith("pt", StringComparison.Ordinal) &&
            int.TryParse(size.AsSpan(0, size.Length - 2), out var points) && points is >= 8 and <= 72)
            font.Size = points;
    }

    private static void AddWrappedText(FormattedText target, string text, double availablePoints)
    {
        var size = target.Font.Size.IsEmpty ? DefaultFontSize : target.Font.Size.Point;
        var start = 0;
        XFont? font = null;
        using var measure = new LazyMeasure();
        foreach (Match word in UnbrokenText.Matches(text))
        {
            if (word.Length * size * 2 <= availablePoints)
                continue;
            if (font is null)
            {
                _ = FontSetup.Value;
                var style = (target.Font.Bold ? XFontStyleEx.Bold : XFontStyleEx.Regular) |
                    (target.Font.Italic ? XFontStyleEx.Italic : XFontStyleEx.Regular);
                font = new XFont(target.Font.Name, size, style);
            }
            var graphics = measure.Graphics;
            if (graphics.MeasureString(word.Value, font).Width <= availablePoints)
                continue;

            var elements = StringInfo.GetTextElementEnumerator(word.Value);
            var lineWidth = 0.0;
            while (elements.MoveNext())
            {
                var elementWidth = graphics.MeasureString(elements.GetTextElement(), font).Width;
                if (lineWidth > 0 && lineWidth + elementWidth > availablePoints)
                {
                    var end = word.Index + elements.ElementIndex;
                    target.AddText(text[start..end]);
                    target.AddLineBreak();
                    start = end;
                    lineWidth = 0;
                }
                lineWidth += elementWidth;
            }
        }
        if (start < text.Length)
            target.AddText(text[start..]);
    }

    private sealed class LazyMeasure : IDisposable
    {
        private XGraphics? graphics;

        public XGraphics Graphics => graphics ??=
            XGraphics.CreateMeasureContext(new XSize(1, 1), XGraphicsUnit.Point, XPageDirection.Downwards);

        public void Dispose() => graphics?.Dispose();
    }

    private static void AddImage(Paragraph paragraph, Run run, double width, double heightLimit,
        Action<Paragraph, byte[], bool, Unit, Unit>? addInlineImage)
    {
        var comma = run.Text.IndexOf(',');
        var bytes = Convert.FromBase64String(run.Text[(comma + 1)..]);
        using var codec = SKCodec.Create(new SKMemoryStream(bytes)) ?? throw new InvalidDataException("Invalid receipt image.");
        var info = codec.Info;
        if ((long)info.Width * info.Height > 32_000_000)
            throw new InvalidDataException("Receipt image dimensions are too large.");
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png))
        {
            using var bitmap = SKBitmap.Decode(codec) ?? throw new InvalidDataException("Invalid receipt image.");
            using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            bytes = png.ToArray();
        }
        var requestedWidth = Pixels(run.Attributes, "width");
        var requestedHeight = Pixels(run.Attributes, "height");
        double pixelWidth = requestedWidth > 0 ? requestedWidth : info.Width;
        if (requestedHeight > 0)
        {
            var widthFromHeight = requestedHeight * (double)info.Width / info.Height;
            pixelWidth = requestedWidth > 0 ? Math.Min(pixelWidth, widthFromHeight) : widthFromHeight;
        }
        var imageWidth = Unit.FromMillimeter(Math.Min(width,
            Math.Min(pixelWidth * MillimetersPerPixel, heightLimit * info.Width / info.Height)));
        if (addInlineImage is not null)
        {
            var imageHeight = Unit.FromPoint(imageWidth.Point * info.Height / info.Width);
            addInlineImage(paragraph, bytes, codec.EncodedFormat == SKEncodedImageFormat.Jpeg, imageWidth, imageHeight);
            return;
        }

        var image = paragraph.AddImage("base64:" + Convert.ToBase64String(bytes));
        image.Width = imageWidth;
        image.LockAspectRatio = true;
    }

    private static string? Attribute(JsonElement attributes, string name) =>
        attributes.ValueKind == JsonValueKind.Object && attributes.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Flag(JsonElement attributes, string name) =>
        attributes.ValueKind == JsonValueKind.Object && attributes.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.True;

    private static int Pixels(JsonElement attributes, string name) =>
        attributes.ValueKind == JsonValueKind.Object && attributes.TryGetProperty(name, out var value) &&
        int.TryParse(value.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var pixels)
            ? pixels : 0;

    private static int TablePixels(JsonElement attributes, string name) =>
        attributes.ValueKind == JsonValueKind.Object && attributes.TryGetProperty(name, out var value)
            ? PaperReceiptContent.TableDimension(value) ?? 0
            : 0;

    private sealed record Run(string Text, JsonElement Attributes, bool Break = false, bool Image = false);
    private sealed record Line(List<Run> Runs, JsonElement Attributes, bool PageBreak = false);

    private sealed class ReceiptFonts : IFontResolver
    {
        private static readonly string[] Styles = ["Regular", "Bold", "Italic", "BoldItalic"];

        private static readonly IReadOnlyDictionary<string, string[]> Files =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                ["Arial"] = ["arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf"],
                ["Georgia"] = ["georgia.ttf", "georgiab.ttf", "georgiai.ttf", "georgiaz.ttf"],
                [DefaultFontName] = ["times.ttf", "timesbd.ttf", "timesi.ttf", "timesbi.ttf"],
                ["Verdana"] = ["verdana.ttf", "verdanab.ttf", "verdanai.ttf", "verdanaz.ttf"],
                ["Courier New"] = ["cour.ttf", "courbd.ttf", "couri.ttf", "courbi.ttf"]
            };

        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic)
        {
            var style = (bold ? 1 : 0) + (italic ? 2 : 0);
            var file = Files[familyName][style];
            var customDirectory = Environment.GetEnvironmentVariable("PELICAN_PDF_FONTS_DIR");
            if (!string.IsNullOrWhiteSpace(customDirectory))
                return new FontResolverInfo(Path.Combine(customDirectory, file));

            if (OperatingSystem.IsWindows())
                return new FontResolverInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), file));

            const string linuxFonts = "/usr/share/fonts/truetype";
            var microsoftPath = Path.Combine(linuxFonts, "msttcorefonts", file);
            if (File.Exists(microsoftPath))
                return new FontResolverInfo(microsoftPath);

            var liberationFamily = familyName.ToUpperInvariant() switch
            {
                "COURIER NEW" => "LiberationMono",
                "GEORGIA" or "TIMES NEW ROMAN" => "LiberationSerif",
                _ => "LiberationSans"
            };
            var liberationFile = $"{liberationFamily}-{Styles[style]}.ttf";
            var liberationPath = Path.Combine(linuxFonts, "liberation", liberationFile);
            return new FontResolverInfo(File.Exists(liberationPath)
                ? liberationPath
                : Path.Combine(linuxFonts, "liberation2", liberationFile));
        }

        public byte[] GetFont(string faceName) => File.ReadAllBytes(faceName);
    }
}

internal sealed class PaperReceiptPdfException(Exception error) : Exception("PDF generation failed.", error);
