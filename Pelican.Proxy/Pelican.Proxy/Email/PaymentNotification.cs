namespace Pelican.Proxy.Email;

internal sealed class PaymentNotification
{
    public Guid Id { get; set; }
    public Guid PaperId { get; set; }
    public Guid RefundId { get; set; }
    public string Recipient { get; set; } = "";
    public string Operations { get; set; } = "";
    public DateTime AvailableAt { get; set; }
    public int Attempts { get; set; }
}
