namespace DojoMaster.Services.Abstractions;

public sealed record WhatsAppBillingMessage(
    string RecipientPhone,
    string TemplateName,
    string StudentName,
    string AmountFormattedBrl,
    string DueDateFormattedBr,
    string? BoletoUrl,
    string? BoletoBarcode,
    string? PixCopyPaste);

public sealed record WhatsAppSendResult(
    bool Success,
    string? ExternalMessageId,
    string? ErrorMessage);

public interface IWhatsAppClient
{
    Task<WhatsAppSendResult> SendBillingTemplateAsync(
        WhatsAppBillingMessage message,
        CancellationToken ct = default);
}
