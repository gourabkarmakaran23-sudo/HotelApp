using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using HotelRestaurant.Core.Entities;
using HotelRestaurant.Application.DTOs;
using HotelRestaurant.Core.Interfaces;
using System.Threading.Tasks;
using System;
using Microsoft.EntityFrameworkCore;
using HotelRestaurant.Application.Services.Interfaces;
using HotelRestaurant.Application.DTOs.Reservation;
using HotelRestaurant.Application.DTOs.CheckOut;
using HotelRestaurant.Infrastructure.Data;

namespace HotelRestaurant.Api.Controllers
{
    [ApiController]
    // HARDCODE THE ROUTE STRING DIRECTLY - DO NOT USE [controller] Token
    [Route("api/bookings")]
    [Authorize]
    public class BookingsController : ControllerBase
    {
        private readonly IUnitOfWork _unitOfWork;

        private readonly IReservationService _reservationService;
        private readonly AppDbContext _context;

        public BookingsController(
            IUnitOfWork unitOfWork,
            IReservationService reservationService,
            AppDbContext context)
        {
            _unitOfWork = unitOfWork;
            _reservationService = reservationService;
            _context = context;
        }

        private static string NormalizePhone(string? phone)
        {
            return new string((phone ?? string.Empty).Where(char.IsDigit).ToArray());
        }

        #region GetCheckInList 
        [HttpGet("checkin-list")]
        public async Task<IActionResult> GetCheckInList([FromQuery] string? searchTerm)
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before viewing the check-in list." });

            var data = await _reservationService.GetCheckInListAsync(searchTerm);

            return Ok(data);
        }
        #endregion
        #region Create Reservation (Clean SOLID approach)
        [HttpPost("")]
        public async Task<IActionResult> CreateBooking([FromBody] CreateBookingDto dto)
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before creating a booking." });

            try
            {
                var result = await _reservationService.CreateBookingAsync(dto);
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Internal Database Error processing stay: {ex.Message}");
            }
        }

        [Authorize]
        [HttpGet("search-guests")]
        public async Task<IActionResult> SearchGuests(
            [FromQuery] string? mobile,
            [FromQuery] string? firstName,
            [FromQuery] string? lastName,
            [FromQuery] string? email)
        {
            if (User.IsInRole("SuperAdmin") &&
                string.Equals(User.FindFirst("can_view_all_hotels")?.Value, "true", StringComparison.OrdinalIgnoreCase) &&
                (!int.TryParse(Request.Headers["X-Hotel-Id"].FirstOrDefault(), out var requiredHotelId) || requiredHotelId <= 0))
            {
                return BadRequest(new { message = "Select a property before searching for customers." });
            }

            int? hotelId = null;
            if (User.IsInRole("SuperAdmin") &&
                string.Equals(User.FindFirst("can_view_all_hotels")?.Value, "true", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(Request.Headers["X-Hotel-Id"].FirstOrDefault(), out var selectedHotelId)
                    && selectedHotelId > 0)
                    hotelId = selectedHotelId;
            }
            else if (int.TryParse(User.FindFirst("hotel_id")?.Value, out var assignedHotelId)
                && assignedHotelId > 0)
            {
                hotelId = assignedHotelId;
            }

            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before searching for customers." });

            var normalizedMobile = NormalizePhone(mobile);
            var firstNameFilter = (firstName ?? string.Empty).Trim();
            var lastNameFilter = (lastName ?? string.Empty).Trim();
            var emailFilter = (email ?? string.Empty).Trim();

            var guests = await _unitOfWork.Guests.GetAllQueryable()
                .Where(g => g.HotelId == hotelId.Value)
                .Include(g => g.Bookings.Where(b =>
                    b.HotelId == hotelId.Value &&
                    (b.Status == BookingStatus.CheckedOut || b.Status == BookingStatus.Completed)))
                    .ThenInclude(b => b.ReservationRooms)
                .ToListAsync();

            var matches = guests
                .Where(g =>
                    (string.IsNullOrEmpty(normalizedMobile) ||
                        NormalizePhone(g.Phone).Contains(normalizedMobile, StringComparison.Ordinal)) &&
                    (string.IsNullOrEmpty(firstNameFilter) ||
                        g.FirstName.Contains(firstNameFilter, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrEmpty(lastNameFilter) ||
                        g.LastName.Contains(lastNameFilter, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrEmpty(emailFilter) ||
                        g.Email.Contains(emailFilter, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(g => g.Id)
                .Take(25)
                .Select(g =>
                {
                    var visits = g.Bookings
                        .OrderByDescending(b => b.BookingDate)
                        .Select(b => new
                        {
                            bookingNumber = b.BookingNumber,
                            bookingDate = b.BookingDate,
                            checkIn = b.ReservationRooms.OrderBy(r => r.CheckInDate).Select(r => (DateTime?)r.CheckInDate).FirstOrDefault(),
                            checkOut = b.ReservationRooms.OrderByDescending(r => r.CheckOutDate).Select(r => (DateTime?)r.CheckOutDate).FirstOrDefault()
                        })
                        .ToList();

                    return new
                    {
                        title = g.Title,
                        firstName = g.FirstName,
                        lastName = g.LastName,
                        mobile = g.Phone,
                        address = g.Address,
                        email = g.Email,
                        gstin = g.Gstin,
                        nationality = g.Nationality,
                        visitCount = visits.Count,
                        visits
                    };
                })
                .ToList();

            return Ok(matches);
        }

        [Authorize]
        [HttpGet("guest-by-mobile")]
        public async Task<IActionResult> GetGuestByMobile([FromQuery] string mobile)
        {
            var normalizedMobile = new string((mobile ?? string.Empty).Where(char.IsDigit).ToArray());
            if (normalizedMobile.Length < 7)
                return BadRequest(new { message = "Enter a valid mobile number." });

            var canViewAllHotels = string.Equals(
                User.FindFirst("can_view_all_hotels")?.Value,
                "true",
                StringComparison.OrdinalIgnoreCase);
            int? hotelId = null;
            if (User.IsInRole("SuperAdmin") && canViewAllHotels)
            {
                if (int.TryParse(Request.Headers["X-Hotel-Id"].FirstOrDefault(), out var selectedHotelId)
                    && selectedHotelId > 0)
                {
                    hotelId = selectedHotelId;
                }
            }
            else if (int.TryParse(User.FindFirst("hotel_id")?.Value, out var assignedHotelId)
                && assignedHotelId > 0)
            {
                hotelId = assignedHotelId;
            }

            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before searching for a guest." });

            var guests = await _unitOfWork.Guests.GetAllQueryable()
                .Where(g => g.HotelId == hotelId.Value)
                .Include(g => g.Bookings.Where(b =>
                    b.HotelId == hotelId.Value &&
                    (b.Status == BookingStatus.CheckedOut || b.Status == BookingStatus.Completed)))
                    .ThenInclude(b => b.ReservationRooms)
                .ToListAsync();

            var matchingGuests = guests
                .Where(g =>
                {
                    var guestMobile = NormalizePhone(g.Phone);
                    return guestMobile.Length >= 7 &&
                        (guestMobile == normalizedMobile ||
                        guestMobile.EndsWith(normalizedMobile, StringComparison.Ordinal) ||
                        normalizedMobile.EndsWith(guestMobile, StringComparison.Ordinal));
                })
                .ToList();

            var guest = matchingGuests
                .OrderByDescending(g => NormalizePhone(g.Phone) == normalizedMobile)
                .ThenByDescending(g => g.Id)
                .FirstOrDefault();
            var visits = matchingGuests
                .SelectMany(g => g.Bookings)
                .OrderByDescending(b => b.BookingDate)
                .Select(b => new
                {
                    bookingNumber = b.BookingNumber,
                    bookingDate = b.BookingDate,
                    checkIn = b.ReservationRooms.OrderBy(r => r.CheckInDate).Select(r => (DateTime?)r.CheckInDate).FirstOrDefault(),
                    checkOut = b.ReservationRooms.OrderByDescending(r => r.CheckOutDate).Select(r => (DateTime?)r.CheckOutDate).FirstOrDefault()
                })
                .ToList();

            if (guest == null)
                return Ok(new { found = false, visitCount = 0, visits = Array.Empty<object>() });

            return Ok(new
            {
                found = true,
                title = guest.Title,
                firstName = guest.FirstName,
                lastName = guest.LastName,
                mobile = guest.Phone,
                address = guest.Address,
                email = guest.Email,
                gstin = guest.Gstin,
                nationality = guest.Nationality,
                visitCount = visits.Count,
                visits
            });
        }
        #endregion

        [Authorize]
        [HttpGet("operations")]
        public async Task<IActionResult> GetOperationBookings(
            [FromQuery] string screen,
            CancellationToken cancellationToken)
        {
            var hotelId = GetActionHotelId();
            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before viewing reservation operations." });

            var operation = (screen ?? string.Empty).Trim().ToLowerInvariant();
            var bookingsQuery = _context.Bookings
                .AsNoTracking()
                .Where(booking => booking.HotelId == hotelId.Value);

            bookingsQuery = operation switch
            {
                "cancel" => bookingsQuery.Where(booking =>
                    booking.Status == BookingStatus.Pending || booking.Status == BookingStatus.Confirmed),
                "extended-checkout" => bookingsQuery.Where(booking => booking.Status == BookingStatus.CheckedIn),
                "due-transfer" => bookingsQuery.Where(booking => booking.Status != BookingStatus.Cancelled),
                _ => bookingsQuery
            };

            if (operation is not ("cancel" or "extended-checkout" or "due-transfer"))
                return BadRequest(new { message = "Choose a supported reservation operation." });

            var bookings = await bookingsQuery
                .OrderByDescending(booking => booking.CreatedAt)
                .Select(booking => new
                {
                    booking.Id,
                    booking.BookingNumber,
                    booking.TotalAmount,
                    booking.Status,
                    Name = booking.Guest == null
                        ? "Unknown Guest"
                        : booking.Guest.FirstName + " " + booking.Guest.LastName,
                    RoomNo = booking.ReservationRooms
                        .OrderBy(room => room.CheckInDate)
                        .Select(room => room.Room == null ? null : room.Room.RoomNumber)
                        .FirstOrDefault(),
                    CheckIn = booking.ReservationRooms
                        .OrderBy(room => room.CheckInDate)
                        .Select(room => (DateTime?)room.CheckInDate)
                        .FirstOrDefault(),
                    CheckOut = booking.ReservationRooms
                        .OrderByDescending(room => room.CheckOutDate)
                        .Select(room => (DateTime?)room.CheckOutDate)
                        .FirstOrDefault(),
                    PaymentStatus = booking.Invoices
                        .OrderByDescending(invoice => invoice.Id)
                        .Select(invoice => (PaymentStatus?)invoice.PaymentStatus)
                        .FirstOrDefault(),
                    DueAmount = booking.Invoices
                        .OrderByDescending(invoice => invoice.Id)
                        .Select(invoice => (decimal?)invoice.DueAmount)
                        .FirstOrDefault(),
                    PaidAmount = booking.Invoices
                        .OrderByDescending(invoice => invoice.Id)
                        .Select(invoice => (decimal?)invoice.PaidAmount)
                        .FirstOrDefault()
                })
                .ToListAsync(cancellationToken);

            return Ok(bookings.Select(booking => new
            {
                id = booking.Id,
                bookingNumber = booking.BookingNumber,
                name = booking.Name,
                guestName = booking.Name,
                roomNo = booking.RoomNo ?? string.Empty,
                checkIn = booking.CheckIn,
                checkOut = booking.CheckOut,
                bookingStatus = booking.Status.ToString(),
                paymentStatus = booking.PaymentStatus?.ToString() ?? "Unpaid",
                amount = booking.TotalAmount,
                dueAmount = booking.DueAmount ?? Math.Max(0, booking.TotalAmount - (booking.PaidAmount ?? 0m))
            }));
        }

        #region GetAllBookings

        [HttpGet]
        public async Task<IActionResult> GetAllBookings()
        {
            try
            {
                if (!GetActionHotelId().HasValue)
                    return BadRequest(new { message = "Select a property before viewing bookings." });

                var bookings = await _unitOfWork.Bookings
                    .GetAllQueryable()

                    .Include(b => b.Guest)

                    .Include(b => b.ReservationRooms)
                        .ThenInclude(rr => rr.Room)
                            .ThenInclude(r => r.RoomTypes)

                    .Include(b => b.Invoices)

                    .OrderByDescending(b => b.CreatedAt)

                    .ToListAsync();

                var result = bookings.Select(b =>
                {
                    var firstRoom = b.ReservationRooms.FirstOrDefault();

                    var invoice = b.Invoices.FirstOrDefault();

                    return new
                    {
                        id = b.Id,

                        bookingNumber = b.BookingNumber,

                        bookingDate = b.BookingDate
                            .ToString("yyyy-MM-dd"),

                        roomType = string.Join(", ",
                        b.ReservationRooms
                         .Select(rr => rr.Room.RoomTypes.Name)),
                        //roomType = firstRoom?.Room?.RoomTypes?.Name ?? "N/A",

                        roomNo = string.Join(", ",
                            b.ReservationRooms
                                .Select(x => x.Room?.RoomNumber)
                                .Where(x => !string.IsNullOrEmpty(x))),

                        mealPlan = string.Join(", ",
                            b.ReservationRooms
                                .Select(x => x.MealPlan)
                                .Where(x => !string.IsNullOrEmpty(x))),

                        pax = string.Join(", ",
                            b.ReservationRooms
                                .Select(x => x.Pax)),

                        name = b.Guest != null
                            ? $"{b.Guest.FirstName} {b.Guest.LastName}"
                            : "Unknown Guest",

                        mobile = b.Guest?.Phone ?? string.Empty,

                        guestName = b.Guest != null
                            ? $"{b.Guest.FirstName} {b.Guest.LastName}"
                            : "Unknown Guest",

                        guestPhone = b.Guest?.Phone ?? string.Empty,

                        checkIn = firstRoom != null
                            ? firstRoom.CheckInDate
                                .ToString("yyyy-MM-ddTHH:mm:ss")
                            : "",

                        checkOut = firstRoom != null
                            ? firstRoom.CheckOutDate
                                .ToString("yyyy-MM-ddTHH:mm:ss")
                            : "",

                        paymentStatus = invoice != null
                            ? invoice.PaymentStatus.ToString()
                            : "Unpaid",

                        amount = b.TotalAmount,
                        dueAmount = invoice?.DueAmount ?? Math.Max(0, b.TotalAmount - (invoice?.PaidAmount ?? 0m)),

                        bookingStatus = b.Status.ToString()
                    };
                });

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500,
                    $"Internal Server Error: {ex.Message}");
            }
        }

        #endregion

        [HttpGet("report")]
        public async Task<IActionResult> GetBookingReport(CancellationToken cancellationToken)
        {
            var canViewAllHotels = User.IsInRole("SuperAdmin") &&
                string.Equals(
                    User.FindFirst("can_view_all_hotels")?.Value,
                    "true",
                    StringComparison.OrdinalIgnoreCase);
            int? hotelId = null;

            if (canViewAllHotels)
            {
                var selectedHotelHeader = Request.Headers["X-Hotel-Id"].FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(selectedHotelHeader))
                {
                    if (!int.TryParse(selectedHotelHeader, out var selectedHotelId) || selectedHotelId <= 0)
                        return BadRequest(new { message = "The selected property is invalid." });

                    hotelId = selectedHotelId;
                }
            }
            else if (int.TryParse(User.FindFirst("hotel_id")?.Value, out var assignedHotelId)
                && assignedHotelId > 0)
            {
                hotelId = assignedHotelId;
            }
            else
            {
                return BadRequest(new { message = "Select a property before viewing the booking report." });
            }

            var bookingsQuery = _context.Bookings
                .AsNoTracking()
                .Where(booking => !booking.IsDeleted);

            if (hotelId.HasValue)
                bookingsQuery = bookingsQuery.Where(booking => booking.HotelId == hotelId.Value);

            if (canViewAllHotels)
            {
                var selectedCompanyHeader = Request.Headers["X-Company-Id"].FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(selectedCompanyHeader))
                {
                    if (!int.TryParse(selectedCompanyHeader, out var selectedCompanyId) || selectedCompanyId <= 0)
                        return BadRequest(new { message = "The selected company is invalid." });

                    bookingsQuery = bookingsQuery.Where(booking =>
                        booking.Hotel != null && booking.Hotel.CompanyId == selectedCompanyId);
                }
            }

            var bookings = await bookingsQuery
                .Include(booking => booking.Hotel)
                .Include(booking => booking.Guest)
                .Include(booking => booking.ReservationRooms.Where(room => !room.IsDeleted))
                    .ThenInclude(room => room.Room)
                        .ThenInclude(room => room!.RoomTypes)
                .Include(booking => booking.Invoices.Where(invoice => !invoice.IsDeleted))
                .OrderByDescending(booking => booking.CreatedAt)
                .ToListAsync(cancellationToken);

            var reportRows = bookings.Select(booking =>
            {
                var rooms = booking.ReservationRooms
                    .Where(room => room.HotelId == booking.HotelId && !room.IsDeleted)
                    .OrderBy(room => room.CheckInDate)
                    .ToArray();
                var firstRoom = rooms.FirstOrDefault();
                var lastRoom = rooms.OrderByDescending(room => room.CheckOutDate).FirstOrDefault();
                var invoice = booking.Invoices
                    .Where(candidate => candidate.HotelId == booking.HotelId && !candidate.IsDeleted)
                    .OrderByDescending(candidate => candidate.Id)
                    .FirstOrDefault();

                return new
                {
                    id = booking.Id,
                    hotelName = booking.Hotel?.Name ?? string.Empty,
                    bookingNumber = booking.BookingNumber,
                    bookingDate = booking.BookingDate.ToString("yyyy-MM-dd"),
                    roomType = string.Join(", ", rooms
                        .Select(room => room.Room?.RoomTypes?.Name ?? string.Empty)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct()),
                    roomNumber = string.Join(", ", rooms
                        .Select(room => room.Room?.RoomNumber ?? string.Empty)
                        .Where(number => !string.IsNullOrWhiteSpace(number))),
                    checkInDate = firstRoom?.CheckInDate.ToString("yyyy-MM-dd") ?? string.Empty,
                    checkOutDate = lastRoom?.CheckOutDate.ToString("yyyy-MM-dd") ?? string.Empty,
                    paxDetails = string.Join(", ", rooms.Select(room =>
                        string.IsNullOrWhiteSpace(room.Pax)
                            ? $"{room.Adults}A + {room.Children}C"
                            : room.Pax)),
                    mealPlan = string.Join(", ", rooms
                        .Select(room => room.MealPlan)
                        .Where(mealPlan => !string.IsNullOrWhiteSpace(mealPlan))
                        .Distinct()),
                    customerName = booking.Guest == null
                        ? "Unknown Guest"
                        : $"{booking.Guest.FirstName} {booking.Guest.LastName}".Trim(),
                    customerPhone = booking.Guest?.Phone ?? string.Empty,
                    bookingStatus = booking.Status.ToString(),
                    paymentStatus = invoice?.PaymentStatus.ToString() ?? "Unpaid",
                    subtotal = invoice?.Subtotal ?? booking.TotalAmount,
                    gstTax = invoice?.Tax ?? 0m,
                    totalPayment = invoice?.Total ?? booking.TotalAmount
                };
            });

            return Ok(reportRows);
        }

        #region Upcoming CheckIns

        [HttpGet("upcoming-checkins")]
        public async Task<IActionResult> GetUpcomingCheckIns()
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before viewing upcoming check-ins." });

            var result =
                await _reservationService
                    .GetUpcomingCheckInsAsync();

            return Ok(result);
        }

        #endregion

        #region Check In Booking
        [HttpPost("{id}/checkin")]
        public async Task<IActionResult> CheckInBooking(int id)
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before checking in a booking." });

            try
            {
                var success = await _reservationService.CheckInBookingAsync(id);

                if (!success)
                    return NotFound($"Booking with ID {id} was not found or cannot be checked in.");

                return Ok(new { success = true, message = "Booking checked in successfully." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Internal Server Error while checking in booking: {ex.Message}");
            }
        }
        #endregion

        #region Check Out Booking
        [HttpPost("{id}/checkout")]
        public async Task<IActionResult> CheckOutBooking(int id, [FromBody] CheckOutBookingDto dto)
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before checking out a booking." });

            try
            {
                var success = await _reservationService.CheckOutBookingAsync(
                    id,
                    dto.PaymentMode,
                    dto.Subtotal,
                    dto.AdditionalCharges,
                    dto.AdjustmentAmount);

                if (!success)
                    return NotFound($"Booking with ID {id} was not found or cannot be checked out.");

                return Ok(new { success = true, message = "Booking checked out successfully." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Internal Server Error while checking out booking: {ex.Message}");
            }
        }
        #endregion

        [HttpPost("{id}/extend-checkout")]
        public async Task<IActionResult> ExtendCheckout(
            int id,
            [FromBody] ExtendCheckoutRequest request,
            CancellationToken cancellationToken)
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before extending checkout." });

            try
            {
                var charge = await _reservationService.ExtendCheckoutAsync(
                    id,
                    request.NewCheckOut,
                    cancellationToken);
                if (charge == null) return NotFound();
                return Ok(new { success = true, extensionCharge = charge });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost("{id:int}/cancel")]
        public async Task<IActionResult> CancelBooking(int id, CancellationToken cancellationToken)
        {
            var hotelId = GetActionHotelId();
            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before cancelling a booking." });

            var booking = await _context.Bookings
                .Include(candidate => candidate.ReservationRooms)
                .FirstOrDefaultAsync(candidate => candidate.Id == id && candidate.HotelId == hotelId.Value, cancellationToken);
            if (booking == null) return NotFound();
            if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.Confirmed)
                return Conflict(new { message = "Only pending or confirmed bookings can be cancelled." });

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            booking.Status = BookingStatus.Cancelled;
            foreach (var reservationRoom in booking.ReservationRooms)
            {
                reservationRoom.Status = BookingStatus.Cancelled;
            }

            var roomIds = booking.ReservationRooms.Select(reservationRoom => reservationRoom.RoomId).Distinct().ToArray();
            var reservedRooms = await _context.Rooms
                .Where(room => roomIds.Contains(room.Id) && room.Status == RoomStatus.Reserved)
                .ToListAsync(cancellationToken);
            foreach (var room in reservedRooms)
            {
                var hasOtherActiveReservation = await _context.ReservationRooms.AnyAsync(reservationRoom =>
                    reservationRoom.RoomId == room.Id &&
                    reservationRoom.BookingId != booking.Id &&
                    (reservationRoom.Status == BookingStatus.Pending || reservationRoom.Status == BookingStatus.Confirmed ||
                     reservationRoom.Status == BookingStatus.CheckedIn) &&
                    reservationRoom.CheckOutDate > DateTime.UtcNow, cancellationToken);
                if (!hasOtherActiveReservation) room.Status = RoomStatus.Available;
            }

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Ok(new { success = true, message = $"Booking {booking.BookingNumber} was cancelled." });
        }

        [Authorize]
        [HttpGet("due-transfers")]
        public async Task<IActionResult> GetDueTransfers(CancellationToken cancellationToken)
        {
            var hotelId = GetActionHotelId();
            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before viewing due transfers." });

            var transfers = await _context.BookingDueTransfers
                .Where(transfer => transfer.HotelId == hotelId.Value)
                .OrderByDescending(transfer => transfer.CreatedAt)
                .Take(100)
                .Select(transfer => new
                {
                    transfer.Id,
                    bookingNumber = transfer.SourceBooking == null ? string.Empty : transfer.SourceBooking.BookingNumber,
                    targetBookingNumber = transfer.TargetBooking == null ? string.Empty : transfer.TargetBooking.BookingNumber,
                    transfer.Amount,
                    transfer.Remarks,
                    transfer.CreatedAt
                })
                .ToListAsync(cancellationToken);

            return Ok(transfers);
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost("due-transfers")]
        public async Task<IActionResult> TransferDue(
            [FromBody] BookingDueTransferRequest request,
            CancellationToken cancellationToken)
        {
            if (request.SourceBookingId <= 0 || request.TargetBookingId <= 0 ||
                request.SourceBookingId == request.TargetBookingId || request.Amount <= 0 ||
                request.Amount != decimal.Round(request.Amount, 2))
                return BadRequest(new { message = "Choose two different bookings and an amount with at most two decimal places." });

            var hotelId = GetActionHotelId();
            if (!hotelId.HasValue)
                return BadRequest(new { message = "Select a property before transferring a booking due." });

            var sourceBooking = await _context.Bookings
                .FirstOrDefaultAsync(booking => booking.Id == request.SourceBookingId &&
                    booking.HotelId == hotelId.Value && booking.Status != BookingStatus.Cancelled, cancellationToken);
            var targetBooking = await _context.Bookings
                .FirstOrDefaultAsync(booking => booking.Id == request.TargetBookingId &&
                    booking.HotelId == hotelId.Value && booking.Status != BookingStatus.Cancelled, cancellationToken);
            if (sourceBooking == null || targetBooking == null)
                return NotFound(new { message = "Both bookings must belong to the selected property and be active." });

            var sourceInvoice = await _context.Invoices
                .Where(invoice => invoice.BookingId == sourceBooking.Id && invoice.HotelId == hotelId.Value)
                .OrderByDescending(invoice => invoice.Id)
                .FirstOrDefaultAsync(cancellationToken);
            var targetInvoice = await _context.Invoices
                .Where(invoice => invoice.BookingId == targetBooking.Id && invoice.HotelId == hotelId.Value)
                .OrderByDescending(invoice => invoice.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (sourceInvoice == null || targetInvoice == null)
                return BadRequest(new { message = "Both bookings need an invoice before a due can be transferred." });
            if (request.Amount > sourceInvoice.DueAmount)
                return BadRequest(new { message = "The transfer amount cannot exceed the source booking's outstanding due." });

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            sourceInvoice.Total -= request.Amount;
            sourceInvoice.DueAmount -= request.Amount;
            targetInvoice.Total += request.Amount;
            targetInvoice.DueAmount += request.Amount;
            sourceInvoice.PaymentStatus = sourceInvoice.DueAmount == 0
                ? PaymentStatus.Paid
                : sourceInvoice.PaidAmount > 0 ? PaymentStatus.PartiallyPaid : PaymentStatus.Unpaid;
            targetInvoice.PaymentStatus = targetInvoice.DueAmount == 0
                ? PaymentStatus.Paid
                : targetInvoice.PaidAmount > 0 ? PaymentStatus.PartiallyPaid : PaymentStatus.Unpaid;

            _context.BookingDueTransfers.Add(new BookingDueTransfer
            {
                HotelId = hotelId.Value,
                SourceBookingId = sourceBooking.Id,
                TargetBookingId = targetBooking.Id,
                Amount = request.Amount,
                Remarks = request.Remarks?.Trim() ?? string.Empty
            });
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                message = $"{request.Amount:0.00} transferred from {sourceBooking.BookingNumber} to {targetBooking.BookingNumber}."
            });
        }

        private int? GetActionHotelId()
        {
            var canViewAllHotels = string.Equals(
                User.FindFirst("can_view_all_hotels")?.Value,
                "true",
                StringComparison.OrdinalIgnoreCase);
            if (User.IsInRole("SuperAdmin") && canViewAllHotels)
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

        #region GetBookingById

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetBookingById(int id)
        {
            if (!GetActionHotelId().HasValue)
                return BadRequest(new { message = "Select a property before viewing a booking." });

            var result =
                await _reservationService
                    .GetBookingByIdAsync(id);

            if (result == null)
                return NotFound("Booking not found.");

            return Ok(result);
        }

        #endregion

        #region Update Specific Room Occupant Companions
        [HttpPut("{id}/occupants")]
        public async Task<IActionResult> UpdateBookingOccupants(int id, [FromBody] List<BookingGuestUpdateDto> guestDtos)
        {
            try
            {
                if (guestDtos == null || guestDtos.Count == 0)
                    return BadRequest("Occupants updates target dataset compilation collection cannot be left empty.");

                var success = await _reservationService.UpdateBookingOccupantsAsync(id, guestDtos);

                if (!success)
                    return NotFound($"Unable to process changes. Target stay identity index #{id} was not tracked inside our registers.");

                return Ok(new { success = true, message = "Occupants listing state collection updated successfully." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Internal Server Tracking exception matching records: {ex.Message}");
            }
        }
        #endregion

    }

    public sealed class BookingDueTransferRequest
    {
        public int SourceBookingId { get; set; }
        public int TargetBookingId { get; set; }
        public decimal Amount { get; set; }
        public string? Remarks { get; set; }
    }
}