using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MapsterMapper;
using Hotel.Application.DTOs.Reservation;
using HotelRestaurant.Application.Services.Interfaces;
using HotelRestaurant.Core.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using HotelRestaurant.Application.DTOs.Reservation;
using HotelRestaurant.Core.Entities;
using HotelRestaurant.Application.DTOs;

#pragma warning disable CS8602

namespace HotelRestaurant.Application.Services.Implementations
{
    public class ReservationService : IReservationService
    {

        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        private readonly ILogger<ReservationService> _logger;

        public ReservationService(IUnitOfWork unitOfWork, IMapper mapper, ILogger<ReservationService> logger)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _logger = logger;
        }

        #region Create Booking Core Logic (Refactored from Controller)

public async Task<BookingResultDto> CreateBookingAsync(CreateBookingDto dto)
{
    if (dto == null) throw new ArgumentNullException(nameof(dto), "Payload cannot be empty.");

    // 1. Process String Fallbacks
    string validatedFirstName = dto.BillingFirstName.Trim();
    string validatedLastName = dto.BillingLastName.Trim();
    string validatedPhone = NormalizeMobile(dto.BillingMobile);
    if (validatedPhone.Length < 7 || validatedPhone.All(c => c == '0'))
    {
        throw new InvalidOperationException("Enter a valid customer mobile number.");
    }

    if (!dto.SameAsCustomer &&
        (string.IsNullOrWhiteSpace(dto.PrimaryFirstName) ||
         string.IsNullOrWhiteSpace(dto.PrimaryLastName) ||
         string.IsNullOrWhiteSpace(dto.PrimaryMobile)))
    {
        throw new InvalidOperationException("Primary guest details are required when they differ from customer details.");
    }

    var primaryFirstName = dto.SameAsCustomer ? validatedFirstName : dto.PrimaryFirstName.Trim();
    var primaryLastName = dto.SameAsCustomer ? validatedLastName : dto.PrimaryLastName.Trim();
    var primaryPhone = dto.SameAsCustomer ? validatedPhone : NormalizeMobile(dto.PrimaryMobile);

    // 2. Resolve selected rooms and ensure the booking belongs to one hotel.
    if (dto.Rooms == null || dto.Rooms.Count == 0)
    {
        throw new InvalidOperationException("Select at least one room for this booking.");
    }

    var roomsList = await _unitOfWork.Rooms.GetAllAsync();
    var selectedRooms = new List<Room>();
    foreach (var roomDto in dto.Rooms)
    {
        var matches = roomsList
            .Where(room => room.RoomNumber.Trim() == roomDto.RoomNo.Trim()
                && room.RoomTypesId == roomDto.RoomTypeId)
            .ToList();

        if (matches.Count != 1)
        {
            throw new InvalidOperationException(
                matches.Count == 0
                    ? $"Room {roomDto.RoomNo} could not be found."
                    : $"Room {roomDto.RoomNo} is ambiguous. Refresh the room list and try again.");
        }

        selectedRooms.Add(matches[0]);
    }

    if (selectedRooms.Select(room => room.Id).Distinct().Count() != selectedRooms.Count)
    {
        throw new InvalidOperationException("A room can only be selected once per booking.");
    }

    var hotelIds = selectedRooms.Select(room => room.HotelId).Distinct().ToList();
    if (hotelIds.Count != 1 ||
        !await _unitOfWork.Hotels.GetAllQueryable().AnyAsync(hotel => hotel.Id == hotelIds[0]))
    {
        throw new InvalidOperationException("All selected rooms must belong to the same valid hotel.");
    }

    var hotelId = hotelIds[0];

    if (selectedRooms.Any(room =>
        room.Status == RoomStatus.Maintenance ||
        room.Status == RoomStatus.OutOfService ||
        room.Status == RoomStatus.Cleaning))
    {
        throw new InvalidOperationException("A room under maintenance, out of service, or cleaning cannot be booked.");
    }

    // 3. Pre-check Room Availability across all incoming rooms
    // Normalize incoming DTO times to strip arbitrary timezone/kind conversions
    var pIn = new DateTime(dto.CheckIn.Ticks, DateTimeKind.Unspecified);
    var pOut = new DateTime(dto.CheckOut.Ticks, DateTimeKind.Unspecified);

    if (pOut <= pIn)
        throw new InvalidOperationException("Check-out must be later than check-in.");

    if (pIn.Date < DateTime.Today.AddDays(-1))
        throw new InvalidOperationException("Bookings can only be backdated by one calendar day.");

    var alreadyDeparted = pOut < DateTime.Now;
    for (var roomIndex = 0; roomIndex < dto.Rooms.Count; roomIndex++)
    {
        var room = selectedRooms[roomIndex];

        // Fetch active reservations for this room from the DB
        var activeReservations = await _unitOfWork.ReservationRooms.GetAllQueryable()
            .Where(x =>
                x.RoomId == room.Id &&
                x.Status != BookingStatus.Cancelled &&
                x.Status != BookingStatus.NoShow &&
                x.Status != BookingStatus.CheckedOut &&
                x.Status != BookingStatus.Completed)
            .ToListAsync();

        bool alreadyBooked = activeReservations.Any(x =>
        {
            var eIn = new DateTime(x.CheckInDate.Ticks, DateTimeKind.Unspecified);
            var eOut = new DateTime(x.CheckOutDate.Ticks, DateTimeKind.Unspecified);
            return pIn < eOut && eIn < pOut;
        });

        if (alreadyBooked)
        {
            throw new InvalidOperationException($"Room {room.RoomNumber} is already booked for selected dates.");
        }
    }

    // 4. Open explicit Transaction block to isolate persistence operations safely
    using (Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction = await _unitOfWork.BeginTransactionAsync())
    {
        try
        {
            // 4. Create the Primary Guest Account Profile
            var guest = await _unitOfWork.Guests.GetAllQueryable()
                .FirstOrDefaultAsync(g => g.HotelId == hotelId && g.Phone == validatedPhone);

            if (guest == null)
            {
                guest = new Guest
                {
                    HotelId = hotelId,
                    Phone = validatedPhone,
                    NationalId = "PENDING_ID_SCAN",
                    DateOfBirth = new DateTime(1990, 1, 1)
                };
                await _unitOfWork.Guests.AddAsync(guest);
            }

            guest.Title = dto.BillingTitle?.Trim() ?? string.Empty;
            guest.FirstName = validatedFirstName;
            guest.LastName = validatedLastName;
            guest.Phone = validatedPhone;
            guest.Email = dto.Email?.Trim() ?? string.Empty;
            guest.Address = dto.BillingAddress?.Trim() ?? string.Empty;
            guest.Gstin = dto.Gstin?.Trim() ?? string.Empty;
            guest.Nationality = dto.Nationality?.Trim() ?? "Indian";
            await _unitOfWork.SaveChangesAsync();

            // 5. Create Booking Container
            var bookingNumber = $"RES-{DateTime.Now:yyyyMMddHHmmss}";
            var booking = new Booking
            {
                HotelId = hotelId,
                BookingNumber = bookingNumber,
                GuestId = guest.Id,
                BookingDate = DateTime.UtcNow,
                TotalAmount = dto.TotalAmount,
                Status = alreadyDeparted ? BookingStatus.Completed : BookingStatus.Confirmed,
                BookingType = dto.BookingType,
                BookingReference = dto.BookingReference,
                SoldBy = dto.SoldBy,
                ArrivalFrom = dto.ArrivalFrom ?? "",
                CustomerProfile = dto.CustomerProfile ?? "",
                PurposeOfVisit = dto.PurposeOfVisit ?? "",
                Remarks = dto.Remarks ?? ""
            };

            await _unitOfWork.Bookings.AddAsync(booking);
            await _unitOfWork.SaveChangesAsync();

            // 6. Allocate Rooms & Seed Occupant Profiles
            int roomCounter = 0;
            for (var roomIndex = 0; roomIndex < dto.Rooms.Count; roomIndex++)
            {
                var roomDto = dto.Rooms[roomIndex];
                var room = selectedRooms[roomIndex];

                var reservationRoom = new ReservationRoom
                {
                    HotelId = hotelId,
                    BookingId = booking.Id,
                    RoomId = room.Id,
                    CheckInDate = pIn,   
                    CheckOutDate = pOut, 
                    Adults = roomDto.Adults,
                    Children = roomDto.Children,
                    RoomAmount = roomDto.TotalAmount,
                    Status = alreadyDeparted ? BookingStatus.CheckedOut : BookingStatus.Pending,
                    Notes = $"Plan: {roomDto.MealPlan}",
                    Pax = (roomDto.Adults + roomDto.Children).ToString()
                };

                await _unitOfWork.ReservationRooms.AddAsync(reservationRoom);
                if (!alreadyDeparted)
                    room.Status = RoomStatus.Reserved;

                var initialOccupantRow = new BookingGuest
                {
                    BookingId = booking.Id,
                    RoomNo = roomDto.RoomNo.Trim(),
                    Title = dto.SameAsCustomer ? dto.BillingTitle : dto.PrimaryTitle,
                    FirstName = primaryFirstName,
                    LastName = primaryLastName,
                    Mobile = primaryPhone,
                    Gender = "Male",
                    Age = null,
                    IdType = "[Identity Type Redacted]",
                    IdNumber = "",
                    IsPrimary = (roomCounter == 0),
                    UpdatedAt = DateTime.UtcNow
                };
                
                await _unitOfWork.BookingGuests.AddAsync(initialOccupantRow);
                roomCounter++;
            }

            await _unitOfWork.SaveChangesAsync();

            // 7. Create Invoice Logs
            var invoice = new Invoice
            {
                HotelId = hotelId,
                BookingId = booking.Id,
                InvoiceDate = DateTime.UtcNow,
                Subtotal = dto.TotalAmount,
                Tax = dto.TotalAmount * 0.05m,
                Total = dto.TotalAmount * 1.05m,
                PaidAmount = dto.AdvanceAmount,
                DueAmount = (dto.TotalAmount * 1.05m) - dto.AdvanceAmount,
                PaymentStatus = dto.AdvanceAmount >= dto.TotalAmount ? PaymentStatus.Paid : dto.AdvanceAmount > 0 ? PaymentStatus.PartiallyPaid : PaymentStatus.Unpaid
            };

            await _unitOfWork.Invoices.AddAsync(invoice);
            await _unitOfWork.SaveChangesAsync();

            // 8. Handle Optional Advance Payments
            if (dto.AdvanceAmount > 0)
            {
                var payment = new HotelRestaurant.Core.Entities.Payment
                {
                    BookingId = booking.Id,
                    InvoiceId = invoice.Id,
                    HotelId = hotelId,
                    Amount = dto.AdvanceAmount,
                    Method = Enum.TryParse<PaymentMethod>(dto.PaymentMode, out var pm) ? pm : PaymentMethod.Cash,
                    PaymentDate = DateTime.UtcNow,
                    ReceiptNo = $"REC-ADV-{booking.Id}",
                    Remarks = dto.AdvanceRemarks ?? "Advance payment"
                };

                booking.Payments.Add(payment);
                await _unitOfWork.SaveChangesAsync();
            }

            await transaction.CommitAsync();

            return new BookingResultDto
            {
                Success = true,
                BookingId = booking.Id,
                BookingNumber = booking.BookingNumber,
                GuestId = guest.Id,
                InvoiceId = invoice.Id
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create booking for hotel {HotelId}.", hotelId);
            await transaction.RollbackAsync();
            throw;
        }
    }
}

    private static string NormalizeMobile(string? mobile)
    {
        return new string((mobile ?? string.Empty).Where(char.IsDigit).ToArray());
    }

        #endregion

        #region Update Specific Room Occupants List
        public async Task<bool> UpdateBookingOccupantsAsync(int bookingId, List<BookingGuestUpdateDto> guestDtos)
        {
            if (guestDtos == null) return false;

            // 1. Fetch the booking along with its existing guests from the database tracking layers
            var booking = await _unitOfWork.Bookings.GetAllQueryable()
                .Include(b => b.BookingGuests)
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null) return false;

            // Ensure the collection is initialized
            booking.BookingGuests ??= new List<BookingGuest>();

            // 2. Identify which guests to delete: Exist in DB but missing from the incoming DTO request list
            var incomingIds = guestDtos.Where(d => d.Id.HasValue && d.Id.Value > 0).Select(d => d.Id!.Value).ToList();
            var guestsToDelete = booking.BookingGuests.Where(g => !incomingIds.Contains(g.Id)).ToList();

            if (guestsToDelete.Any())
            {
                _unitOfWork.BookingGuests.DeleteRange(guestsToDelete);
            }

            // 3. Process the incoming list loop
            foreach (var dto in guestDtos)
            {
                // Case A: Existing Guest -> Look up the existing tracked record and update it
                if (dto.Id.HasValue && dto.Id.Value > 0)
                {
                    var existingGuest = booking.BookingGuests.FirstOrDefault(g => g.Id == dto.Id.Value);
                    if (existingGuest != null)
                    {
                        existingGuest.RoomNo = dto.RoomNo?.Trim() ?? string.Empty;
                        existingGuest.Title = dto.Title ?? "Mr.";

                        // Note: Ensure your backend property names match your schema mapping (FirstName or GuestFirstName)
                        existingGuest.FirstName = dto.GuestFirstName?.Trim() ?? string.Empty;
                        existingGuest.LastName = dto.GuestLastName?.Trim() ?? string.Empty;

                        existingGuest.Mobile = dto.Mobile?.Trim() ?? string.Empty;
                        existingGuest.Gender = dto.Gender ?? "Male";
                        existingGuest.Age = dto.Age;
                        existingGuest.IdType = dto.IdType ?? "Aadhar Card";

                        // CRITICAL FIX: Only overwrite IdNumber if the incoming DTO provides a new non-empty value.
                        // This prevents your file-upload status tracker from being cleared out when saving names!
                        if (!string.IsNullOrWhiteSpace(dto.IdNumber))
                        {
                            existingGuest.IdNumber = dto.IdNumber.Trim();
                        }

                        existingGuest.UpdatedAt = DateTime.UtcNow;
                    }
                }
                // Case B: New Guest Entry -> Create a fresh database entity row mapping
                else
                {
                    var newOccupant = new BookingGuest
                    {
                        BookingId = bookingId,
                        RoomNo = dto.RoomNo?.Trim() ?? string.Empty,
                        Title = dto.Title ?? "Mr.",
                        FirstName = dto.GuestFirstName?.Trim() ?? string.Empty,
                        LastName = dto.GuestLastName?.Trim() ?? string.Empty,
                        Mobile = dto.Mobile?.Trim() ?? string.Empty,
                        Gender = dto.Gender ?? "Male",
                        Age = dto.Age,
                        IdType = dto.IdType ?? "Aadhar Card",
                        IdNumber = dto.IdNumber?.Trim() ?? string.Empty,
                        UpdatedAt = DateTime.UtcNow
                    };
                    await _unitOfWork.BookingGuests.AddAsync(newOccupant);
                }
            }

            // 4. Commit all tracking updates securely to your permanent relational database storage
            await _unitOfWork.SaveChangesAsync();
            return true;
        }
        #endregion
        #region   CheckIn List N
        public async Task<List<CheckInListDto>>
            GetCheckInListAsync(string? searchTerm = null)
        {
            var bookings =
                await _unitOfWork.Bookings
                .GetAllQueryable()

                .Include(x => x.Guest)

                .Include(x => x.ReservationRooms)
                    .ThenInclude(r => r.Room)
                        .ThenInclude(rt => rt.RoomTypes!)

                .Include(x => x.Invoices)

                .ToListAsync();

            var normalizedSearch = searchTerm?.Trim().ToLowerInvariant();

            return bookings
                .SelectMany(b =>
                    b.ReservationRooms.Select(r => new CheckInListDto
                    {
                        ReservationId = r.Id,

                        BookingId = b.Id,

                        BookingNumber = b.BookingNumber,

                        CustomerName =
                            $"{b.Guest?.FirstName ?? string.Empty} {b.Guest?.LastName ?? string.Empty}".Trim(),

                        GuestName =
                            $"{b.Guest?.FirstName ?? string.Empty} {b.Guest?.LastName ?? string.Empty}".Trim(),

                        RoomNo =
                            r.Room?.RoomNumber ?? string.Empty,

                        RoomType =
                            r.Room?.RoomTypes?.Name ?? string.Empty,

                        MealPlan =
                            ExtractMealPlan(r.Notes),

                        Pax =
                            r.Pax,

                        Mobile =
                            b.Guest?.Phone ?? string.Empty,

                        PaidAmount =
                            b.Invoices.Sum(i => i.PaidAmount),

                        DueAmount =
                            b.Invoices.Sum(i => i.DueAmount),

                        CheckInDate =
                            r.CheckInDate,

                        CheckOutDate =
                            r.CheckOutDate,

                        BookingStatus =
                            r.Status.ToString()
                    }))
                .Where(item => string.IsNullOrEmpty(normalizedSearch)
                    || item.BookingNumber.ToLowerInvariant().Contains(normalizedSearch)
                    || item.GuestName.ToLowerInvariant().Contains(normalizedSearch)
                    || item.RoomNo.ToLowerInvariant().Contains(normalizedSearch))
                .ToList();
        }
        #endregion

        #region Extract Meal Plan
        private string ExtractMealPlan(string notes)
        {
            if (string.IsNullOrWhiteSpace(notes))
                return "";

            var planKey = "Plan:";

            var startIndex = notes.IndexOf(planKey);

            if (startIndex == -1)
                return "";

            startIndex += planKey.Length;

            var endIndex = notes.IndexOf("|", startIndex);

            if (endIndex == -1)
                endIndex = notes.Length;

            return notes.Substring(startIndex, endIndex - startIndex).Trim();
        }
        #endregion

        #region Upcoming CheckIns

        public async Task<List<UpcomingCheckInDto>>
            GetUpcomingCheckInsAsync()
        {
            var today = DateTime.Today;

            var bookings =
                await _unitOfWork.Bookings
                .GetAllQueryable()

                .Include(x => x.Guest)

                .Include(x => x.ReservationRooms)
                    .ThenInclude(r => r.Room)
                        .ThenInclude(rt => rt.RoomTypes!)

                .Where(x =>
                    x.ReservationRooms.Any(r =>
                        r.CheckInDate.Date >= today
                    )
                )

                .OrderBy(x =>
                    x.ReservationRooms.Min(r => r.CheckInDate)
                )

                .ToListAsync();

            return bookings.Select(x => new UpcomingCheckInDto
            {
                BookingId = x.Id,

                BookingNumber = x.BookingNumber,
                BookingDate = x.CreatedAt.Date,
                RoomTypes =
                    string.Join(", ",
                        x.ReservationRooms
                            .Select(r => r.Room?.RoomTypes?.Name)
                            .Where(name => !string.IsNullOrEmpty(name))
                    ),

                RoomNumbers =
                    string.Join(", ",
                        x.ReservationRooms
                            .Select(r => r.Room?.RoomNumber ?? string.Empty)
                            .Where(number => !string.IsNullOrEmpty(number))
                    ),
                MealPlan =
                    string.Join(", ",
                        x.ReservationRooms
                            .Select(r => ExtractMealPlan(r.Notes))
                            .Where(mp => !string.IsNullOrEmpty(mp))
                            .Distinct()
                    ),
                Pax =
                    x.ReservationRooms.Sum(r => Convert.ToInt32(r.Pax)),

                GuestName =
                    $"{x.Guest?.FirstName ?? string.Empty} {x.Guest?.LastName ?? string.Empty}".Trim(),

                Mobile =
                    x.Guest?.Phone ?? string.Empty,



                CheckInDate =
                    x.ReservationRooms.Min(r => r.CheckInDate),

                CheckOutDate =
                    x.ReservationRooms.Max(r => r.CheckOutDate),

                TotalAmount =
                    x.TotalAmount,

                BookingStatus =
                    x.Status.ToString()
            }).ToList();
        }

        #endregion

        #region  CheckInBookingAsync
        public async Task<bool> CheckInBookingAsync(int bookingId)
        {
            var booking = await _unitOfWork.Bookings
                .GetAllQueryable()
                .Include(x => x.ReservationRooms)
                    .ThenInclude(x => x.Room)
                .FirstOrDefaultAsync(x => x.Id == bookingId);

            if (booking == null)
                return false;

            if (booking.Status != BookingStatus.Confirmed &&
                booking.Status != BookingStatus.Pending)
            {
                return false;
            }

            if (booking.ReservationRooms.Count == 0 ||
                booking.ReservationRooms.Any(room =>
                    room.CheckInDate > DateTime.Now ||
                    room.CheckOutDate <= DateTime.Now ||
                    room.Room == null ||
                    room.Room.Status == RoomStatus.Maintenance ||
                    room.Room.Status == RoomStatus.OutOfService))
            {
                return false;
            }

            booking.Status = BookingStatus.CheckedIn;

            foreach (var room in booking.ReservationRooms)
            {
                room.Status = BookingStatus.CheckedIn;

                var roomEntity = await _unitOfWork.Rooms
                    .GetByIdAsync(room.RoomId);

                if (roomEntity != null)
                {
                    roomEntity.Status = RoomStatus.Occupied;
                }
            }

            await _unitOfWork.SaveChangesAsync();

            return true;
        }
        #endregion

        public async Task<decimal?> ExtendCheckoutAsync(
            int bookingId,
            DateTime newCheckOut,
            CancellationToken cancellationToken)
        {
            var booking = await _unitOfWork.Bookings.GetAllQueryable()
                .Include(candidate => candidate.ReservationRooms)
                    .ThenInclude(reservationRoom => reservationRoom.Room)
                .Include(candidate => candidate.Invoices)
                .FirstOrDefaultAsync(candidate => candidate.Id == bookingId, cancellationToken);

            if (booking == null) return null;
            if (booking.Status != BookingStatus.CheckedIn)
                throw new InvalidOperationException("Only a checked-in booking can be extended.");

            var requestedCheckOut = new DateTime(newCheckOut.Ticks, DateTimeKind.Unspecified);
            if (requestedCheckOut <= DateTime.Now)
                throw new ArgumentException("The extended checkout time must be in the future.");
            if (booking.ReservationRooms.Count == 0 ||
                booking.ReservationRooms.Any(room => requestedCheckOut <= room.CheckOutDate))
                throw new ArgumentException("The new checkout time must be later than every room's current checkout time.");

            var hotel = await _unitOfWork.Hotels.GetAllQueryable()
                .FirstOrDefaultAsync(candidate => candidate.Id == booking.HotelId, cancellationToken);
            if (hotel == null)
                throw new InvalidOperationException("The booking's hotel settings could not be found.");

            var activeStatuses = new[]
            {
                BookingStatus.Pending,
                BookingStatus.Confirmed,
                BookingStatus.CheckedIn
            };
            var reservationRooms = _unitOfWork.ReservationRooms.GetAllQueryable();
            foreach (var room in booking.ReservationRooms)
            {
                var hasConflict = await reservationRooms.AnyAsync(other =>
                    other.RoomId == room.RoomId &&
                    other.BookingId != booking.Id &&
                    activeStatuses.Contains(other.Status) &&
                    other.CheckInDate < requestedCheckOut &&
                    other.CheckOutDate > room.CheckOutDate,
                    cancellationToken);

                if (hasConflict)
                    throw new InvalidOperationException($"Room {room.Room?.RoomNumber ?? room.RoomId.ToString()} has another booking before the requested checkout time.");
            }

            var invoice = booking.Invoices.OrderByDescending(candidate => candidate.Id).FirstOrDefault();
            if (invoice == null)
                throw new InvalidOperationException("A booking invoice is required before extending checkout.");

            decimal extensionCharge = 0;
            foreach (var room in booking.ReservationRooms)
            {
                var billableMinutes = (requestedCheckOut - room.CheckOutDate).TotalMinutes -
                    hotel.CheckoutGracePeriodMinutes;
                if (billableMinutes > 0 && hotel.CheckoutHourlyCharge > 0)
                {
                    var billableHours = (decimal)Math.Ceiling(billableMinutes / 60d);
                    extensionCharge += billableHours * hotel.CheckoutHourlyCharge;
                }

                room.CheckOutDate = requestedCheckOut;
            }

            if (extensionCharge > 0)
            {
                var taxRate = invoice.Subtotal > 0 ? invoice.Tax / invoice.Subtotal : 0.05m;
                var tax = extensionCharge * taxRate;
                invoice.Subtotal += extensionCharge;
                invoice.Tax += tax;
                invoice.Total += extensionCharge + tax;
                invoice.DueAmount += extensionCharge + tax;
                booking.TotalAmount += extensionCharge;
                invoice.PaymentStatus = invoice.DueAmount <= 0
                    ? PaymentStatus.Paid
                    : invoice.PaidAmount > 0
                        ? PaymentStatus.PartiallyPaid
                        : PaymentStatus.Unpaid;
            }

            await _unitOfWork.SaveChangesAsync();
            return extensionCharge;
        }

        #region CheckOutBookingAsync
        public async Task<bool> CheckOutBookingAsync(int bookingId, string paymentMode, decimal subtotal, decimal additionalCharges, decimal adjustmentAmount)
        {
            var booking = await _unitOfWork.Bookings
                .GetAllQueryable()
                .Include(x => x.ReservationRooms)
                    .ThenInclude(room => room.Room)
                .FirstOrDefaultAsync(x => x.Id == bookingId);

            if (booking == null)
            {
                var reservationRoom = await _unitOfWork.ReservationRooms.GetAllQueryable()
                    .Include(x => x.Booking)
                    .Include(x => x.Booking!.ReservationRooms)
                    .FirstOrDefaultAsync(x => x.Id == bookingId);

                if (reservationRoom == null || reservationRoom.Booking == null)
                    return false;

                booking = reservationRoom.Booking;
                await _unitOfWork.ReservationRooms.GetAllQueryable()
                    .Where(x => x.BookingId == booking.Id)
                    .Include(x => x.Room)
                    .LoadAsync();
            }

                if (booking.Status != BookingStatus.CheckedIn)
                    return false;

            var roomHotelIds = booking.ReservationRooms
                .Where(room => room.Room != null)
                .Select(room => room.Room!.HotelId)
                .Distinct()
                .ToList();

            if (roomHotelIds.Count > 1)
            {
                throw new InvalidOperationException("A booking cannot contain rooms from multiple hotels.");
            }

            var paymentHotelId = roomHotelIds.SingleOrDefault();
            if (paymentHotelId <= 0)
            {
                paymentHotelId = booking.HotelId;
            }

            if (paymentHotelId <= 0 ||
                !await _unitOfWork.Hotels.GetAllQueryable().AnyAsync(hotel => hotel.Id == paymentHotelId))
            {
                throw new InvalidOperationException("This booking is not associated with a valid hotel and cannot be checked out.");
            }

            booking.HotelId = paymentHotelId;
            booking.Status = BookingStatus.CheckedOut;

            foreach (var room in booking.ReservationRooms)
            {
                room.Status = BookingStatus.CheckedOut;

                var roomEntity = await _unitOfWork.Rooms
                    .GetByIdAsync(room.RoomId);

                if (roomEntity != null &&
                    roomEntity.Status != RoomStatus.Maintenance &&
                    roomEntity.Status != RoomStatus.OutOfService)
                {
                    var hasAnotherActiveBooking = await _unitOfWork.ReservationRooms
                        .GetAllQueryable()
                        .AnyAsync(other =>
                            other.RoomId == room.RoomId &&
                            other.BookingId != booking.Id &&
                            (other.Status == BookingStatus.Pending ||
                             other.Status == BookingStatus.Confirmed) &&
                            other.CheckOutDate > DateTime.Now);

                    roomEntity.Status = hasAnotherActiveBooking
                        ? RoomStatus.Reserved
                        : RoomStatus.Available;
                }
            }

            var payment = new HotelRestaurant.Core.Entities.Payment
            {
                HotelId = paymentHotelId,
                BookingId = booking.Id,
                Amount = subtotal + additionalCharges + adjustmentAmount,
                Method = Enum.TryParse<PaymentMethod>(paymentMode, true, out var pm) ? pm : PaymentMethod.Cash,
                PaymentDate = DateTime.UtcNow,
                ReceiptNo = $"REC-CHKOUT-{booking.Id}-{DateTime.UtcNow:yyyyMMddHHmmss}",
                Remarks = "Checkout payment"
            };

            booking.Payments.Add(payment);

            await _unitOfWork.SaveChangesAsync();

            return true;
        }
        #endregion

        #region 
        public async Task<object?> GetBookingByIdAsync(int bookingId)
        {
            var booking = await _unitOfWork.Bookings
                .GetAllQueryable()
                .Include(x => x.Guest)
                .Include(x => x.Invoices)
                .Include(x => x.ReservationRooms)
                    .ThenInclude(x => x.Room)
                        .ThenInclude(x => x.RoomTypes!)
                .FirstOrDefaultAsync(x => x.Id == bookingId);

            if (booking == null)
            {
                var reservationRoom = await _unitOfWork.ReservationRooms
                    .GetAllQueryable()
                    .Include(x => x.Booking)
                        .ThenInclude(b => b.Guest)
                    .Include(x => x.Booking)
                        .ThenInclude(b => b.Invoices)
                    .Include(x => x.Booking)
                        .ThenInclude(b => b.ReservationRooms)
                            .ThenInclude(rr => rr.Room)
                                .ThenInclude(r => r.RoomTypes!)
                    .FirstOrDefaultAsync(x => x.Id == bookingId);

                booking = reservationRoom?.Booking;
            }

            if (booking == null)
                return null;

            var invoice = booking.Invoices
                .OrderByDescending(x => x.Id)
                .FirstOrDefault();

            if (booking == null)
                return null;

            return new
            {
                id = booking.Id,

                bookingNumber = booking.BookingNumber,

                bookingStatus = booking.Status.ToString(),

                guestName =
                    $"{booking.Guest?.FirstName} {booking.Guest?.LastName}",

                mobile = booking.Guest?.Phone,

                email = booking.Guest?.Email,

                checkInDate = booking.ReservationRooms
                    .Min(x => x.CheckInDate),

                checkOutDate = booking.ReservationRooms
                    .Max(x => x.CheckOutDate),

                roomNumbers = string.Join(", ",
                    booking.ReservationRooms
                        .Select(x => x.Room?.RoomNumber ?? string.Empty)
                        .Where(number => !string.IsNullOrEmpty(number))),

                roomTypes = string.Join(", ",
                    booking.ReservationRooms
                        .Select(x => x.Room?.RoomTypes?.Name)
                        .Where(name => !string.IsNullOrEmpty(name))
                        .Distinct()),

                bookingCharge = invoice?.Subtotal ?? 0,
                gstAmount = invoice?.Tax ?? 0,
                grandTotal = invoice?.Total ?? booking.TotalAmount,
                advanceAmount = invoice?.PaidAmount ?? 0,
                balanceDue = invoice?.DueAmount ?? Math.Max(booking.TotalAmount - (invoice?.PaidAmount ?? 0), 0),

                rooms = booking.ReservationRooms.Select(x => new
                {
                    reservationRoomId = x.Id,
                    roomId = x.RoomId,
                    roomNo = x.Room?.RoomNumber ?? string.Empty,
                    roomTypeName = x.Room?.RoomTypes?.Name ?? string.Empty,
                    mealPlan = x.MealPlan ?? string.Empty,
                    checkIn = x.CheckInDate,
                    checkOut = x.CheckOutDate,
                    roomAmount = x.RoomAmount,
                    totalAmount = x.RoomAmount,
                    rentPerNight = x.RentPerNight
                }).ToList(),

                totalAmount = booking.TotalAmount,

                adults = booking.ReservationRooms.Sum(x => x.Adults),

                children = booking.ReservationRooms.Sum(x => x.Children)
            };
        }
        #endregion

        #region GetBookingForEditAsync
        public async Task<BookingEditDto?> GetBookingForEditAsync(int bookingId)
        {
            var booking = await _unitOfWork.Bookings
                .GetAllQueryable()
                .Include(x => x.Guest)
                .Include(x => x.Invoices)
                 .Include(x => x.BookingGuests) // <-- CRITICAL: Include the backend navigation property here
                .Include(x => x.ReservationRooms)

                    .ThenInclude(x => x.Room)

                .FirstOrDefaultAsync(x => x.Id == bookingId);

            if (booking == null)
                return null;

            var invoice = booking.Invoices
                .OrderByDescending(x => x.Id)
                .FirstOrDefault();
            // 1. Fetch any files attached to this reservation from the context
            var relatedDocuments = await _unitOfWork.BookingDocuments
                .GetAllQueryable()
                .Where(d => d.BookingId == bookingId)
                .ToListAsync();

            var firstRoom = booking.ReservationRooms.FirstOrDefault();

            return new BookingEditDto
            {
                Id = booking.Id,
                BookingNumber = booking.BookingNumber,
                CheckIn = booking.ReservationRooms.Min(x => x.CheckInDate),
                CheckOut = booking.ReservationRooms.Max(x => x.CheckOutDate),
                TotalAmount = booking.TotalAmount,

                // Reservation Details
                BookingType = booking.BookingType ?? "",
                BookingReference = booking.BookingReference ?? "",
                SoldBy = booking.SoldBy ?? "",
                ArrivalFrom = booking.ArrivalFrom ?? "",
                CustomerProfile = booking.CustomerProfile ?? "",
                PurposeOfVisit = booking.PurposeOfVisit ?? "",
                Remarks = booking.Remarks ?? "",

                // Customer Info
                BillingFirstName = booking.Guest?.FirstName ?? "",
                BillingLastName = booking.Guest?.LastName ?? "",
                BillingMobile = booking.Guest?.Phone ?? "",
                BillingAddress = booking.Guest?.Address ?? "",
                Email = booking.Guest?.Email ?? "",
                Title = booking.Guest?.Title ?? "",

                // Primary Guest
                GuestTitle = booking.Guest?.Title ?? "",
                GuestFirstName = booking.Guest?.FirstName ?? "",
                GuestLastName = booking.Guest?.LastName ?? "",
                GuestMobile = booking.Guest?.Phone ?? "",
                Nationality = booking.Guest?.Nationality ?? "Indian",

                // Billing (FROM INVOICE)
                BookingCharge = invoice?.Subtotal ?? 0,
                GstAmount = invoice?.Tax ?? 0,
                GrandTotal = invoice?.Total ?? 0,
                AdvanceAmount = invoice?.PaidAmount ?? 0,
                BalanceDue = invoice?.DueAmount ?? 0,

                Rooms = booking.ReservationRooms
                    .Select(r => new BookingRoomEditDto
                    {
                        RoomId = r.RoomId,
                        RoomTypeId = r.Room?.RoomTypesId ?? 0,
                        RoomNo = r.Room?.RoomNumber ?? "",
                        MealPlan = ExtractMealPlan(r.Notes),
                        Adults = r.Adults,
                        Children = r.Children,
                        ChildAge = r.ChildAge ?? "",
                        RentPerNight = r.RentPerNight,
                        ComplimentaryNight = r.ComplimentaryNight,
                        ExtraChildCharge = r.ExtraChildCharge,
                        TotalAmount = r.RoomAmount
                    })
                    .ToList(),

                // ADD THIS MAPPING BLOCK: 
                BookingGuests = booking.BookingGuests
                    .Select(bg =>
                    {
                        // // Find a matching document context record using unique identifiers passed up during uploading
                        // var matchingDoc = relatedDocuments.FirstOrDefault(d =>
                        //     d.FileName.Contains(bg.FirstName) &&
                        //     d.FileName.Contains(bg.RoomNo)
                        // );
                        // FIX: Be careful with column name mappings here! 
                        // We match by comparing the database 'FirstName' with the Document metadata safely
                        var matchingDoc = relatedDocuments.FirstOrDefault(d =>
                            d.BookingGuestId == bg.Id
                        );

                        return new BookingGuestEditDto
                        {

                            // Fallback to room logic or mapping fields explicitly based on your DB schema properties
                            Id = bg.Id,
                            BookingId = bg.BookingId,
                            RoomNo = bg.RoomNo ?? bg.RoomNo ?? "",
                            Title = bg.Title ?? "Mr.",
                            GuestFirstName = bg.FirstName ?? bg.FirstName ?? "",
                            GuestLastName = bg.LastName ?? bg.LastName ?? "",
                            Mobile = bg.Mobile ?? "",
                            Gender = bg.Gender ?? "Male",
                            Age = bg.Age,
                            IdType = bg.IdType ?? "Aadhar Card",
                            IdNumber = bg.IdNumber ?? "",
                            // MAP IT HERE (Assuming your entity or a linked table tracks the filename)
                            // Match found? Use its original file title. Otherwise, default to blank.
                            UploadedFileName = matchingDoc != null ? matchingDoc.FileName : ""
                        };
                    })
                    .ToList()
            };
        }
        #endregion
    }
}

#pragma warning restore CS8602