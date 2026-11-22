using System.Text.Json;
using Microsoft.Playwright;

namespace Pelican.Proxy.PelicanData;

public interface IPaperReceiptPdf
{
    Task<byte[]> CreateAsync(JsonElement operations, CancellationToken cancellationToken);
}

internal sealed class PaperReceiptPdf(ILogger<PaperReceiptPdf> logger) : IPaperReceiptPdf
{
    public async Task<byte[]> CreateAsync(JsonElement operations, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync().WaitAsync(timeout.Token);
            var page = await browser.NewPageAsync(new() { JavaScriptEnabled = false, Offline = true })
                .WaitAsync(timeout.Token);
            await page.SetContentAsync(CreateHtml(operations)).WaitAsync(timeout.Token);
            return await page.PdfAsync(new() { PreferCSSPageSize = true, PrintBackground = true })
                .WaitAsync(timeout.Token);
        }
        catch (Exception error) when (error is PlaywrightException ||
            (error is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogError("PDF generation failed ({ErrorType}).", error.GetType().Name);
            throw new PaperReceiptPdfException(error);
        }
    }

    internal static string CreateHtml(JsonElement operations) => $$"""
        <!doctype html>
        <html lang="ru">
        <head>
          <meta charset="utf-8">
          <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'">
          <title>Прием доклада</title>
          <style>
            @page { size: A4; margin: 16mm; }
            body { margin: 0; overflow-wrap: anywhere; print-color-adjust: exact; }
            .page-break { break-after: page; }
            img { max-height: 250mm; object-fit: contain; }
            table { max-width: 100%; }
            tr { break-inside: avoid; }
          </style>
        </head>
        <body>{{PaperReceiptEmail.RenderDocument(operations)}}</body>
        </html>
        """;
}

internal sealed class PaperReceiptPdfException(Exception error) : Exception("PDF generation failed.", error);
