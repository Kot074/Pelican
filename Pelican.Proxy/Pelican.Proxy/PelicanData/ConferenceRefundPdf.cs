using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;

namespace Pelican.Proxy.PelicanData;

internal static class ConferenceRefundPdf
{
    internal static byte[] Create(IReadOnlyList<ConferenceRefund> rows, CancellationToken ct)
    {
        PaperReceiptPdf.EnsureFonts();
        var document = new Document();
        document.Styles["Normal"]!.Font.Name = "Times New Roman";
        document.Styles["Normal"]!.Font.Size = 8;
        var section = document.AddSection();
        var page = section.PageSetup;
        page.PageFormat = PageFormat.A4;
        page.Orientation = Orientation.Landscape;
        page.LeftMargin = page.RightMargin = Unit.FromMillimeter(10);
        page.TopMargin = page.BottomMargin = Unit.FromMillimeter(12);
        var title = section.AddParagraph("Реестр возвратов");
        title.Format.Font.Size = 15;
        title.Format.SpaceAfter = Unit.FromMillimeter(5);

        var table = section.AddTable();
        table.Borders.Width = Unit.FromPoint(0.35);
        string[] columns = ["Номер", "ФИО", "Характер возврата", "Конференция",
            "Дата отправления", "Дата возврата", "Дата досыла", "Сумма возврата", "Причина возврата", "Статус", "НПИ"];
        int[] widths = [17, 37, 24, 31, 19, 17, 17, 18, 38, 37, 18];
        foreach (var width in widths) table.AddColumn(Unit.FromMillimeter(width));
        var heading = table.AddRow();
        heading.HeadingFormat = true;
        heading.Format.Font.Bold = true;
        heading.Shading.Color = Colors.LightGray;
        for (var index = 0; index < columns.Length; index++) heading.Cells[index].AddParagraph(columns[index]);

        foreach (var item in rows)
        {
            ct.ThrowIfCancellationRequested();
            string?[] values = [item.Number, item.FullName, item.Kind, item.Conference,
                Date(item.DispatchDate), Date(item.RefundDate), Date(item.DeliveryDate),
                item.Amount?.ToString("F2", CultureInfo.GetCultureInfo("ru-RU")), item.OtherReason ?? item.Reason, item.Status, item.Npi];
            var row = table.AddRow();
            for (var index = 0; index < values.Length; index++) row.Cells[index].AddParagraph(values[index] ?? "");
            var sourceKind = item.SourceKind switch
            {
                ConferenceKinds.Conference => "Конференция",
                ConferenceKinds.ElectronicEdition => "Эл. издание",
                _ => "Прочее"
            };
            row.Cells[3].AddParagraph(sourceKind).Format.Font.Italic = true;
        }

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        using var output = new MemoryStream();
        pdf.Save(output, false);
        return output.ToArray();
    }

    private static string? Date(DateTime? date) => date?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
