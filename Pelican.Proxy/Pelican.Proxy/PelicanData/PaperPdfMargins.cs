using System.Text.Json;

namespace Pelican.Proxy.PelicanData;

internal sealed record PaperPdfMargins(int Top, int Right, int Bottom, int Left)
{
    internal static PaperPdfMargins Resolve(JsonElement operations, PaperPdfLayout layout) =>
        operations.GetArrayLength() > 0 && Read(operations[0]) is { } margins ? margins :
        layout == PaperPdfLayout.Certificate ? new(10, 10, 10, 20) : new(16, 16, 16, 16);

    internal static PaperPdfMargins? Read(JsonElement operation)
    {
        if (operation.ValueKind != JsonValueKind.Object || operation.EnumerateObject().Count() != 1 ||
            !operation.TryGetProperty("insert", out var insert) || insert.ValueKind != JsonValueKind.Object ||
            insert.EnumerateObject().Count() != 1 || !insert.TryGetProperty("pageMargins", out var margins) ||
            margins.ValueKind != JsonValueKind.Object || margins.EnumerateObject().Count() != 4)
            return null;

        return ReadSide(margins, "top") is { } top && ReadSide(margins, "right") is { } right &&
            ReadSide(margins, "bottom") is { } bottom && ReadSide(margins, "left") is { } left
            ? new(top, right, bottom, left)
            : null;
    }

    private static int? ReadSide(JsonElement margins, string side) =>
        margins.TryGetProperty(side, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var size) && size is >= 5 and <= 70 ? size : null;
}
