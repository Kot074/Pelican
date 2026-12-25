using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using MimeKit;
using MimeKit.Utils;

namespace Pelican.Proxy.PelicanData;

internal static class PaperReceiptEmail
{
    internal static bool HasContent(JsonElement operations) => operations.EnumerateArray().Any(operation =>
    {
        var insert = operation.GetProperty("insert");
        return insert.ValueKind == JsonValueKind.String
            ? !string.IsNullOrWhiteSpace(insert.GetString())
            : insert.TryGetProperty("image", out _);
    });

    internal static MimeEntity CreateBody(JsonElement operations, byte[]? pdf = null,
        IReadOnlyList<(string Name, byte[] Data, ContentType ContentType)>? files = null)
    {
        var body = new BodyBuilder();
        body.HtmlBody = RenderHtml(operations, body);
        if (pdf is not null)
            body.Attachments.Add("Прием доклада.pdf", pdf, new ContentType("application", "pdf"));
        if (files is not null)
            foreach (var (name, data, contentType) in files)
                body.Attachments.Add(name, data, contentType);
        return body.ToMessageBody();
    }

    internal static string RenderDocument(JsonElement operations) => RenderHtml(operations, body: null);

    private static string RenderHtml(JsonElement operations, BodyBuilder? body)
    {
        var lines = ReadLines(operations, body).ToArray();
        var html = new StringBuilder("<div lang=\"ru\" style=\"font-family:Arial,sans-serif;font-size:12pt\">");
        for (var index = 0; index < lines.Length;)
        {
            var line = lines[index];
            if (line.PageBreak)
            {
                html.Append("<div class=\"page-break\"></div>");
                index++;
            }
            else if (line.Row is not null)
            {
                var end = index + 1;
                while (end < lines.Length && lines[end].Row is not null) end++;
                AppendTable(html, lines.AsSpan(index, end - index));
                index = end;
            }
            else if (line.ListTag is not null)
            {
                index += AppendList(html, lines.AsSpan(index));
            }
            else
            {
                AppendLine(html, "p", line, "margin:0;");
                index++;
            }
        }
        return html.Append("</div>").ToString();
    }

    private static IEnumerable<ReceiptLine> ReadLines(JsonElement operations, BodyBuilder? body)
    {
        var line = new StringBuilder();
        var paragraphs = new List<ReceiptLine>();
        foreach (var operation in operations.EnumerateArray())
        {
            operation.TryGetProperty("attributes", out var attributes);
            var insert = operation.GetProperty("insert");
            if (insert.ValueKind != JsonValueKind.String)
            {
                if (PaperReceiptContent.IsLineBreak(insert))
                {
                    paragraphs.Add(new ReceiptLine(line.ToString(), attributes,
                        Alignment: Attribute(attributes, "paragraphAlign"), List: Attribute(attributes, "paragraphList"),
                        FirstLineIndented: Attribute(attributes, "paragraphFirstLineIndent") == "1"));
                    line.Clear();
                }
                else if (insert.TryGetProperty("image", out var image) && PaperReceiptContent.IsSupportedOperation(operation))
                    line.Append(RenderImage(body, image.GetString()!, attributes));
                else if (body is null && PaperReceiptContent.IsPageBreakOperation(operation))
                {
                    if (line.Length > 0 || paragraphs.Count > 0) yield return FinishLine(default);
                    yield return new ReceiptLine("", default, PageBreak: true);
                }
                continue;
            }

            var parts = insert.GetString()!.Split('\n');
            for (var index = 0; index < parts.Length; index++)
            {
                if (index > 0)
                {
                    yield return FinishLine(attributes);
                }
                if (parts[index].Length > 0)
                    line.Append(RenderText(parts[index], attributes));
            }
        }
        if (line.Length > 0 || paragraphs.Count > 0) yield return FinishLine(default);

        ReceiptLine FinishLine(JsonElement attributes)
        {
            var content = line.ToString();
            line.Clear();
            var cellAlign = Attribute(attributes, "cellAlign");
            var cellList = Attribute(attributes, "cellList");
            var cellIndented = Attribute(attributes, "cellFirstLineIndent") == "1";
            ReceiptLine[]? cellParagraphs = null;
            if (Attribute(attributes, "table") is not null && (cellAlign is not null || cellList is not null || cellIndented ||
                paragraphs.Any(paragraph => paragraph.Alignment is not null || paragraph.List is not null || paragraph.FirstLineIndented)))
            {
                cellParagraphs =
                [
                    .. paragraphs,
                    new ReceiptLine(content, default, Alignment: cellAlign, List: cellList, FirstLineIndented: cellIndented)
                ];
                var legacyAlign = Attribute(attributes, "align");
                for (var index = 0; index < cellParagraphs.Length; index++)
                    cellParagraphs[index] = cellParagraphs[index] with
                    {
                        Alignment = cellParagraphs[index].Alignment ?? legacyAlign
                    };
            }
            if (paragraphs.Count > 0)
                content = string.Join("<br>", paragraphs.Select(paragraph => paragraph.Content)) + "<br>" + content;
            paragraphs.Clear();
            return new ReceiptLine(content, attributes, Paragraphs: cellParagraphs,
                FirstLineIndented: Attribute(attributes, "firstLineIndent") == "1");
        }
    }

    private static int AppendList(StringBuilder html, ReadOnlySpan<ReceiptLine> lines)
    {
        var tag = lines[0].ListTag!;
        html.Append('<').Append(tag).Append('>');
        var numbering = new PaperReceiptContent.ListNumbering();
        var count = 0;
        do
        {
            var line = lines[count];
            if (tag != "ol")
            {
                AppendLine(html, "li", line);
                count++;
                continue;
            }

            var orphan = line.IsNestedListItem;
            var start = orphan ? count : count + 1;
            count = start;
            while (count < lines.Length && lines[count].IsNestedListItem) count++;
            var children = lines[start..count];
            var marker = numbering.Next(orphan ? null : line.ExplicitListNumber, false);
            if (orphan)
            {
                html.Append("<li style=\"list-style-type:none;\">");
                AppendNestedList(html, children, numbering);
                html.Append("</li>");
            }
            else
            {
                AppendLine(html, "li", line, marker: line.HasMarkerStyle ? marker : null,
                    children: children, numbering: numbering);
            }
        }
        while (count < lines.Length && lines[count].Row is null && lines[count].ListTag == tag);
        html.Append("</").Append(tag).Append('>');
        return count;
    }

    private static void AppendNestedList(StringBuilder html, ReadOnlySpan<ReceiptLine> children,
        PaperReceiptContent.ListNumbering numbering)
    {
        if (children.IsEmpty) return;
        html.Append("<ol style=\"padding-left:1.5em;list-style-type:none;\">");
        foreach (var child in children)
            AppendLine(html, "li", child, marker: numbering.Next(child.ExplicitListNumber, true));
        html.Append("</ol>");
    }

    private static void AppendTable(StringBuilder html, ReadOnlySpan<ReceiptLine> lines)
    {
        var tableWidth = "100%";
        foreach (var line in lines)
        {
            if (line.ColumnWidth is null) continue;
            tableWidth = "auto";
            break;
        }
        var (alignment, margins) = Attribute(lines[0].Attributes, "tableAlignment") switch
        {
            "center" => (" align=\"center\"", ";float:none;margin-left:auto;margin-right:auto"),
            "right" => (" align=\"right\"", ";float:none;margin-left:auto;margin-right:0"),
            _ => ("", "")
        };
        html.Append("<table cellspacing=\"0\" cellpadding=\"0\"").Append(alignment)
            .Append(" style=\"border-collapse:separate;border-spacing:0;width:").Append(tableWidth).Append(margins).Append("\"><tbody>");
        var rowStarts = new List<int> { 0 };
        for (var index = 1; index < lines.Length; index++)
        {
            if (lines[index].Row != lines[index - 1].Row) rowStarts.Add(index);
        }
        rowStarts.Add(lines.Length);

        var covered = new HashSet<int>();
        for (var row = 0; row < rowStarts.Count - 1; row++)
        {
            var height = 0;
            var hasMergedCells = false;
            for (var index = rowStarts[row]; index < rowStarts[row + 1]; index++)
            {
                height = Math.Max(height, lines[index].RowHeight ?? 0);
                hasMergedCells |= covered.Contains(index) || lines[index].RowSpan > 1;
            }
            if (hasMergedCells && height > 0) html.Append("<tr style=\"height:").Append(height).Append("px;\">");
            else html.Append("<tr>");
            for (var index = rowStarts[row]; index < rowStarts[row + 1]; index++)
            {
                if (covered.Contains(index)) continue;
                var line = lines[index];
                var column = index - rowStarts[row];
                var columns = line.ColumnSpan;
                var rows = line.RowSpan;
                if ((columns > 1 || rows > 1) &&
                    !TryCoverCells(lines, rowStarts, covered, row, column, rows, columns))
                    columns = rows = 1;

                var style = $"padding:2px 5px;vertical-align:{line.VerticalAlignment};border:{line.Border};";
                if (columns > 1)
                {
                    var width = SumColumnWidths(lines.Slice(index, columns));
                    if (width > 0) style += $"width:{width}px;";
                }
                AppendLine(html, "td", line, style, columns, rows);
            }
            html.Append("</tr>");
        }
        html.Append("</tbody></table>");
    }

    private static bool TryCoverCells(ReadOnlySpan<ReceiptLine> lines, List<int> rowStarts, HashSet<int> covered,
        int row, int column, int rows, int columns)
    {
        if (row + rows >= rowStarts.Count) return false;
        var anchor = rowStarts[row] + column;
        for (var y = row; y < row + rows; y++)
        {
            var first = rowStarts[y] + column;
            if (first + columns > rowStarts[y + 1]) return false;
            for (var index = first; index < first + columns; index++)
            {
                if (index != anchor && (covered.Contains(index) || lines[index].Content.Length != 0)) return false;
            }
        }
        for (var y = row; y < row + rows; y++)
        {
            var first = rowStarts[y] + column;
            for (var index = first; index < first + columns; index++)
            {
                if (index != anchor) covered.Add(index);
            }
        }
        return true;
    }

    private static int SumColumnWidths(ReadOnlySpan<ReceiptLine> cells)
    {
        var total = 0;
        foreach (var cell in cells)
        {
            if (cell.ColumnWidth is not { } width) return 0;
            total += width;
        }
        return total;
    }

    private static void AppendLine(StringBuilder html, string tag, ReceiptLine line, string style = "",
        int columns = 1, int rows = 1, string? marker = null, ReadOnlySpan<ReceiptLine> children = default,
        PaperReceiptContent.ListNumbering numbering = default)
    {
        html.Append('<').Append(tag);
        if (tag == "li" && line.ListTag == "ol" && !line.IsNestedListItem && line.ExplicitListNumber is { } number)
            html.Append(" value=\"").Append(number).Append('"');
        if (columns > 1) html.Append(" colspan=\"").Append(columns).Append('"');
        if (rows > 1) html.Append(" rowspan=\"").Append(rows).Append('"');
        html.Append(" style=\"white-space:pre-wrap;").Append(style);
        if (marker is not null && !line.IsNestedListItem) html.Append("list-style-type:none;");
        if (tag == "td")
        {
            if (columns == 1 && line.ColumnWidth is { } width)
                html.Append("width:").Append(width).Append("px;");
            if (line.RowHeight is { } height)
                html.Append("height:").Append(height).Append("px;");
        }
        var alignment = line.Alignment ?? Attribute(line.Attributes, "align");
        if (line.Paragraphs is null && alignment is ("center" or "right" or "justify" or "left") and var align)
        {
            html.Append("text-align:").Append(align).Append(';');
            if (align == "justify") html.Append("text-align-last:start;hyphens:auto;overflow-wrap:anywhere;");
        }
        if (line.FirstLineIndented) html.Append("text-indent:1.5em;");
        html.Append("\">");
        if (marker is not null)
        {
            if (line.HasMarkerStyle) html.Append(RenderText(marker + ".", line.Attributes, listMarker: true)).Append(' ');
            else html.Append(marker).Append(". ");
        }
        if (line.Paragraphs is { } paragraphs)
        {
            for (var index = 0; index < paragraphs.Length;)
            {
                if (paragraphs[index].ListTag is null) AppendLine(html, "p", paragraphs[index++], "margin:0;");
                else index += AppendList(html, paragraphs.AsSpan(index));
            }
        }
        else
        {
            html.Append(line.Content);
            if (line.Content.Length == 0 || line.Content.EndsWith("<br>", StringComparison.Ordinal)) html.Append("<br>");
        }
        AppendNestedList(html, children, numbering);
        html.Append("</").Append(tag).Append('>');
    }

    private static string RenderText(string text, JsonElement attributes, bool listMarker = false)
    {
        var value = WebUtility.HtmlEncode(text);
        if (listMarker ? Attribute(attributes, "listMarkerBold") == "1" : Enabled(attributes, "bold"))
            value = $"<strong>{value}</strong>";
        if (listMarker ? Attribute(attributes, "listMarkerItalic") == "1" : Enabled(attributes, "italic"))
            value = $"<em>{value}</em>";
        if (!listMarker && Enabled(attributes, "underline")) value = $"<u>{value}</u>";

        var style = new StringBuilder();
        var font = Attribute(attributes, listMarker ? "listMarkerFont" : "font") switch
        {
            "arial" => "Arial,sans-serif",
            "georgia" => "Georgia,serif",
            "times" => "'Times New Roman',serif",
            "verdana" => "Verdana,sans-serif",
            "courier" => "'Courier New',monospace",
            _ => null
        };
        if (font is not null) style.Append("font-family:").Append(font).Append(';');
        if (Attribute(attributes, listMarker ? "listMarkerSize" : "size") is { } size && size.EndsWith("pt", StringComparison.Ordinal) &&
            int.TryParse(size.AsSpan(0, size.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var points)
            && points is >= 8 and <= 72)
            style.Append("font-size:").Append(points).Append("pt;");
        if (!listMarker && Attribute(attributes, "color") is { Length: 7 } color && color[0] == '#' &&
            uint.TryParse(color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _))
            style.Append("color:").Append(color).Append(';');
        if (style.Length > 0) value = $"<span style=\"{style}\">{value}</span>";

        if (!listMarker && Uri.TryCreate(Attribute(attributes, "link"), UriKind.Absolute, out var url) &&
            url.Scheme is "https" or "http" or "mailto" or "tel" or "sms")
            value = $"<a href=\"{WebUtility.HtmlEncode(url.AbsoluteUri)}\">{value}</a>";
        return value;
    }

    private static string RenderImage(BodyBuilder? body, string image, JsonElement attributes)
    {
        var source = image;
        if (body is not null)
        {
            var subtype = image[11..image.IndexOf(';')];
            var data = Convert.FromBase64String(image[(image.IndexOf(',') + 1)..]);
            var resource = body.LinkedResources.Add($"image-{body.LinkedResources.Count + 1}.{subtype}",
                data, new ContentType("image", subtype));
            resource.ContentId = MimeUtils.GenerateMessageId();
            source = $"cid:{resource.ContentId}";
        }

        var alt = WebUtility.HtmlEncode(Attribute(attributes, "alt") ?? "");
        return $"<img src=\"{WebUtility.HtmlEncode(source)}\" alt=\"{alt}\"{Dimension(attributes, "width")}{Dimension(attributes, "height")}" +
            " style=\"max-width:100%\">";
    }

    private static string Dimension(JsonElement attributes, string name) =>
        attributes.ValueKind == JsonValueKind.Object && attributes.TryGetProperty(name, out var value) &&
        int.TryParse(value.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var pixels) &&
        pixels > 0 ? $" {name}=\"{pixels}\"" : "";

    private static string? Attribute(JsonElement attributes, string name) =>
        attributes.ValueKind == JsonValueKind.Object && attributes.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Enabled(JsonElement attributes, string name) =>
        attributes.ValueKind == JsonValueKind.Object && attributes.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.True;

    private sealed record ReceiptLine(string Content, JsonElement Attributes, bool PageBreak = false,
        string? Alignment = null, string? List = null, ReceiptLine[]? Paragraphs = null, bool FirstLineIndented = false)
    {
        internal string? Row => Attribute(Attributes, "table");
        internal int? ColumnWidth => CellDimension("tableColumnWidth");
        internal int? RowHeight => CellDimension("tableRowHeight");
        internal int ColumnSpan => PaperReceiptContent.CellSpan(Attribute(Attributes, "tableColSpan"));
        internal int RowSpan => PaperReceiptContent.CellSpan(Attribute(Attributes, "tableRowSpan"));
        internal string VerticalAlignment => Attribute(Attributes, "tableVerticalAlign") switch
        {
            "middle" => "middle",
            "bottom" => "bottom",
            _ => "top"
        };

        private int? CellDimension(string name) =>
            Attributes.ValueKind == JsonValueKind.Object && Attributes.TryGetProperty(name, out var value)
                ? PaperReceiptContent.TableDimension(value) : null;

        internal int? ExplicitListNumber => PaperReceiptContent.ListNumber(Attribute(Attributes, "listNumber"));
        internal bool HasMarkerStyle => PaperReceiptContent.HasListMarkerStyle(Attributes);
        internal bool IsNestedListItem => Row is null && ListTag == "ol" && Attribute(Attributes, "listLevel") == "2";

        internal string? ListTag => (List ?? Attribute(Attributes, "list")) switch
        {
            "ordered" => "ol",
            "bullet" => "ul",
            _ => null
        };
        internal string Border => Attribute(Attributes, "tableBorder") switch
        {
            "transparent" => "1px solid transparent",
            "dotted" => "1px dotted #000",
            "dashed" => "1px dashed #000",
            _ => "1px solid #000"
        };
    }
}
