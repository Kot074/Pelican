using System.IO.Compression;
using System.Text.Json;
using MigraDoc.DocumentObjectModel;
using MigraDoc.RtfRendering;

namespace Pelican.Proxy.PelicanData;

internal static class PaperReceiptWord
{
    internal const string ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    internal static byte[] Create(JsonElement operations, PaperPdfLayout layout, CancellationToken cancellationToken)
    {
        var images = new Dictionary<string, string>();
        var document = PaperReceiptPdf.CreateDocument(operations, cancellationToken, layout, AddImage);
        var rtf = new RtfDocumentRenderer().RenderToString(document, "");
        foreach (var (marker, picture) in images)
            rtf = rtf.Replace(marker, picture, StringComparison.Ordinal);

        using var output = new MemoryStream();
        using (var package = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(package, "[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="rtf" ContentType="application/rtf"/>
                  <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
                </Types>
                """);
            Write(package, "_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="document" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
                </Relationships>
                """);
            Write(package, "word/document.xml", """
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"
                            xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <w:body>
                    <w:altChunk r:id="content">
                      <w:altChunkPr><w:matchSrc w:val="true"/></w:altChunkPr>
                    </w:altChunk>
                  </w:body>
                </w:document>
                """);
            Write(package, "word/_rels/document.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="content" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/aFChunk" Target="content.rtf"/>
                </Relationships>
                """);

            // Word imports this part as editable content when opening the document.
            Write(package, "word/content.rtf", rtf);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return output.ToArray();

        void AddImage(Paragraph paragraph, byte[] bytes, bool jpeg, Unit width, Unit height)
        {
            var marker = Guid.NewGuid().ToString("N");
            var format = jpeg ? "jpegblip" : "pngblip";
            var size = FormattableString.Invariant($@"\picwgoal{Math.Round(width.Point * 20)}\pichgoal{Math.Round(height.Point * 20)}");
            images.Add(marker, "{\\pict\\" + format + size + " " + Convert.ToHexString(bytes) + "}");
            paragraph.AddText(marker);
        }
    }

    private static void Write(ZipArchive package, string path, string value)
    {
        using var writer = new StreamWriter(package.CreateEntry(path).Open());
        writer.Write(value);
    }
}
