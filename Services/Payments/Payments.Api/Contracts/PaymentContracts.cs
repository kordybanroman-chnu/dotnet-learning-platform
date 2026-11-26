using System.ComponentModel.DataAnnotations;

namespace Payments.Api.Contracts;

public sealed class ProcessPaymentRequest
{
    [Range(1, long.MaxValue)]
    public long EnrollmentId { get; set; }

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    [Required, StringLength(3, MinimumLength = 3)]
    public string Currency { get; set; } = "UAH";
}

public sealed class RefundPaymentRequest
{
    [Required]
    public string PaymentId { get; set; } = "";

    [Range(0.01, double.MaxValue)]
    public decimal? Amount { get; set; }
}

public sealed record PaymentDto(
    string Id,
    long EnrollmentId,
    decimal Amount,
    string Currency,
    string Status,
    DateTime CreatedAt,
    DateTime? RefundedAt);
