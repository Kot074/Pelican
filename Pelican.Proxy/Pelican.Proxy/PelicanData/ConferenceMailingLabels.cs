using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace Pelican.Proxy.PelicanData;

internal sealed record ConferenceMailingLabel(string Recipient, string Address, string PostalCode)
{
    internal static ConferenceMailingLabel? FromConsumer(ConsumerEntity consumer)
    {
        var address = Join(", ", consumer.Street, Prefix("д.", consumer.HouseNumber),
            Prefix("кв.", consumer.ApartmentNumber), consumer.City, consumer.Region, consumer.Country);
        // A country or postal code alone does not identify a delivery address.
        if (string.IsNullOrWhiteSpace(consumer.City) && string.IsNullOrWhiteSpace(consumer.Street))
            return null;

        var recipient = string.IsNullOrWhiteSpace(consumer.Recipient)
            ? Join(" ", consumer.LastName, consumer.FirstName, consumer.Patronymic)
            : consumer.Recipient.Trim();
        return new(recipient, address, consumer.PostalCode?.Trim() ?? "");
    }

    private static string Join(string separator, params string?[] parts) =>
        string.Join(separator, parts.Select(part => part?.Trim()).Where(part => !string.IsNullOrEmpty(part)));

    private static string? Prefix(string prefix, string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : $"{prefix} {value.Trim()}";
}

internal static class ConferenceMailingLabels
{
    private const int LabelsPerPage = 8;
    private const string DocumentPart = "word/document.xml";
    private static readonly XNamespace Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace Word2010 = "http://schemas.microsoft.com/office/word/2010/wordml";
    private static readonly XNamespace Vml = "urn:schemas-microsoft-com:vml";
    private static readonly XNamespace Office = "urn:schemas-microsoft-com:office:office";

    internal static byte[] Create(IReadOnlyCollection<ConferenceMailingLabel> labels, CancellationToken ct)
    {
        using var source = typeof(ConferenceMailingLabels).Assembly
            .GetManifestResourceStream("ConferenceMailingLabels.docx")!;
        using var template = new ZipArchive(source);
        using var documentStream = template.GetEntry(DocumentPart)!.Open();
        var document = XDocument.Load(documentStream);
        var body = document.Root!.Element(Word + "body")!;
        var table = body.Element(Word + "tbl")!;
        var section = body.Element(Word + "sectPr")!;
        body.RemoveNodes();

        var labelOffset = 0;
        foreach (var sheet in labels.Chunk(LabelsPerPage))
        {
            ct.ThrowIfCancellationRequested();
            var pageTable = new XElement(table);
            var position = 0;
            foreach (var cell in pageTable.Descendants(Word + "tc"))
            {
                if (position < sheet.Length)
                {
                    FillCell(cell, sheet[position], labelOffset + position);
                }
                else
                {
                    // Preserve cell dimensions while leaving the unused label blank.
                    cell.Elements(Word + "p").Elements(Word + "r").Remove();
                }

                position++;
            }

            // Word assigns these editing identifiers when the document is saved.
            pageTable.Descendants().Attributes(Word2010 + "paraId").Remove();
            pageTable.Descendants().Attributes(Word2010 + "anchorId").Remove();
            // The original final paragraph can spill onto a blank page below the 816 pt table.
            // Keep the required paragraph within the space left by the template.
            var endProperties = new XElement(Word + "pPr",
                new XElement(Word + "spacing",
                    new XAttribute(Word + "before", 0), new XAttribute(Word + "after", 0),
                    new XAttribute(Word + "line", 20), new XAttribute(Word + "lineRule", "exact")),
                new XElement(Word + "rPr", new XElement(Word + "sz", new XAttribute(Word + "val", 2))));
            labelOffset += sheet.Length;
            if (labelOffset < labels.Count)
                endProperties.Add(new XElement(section));

            body.Add(pageTable, new XElement(Word + "p", endProperties));
        }

        body.Add(section);
        using var output = new MemoryStream();
        using (var result = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in template.Entries)
            {
                ct.ThrowIfCancellationRequested();
                using var destination = result.CreateEntry(entry.FullName).Open();
                if (entry.FullName == DocumentPart)
                {
                    document.Save(destination, SaveOptions.DisableFormatting);
                }
                else
                {
                    using var original = entry.Open();
                    original.CopyTo(destination);
                }
            }
        }

        return output.ToArray();
    }

    private static void FillCell(XElement cell, ConferenceMailingLabel label, int labelIndex)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Komu"] = label.Recipient,
            ["Kuda"] = label.Address,
            ["Ind"] = label.PostalCode
        };
        foreach (var bookmark in cell.Descendants(Word + "bookmarkStart").ToArray())
        {
            var name = ((string)bookmark.Attribute(Word + "name")!)[..^1];
            var paragraph = bookmark.Parent!;
            var formatting = paragraph.Element(Word + "pPr")!.Element(Word + "rPr")!;
            bookmark.AddBeforeSelf(new XElement(Word + "r", new XElement(formatting),
                new XElement(Word + "t", values[name])));
            bookmark.Remove();
        }

        cell.Descendants(Word + "bookmarkEnd").Remove();

        var shape = cell.Descendants(Vml + "shape").Single();
        var shapeId = "_x0000_s" + (2000 + labelIndex).ToString(CultureInfo.InvariantCulture);
        var shapeNumber = shape.Attribute(Office + "spid");
        if (shapeNumber is null)
            shape.SetAttributeValue("id", shapeId);
        else
            shapeNumber.Value = shapeId;
    }
}
