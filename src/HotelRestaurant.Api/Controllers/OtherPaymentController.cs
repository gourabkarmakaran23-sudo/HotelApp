using System.Threading.Tasks;
using HotelRestaurant.Application.DTOs.OtherPayment;
using HotelRestaurant.Application.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace HotelRestaurant.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class OtherPaymentController : ControllerBase
    {
        private readonly IOtherPaymentService _invoiceService;

        public OtherPaymentController(IOtherPaymentService invoiceService)
        {
            _invoiceService = invoiceService;
        }

        [HttpGet]
        public async Task<IActionResult> GetInvoices()
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before viewing invoices." });

            var result = await _invoiceService.GetAllInvoicesAsync();
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetInvoice(int id)
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before viewing invoices." });

            var result = await _invoiceService.GetInvoiceByIdAsync(id);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost]
        public async Task<IActionResult> CreateInvoice([FromBody] OtherPaymentInvoiceDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before creating an invoice." });
            
            var generatedId = await _invoiceService.CreateInvoiceAsync(dto);
            return Ok(new { id = generatedId, message = "Other Revenue Invoice Document Saved Successfully!" });
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteInvoice(int id)
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before deleting an invoice." });

            var deleted = await _invoiceService.DeleteInvoiceAsync(id);
            if (!deleted) return NotFound();
            return Ok(true);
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
    }
}