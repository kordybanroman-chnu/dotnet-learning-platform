using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Payments.Api.Contracts;
using Platform.Authorization;

namespace Payments.Api.Controllers;

[ApiController]
[Route("api/payments")]
[Authorize]
public sealed class PaymentsController : ControllerBase
{
    private static readonly ConcurrentDictionary<string, PaymentDto> Payments = new();

    [HttpGet]
    [Authorize(Policy = "payments:read")]
    [RequirePermission(PlatformPermissions.PaymentsRead)]
    public ActionResult<IReadOnlyList<PaymentDto>> GetAll() =>
        Ok(Payments.Values.OrderByDescending(x => x.CreatedAt).ToList());

    [HttpPost("process")]
    [Authorize(Policy = "payments:process")]
    [RequirePermission(PlatformPermissions.PaymentsProcess)]
    public ActionResult<PaymentDto> Process(ProcessPaymentRequest request)
    {
        var payment = new PaymentDto(
            Guid.NewGuid().ToString("N"),
            request.EnrollmentId,
            request.Amount,
            request.Currency.ToUpperInvariant(),
            "Processed",
            DateTime.UtcNow,
            null);

        Payments[payment.Id] = payment;
        return Created($"/api/payments/{payment.Id}", payment);
    }

    [HttpPost("refund")]
    [Authorize(Policy = "payments:refund")]
    [RequirePermission(PlatformPermissions.PaymentsRefund)]
    public ActionResult<PaymentDto> Refund(RefundPaymentRequest request)
    {
        if (!Payments.TryGetValue(request.PaymentId, out var payment))
            return NotFound();

        var refunded = payment with
        {
            Status = "Refunded",
            Amount = request.Amount ?? payment.Amount,
            RefundedAt = DateTime.UtcNow
        };

        Payments[payment.Id] = refunded;
        return Ok(refunded);
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "payments:read")]
    [RequirePermission(PlatformPermissions.PaymentsRead)]
    public ActionResult<PaymentDto> GetById(string id) =>
        Payments.TryGetValue(id, out var payment) ? Ok(payment) : NotFound();
}
