using Microsoft.AspNetCore.Mvc;
using HotelRestaurant.Core.Entities;
using HotelRestaurant.Application.DTOs;
using HotelRestaurant.Core.Interfaces;
using System.Threading.Tasks;
using System;
using Microsoft.EntityFrameworkCore;
using HotelRestaurant.Application.Services.Interfaces;
using HotelRestaurant.Application.DTOs.Reservation;
using HotelRestaurant.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
namespace HotelRestaurant.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class BookingDocumentsController : ControllerBase
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly AppDbContext _context;
        private readonly string _storageFolder;
        private readonly IReservationService _reservationService;
        private readonly ILogger<BookingDocumentsController> _logger;

        public BookingDocumentsController(
            IUnitOfWork unitOfWork,
            IReservationService reservationService,
            AppDbContext context,
            ILogger<BookingDocumentsController> logger)
        {
            _unitOfWork = unitOfWork;
            _reservationService = reservationService;
            _context = context;
            _logger = logger;

            // Defines a directory named "UploadedDocuments" at your API execution root
            _storageFolder = Path.Combine(Directory.GetCurrentDirectory(), "UploadedDocuments");

            // Create folder automatically if it doesn't exist yet
            if (!Directory.Exists(_storageFolder))
            {
                Directory.CreateDirectory(_storageFolder);
            }
        }

        [Authorize(Roles = "Admin,User,SuperAdmin")]
        [HttpPost("upload")]
        public async Task<IActionResult> UploadDocument([FromForm] BookingDocumentUploadDto dto, CancellationToken cancellationToken)
        {
            if (dto == null || dto.File == null || dto.File.Length == 0)
                return BadRequest(new { message = "No file was attached to the request framework." });

            if (dto.BookingId <= 0)
                return BadRequest(new { message = "A valid Booking reference context must be supplied." });

            var hotelId = GetActionHotelId();
            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before uploading a booking document." });

            var booking = await _context.Bookings.AsNoTracking()
                .FirstOrDefaultAsync(candidate =>
                    candidate.Id == dto.BookingId && candidate.HotelId == hotelId.Value,
                    cancellationToken);
            if (booking == null) return NotFound(new { message = "Booking not found in the selected property." });

            BookingGuest? guestRecord = null;
            if (dto.BookingGuestId.HasValue)
            {
                guestRecord = await _context.BookingGuests
                    .FirstOrDefaultAsync(candidate =>
                        candidate.Id == dto.BookingGuestId.Value &&
                        candidate.BookingId == booking.Id &&
                        candidate.HotelId == hotelId.Value,
                        cancellationToken);
                if (guestRecord == null)
                    return BadRequest(new { message = "Guest must belong to the selected booking and property." });
            }

            try
            {
                string uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(dto.File.FileName)}";
                string targetPhysicalPath = Path.Combine(_storageFolder, uniqueFileName);

                await using (var stream = new FileStream(targetPhysicalPath, FileMode.CreateNew))
                {
                    await dto.File.CopyToAsync(stream, cancellationToken);
                }

                var documentRecord = new BookingDocument
                {
                    HotelId = hotelId.Value,
                    BookingId = dto.BookingId,
                    BookingGuestId = dto.BookingGuestId,
                    FileName = dto.File.FileName,
                    FilePath = Path.Combine("UploadedDocuments", uniqueFileName),
                    UploadedAt = DateTime.UtcNow
                };

                await _unitOfWork.BookingDocuments.AddAsync(documentRecord);
                if (guestRecord != null) guestRecord.IdNumber = "FILE-ATTACHED";
                await _unitOfWork.SaveChangesAsync();

                return Ok(new
                {
                    message = "Document uploaded and logged successfully.",
                    documentId = documentRecord.Id,
                    fileName = dto.File.FileName
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to upload a booking document for booking {BookingId}.", dto.BookingId);
                return StatusCode(500, new { message = "Could not save the booking document." });
            }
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