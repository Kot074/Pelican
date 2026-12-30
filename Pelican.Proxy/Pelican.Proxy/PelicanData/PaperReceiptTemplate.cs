using Microsoft.EntityFrameworkCore;

namespace Pelican.Proxy.PelicanData;

public sealed class PaperReceiptTemplate
{
    public const int SharedId = 1;
    public const int PaymentNotificationId = 2;
    public const int CertificateId = 3;
    public const int AgreementId = 4;
    public const int RefundNotificationId = 5;

    private const int ElectronicEditionOffset = 5;

    internal static int ScopedId(int templateId, string kind) =>
        kind == ConferenceKinds.ElectronicEdition ? templateId + ElectronicEditionOffset : templateId;

    internal static Task<PaperReceiptTemplate?> LoadAsync(PelicanDataDbContext database,
        int templateId, string kind, CancellationToken cancellationToken)
    {
        var scopedId = ScopedId(templateId, kind);
        return database.Set<PaperReceiptTemplate>().AsNoTracking()
            .Where(template => template.Id == scopedId || template.Id == templateId)
            .OrderByDescending(template => template.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public int Id { get; set; }
    public string Operations { get; set; } = "[]";
    public string? DocumentOperations { get; set; }
}
