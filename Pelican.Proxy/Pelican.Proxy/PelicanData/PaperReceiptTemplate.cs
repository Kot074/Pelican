namespace Pelican.Proxy.PelicanData;

public sealed class PaperReceiptTemplate
{
    public const int SharedId = 1;
    public const int PaymentNotificationId = 2;
    public const int CertificateId = 3;
    public const int AgreementId = 4;
    public const int RefundNotificationId = 5;

    public int Id { get; set; }
    public string Operations { get; set; } = "[]";
    public string? DocumentOperations { get; set; }
}
