using Microsoft.AspNetCore.Mvc;
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using HotelRestaurant.Core.Entities;
using HotelRestaurant.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;

namespace HotelRestaurant.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PaymentsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public PaymentsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("booking/{bookingId}")]
        public async Task<IActionResult> GetByBooking(int bookingId)
        {
            var hotelId = GetActionHotelId();
            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before viewing payments." });

            var payments = await _context.Payments
                .AsNoTracking()
                .Where(payment => payment.HotelId == hotelId.Value && payment.BookingId == bookingId)
                .Select(p => new {
                    p.Id,
                    p.ReceiptNo,
                    p.PaymentDate,
                    p.Amount,
                    PaymentMode = p.Method.ToString(),
                    p.Remarks,
                    p.InvoiceId
                }).ToListAsync();

            return Ok(payments);
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] PaymentDto dto, CancellationToken cancellationToken)
        {
            if (dto == null) return BadRequest("Invalid payload");
            if (!ModelState.IsValid) return BadRequest(ModelState);
            if (!dto.BookingId.HasValue) return BadRequest("BookingId is required.");

            var hotelId = GetActionHotelId();
            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before recording a payment." });

            var booking = await _context.Bookings
                .FirstOrDefaultAsync(candidate =>
                    candidate.Id == dto.BookingId.Value && candidate.HotelId == hotelId.Value,
                    cancellationToken);
            if (booking == null) return NotFound($"Booking {dto.BookingId.Value} not found.");

            Invoice? invoice;
            if (dto.InvoiceId.HasValue)
            {
                invoice = await _context.Invoices
                    .FirstOrDefaultAsync(candidate =>
                        candidate.Id == dto.InvoiceId.Value &&
                        candidate.BookingId == booking.Id &&
                        candidate.HotelId == hotelId.Value,
                        cancellationToken);
                if (invoice == null)
                    return BadRequest(new { message = "The invoice must belong to the selected booking and property." });
            }
            else
            {
                invoice = await _context.Invoices
                    .Where(candidate => candidate.BookingId == booking.Id && candidate.HotelId == hotelId.Value)
                    .OrderByDescending(i => i.Id)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            var payment = new Payment
            {
                HotelId = hotelId.Value,
                BookingId = dto.BookingId.Value,
                InvoiceId = invoice?.Id,
                ReceiptNo = string.IsNullOrWhiteSpace(dto.ReceiptNo) ? GenerateReceiptNumber(dto.BookingId.Value) : dto.ReceiptNo!.Trim(),
                PaymentDate = dto.PaymentDate ?? DateTime.UtcNow,
                Amount = dto.Amount,
                Remarks = dto.Remarks?.Trim() ?? string.Empty,
                Method = Enum.TryParse<PaymentMethod>(dto.PaymentMode, true, out var pm) ? pm : PaymentMethod.Cash
            };

            if (invoice != null && payment.Amount > invoice.DueAmount)
                return BadRequest(new { message = "Payment cannot exceed the invoice's outstanding due." });

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            _context.Payments.Add(payment);
            if (invoice != null)
            {
                invoice.PaidAmount += payment.Amount;
                invoice.DueAmount = Math.Max(0, invoice.Total - invoice.PaidAmount);
                invoice.PaymentStatus = invoice.DueAmount == 0
                    ? PaymentStatus.Paid
                    : PaymentStatus.PartiallyPaid;
            }

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Ok(new { success = true, id = payment.Id, receiptNo = payment.ReceiptNo });
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var hotelId = GetActionHotelId();
            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before deleting a payment." });

            var payment = await _context.Payments.FirstOrDefaultAsync(
                candidate => candidate.Id == id && candidate.HotelId == hotelId.Value,
                cancellationToken);
            if (payment == null) return NotFound();

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            if (payment.InvoiceId.HasValue)
            {
                var invoice = await _context.Invoices.FirstOrDefaultAsync(
                    candidate => candidate.Id == payment.InvoiceId.Value && candidate.HotelId == hotelId.Value,
                    cancellationToken);
                if (invoice != null)
                {
                    invoice.PaidAmount = Math.Max(0, invoice.PaidAmount - payment.Amount);
                    invoice.DueAmount = Math.Max(0, invoice.Total - invoice.PaidAmount);
                    invoice.PaymentStatus = invoice.DueAmount == 0
                        ? PaymentStatus.Paid
                        : invoice.PaidAmount > 0 ? PaymentStatus.PartiallyPaid : PaymentStatus.Unpaid;
                }
            }

            _context.Payments.Remove(payment);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Ok(new { success = true });
        }

        private int? GetActionHotelId()
        {
            if (User.IsInRole("SuperAdmin") &&
                string.Equals(
                    User.FindFirst("can_view_all_hotels")?.Value,
                    "true",
                    StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(Request.Headers["X-Hotel-Id"].FirstOrDefault(), out var selectedHotelId)
                    && selectedHotelId > 0
                    ? selectedHotelId
                    : null;
            }

            return int.TryParse(User.FindFirst("hotel_id")?.Value, out var assignedHotelId) && assignedHotelId > 0
                ? assignedHotelId
                : null;
        }

        private static string GenerateReceiptNumber(int bookingId)
        {
            return $"REC-{DateTime.UtcNow:yyyyMMddHHmmss}-{bookingId}-{new Random().Next(100, 999)}";
        }
    }

    public class PaymentDto
    {
        [Required]
        public int? BookingId { get; set; }

        public int? InvoiceId { get; set; }

        public string? ReceiptNo { get; set; }

        public DateTime? PaymentDate { get; set; }

        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero.")]
        public decimal Amount { get; set; }

        [Required]
        [StringLength(50, MinimumLength = 1)]
        public string? PaymentMode { get; set; }

        public string? Remarks { get; set; }
    }
}
