using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using HotelRestaurant.Core.Entities;
using HotelRestaurant.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace HotelRestaurant.Api.Tests;

public sealed class BookingAuthorizationTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    private readonly ApiFactory _factory;

    public BookingAuthorizationTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("GET", "/api/bookings")]
    [InlineData("GET", "/api/bookings/report")]
    [InlineData("GET", "/api/room")]
    [InlineData("GET", "/api/payments/booking/1")]
    [InlineData("GET", "/api/otherpayment")]
    [InlineData("POST", "/api/bookingdocuments/upload")]
    [InlineData("POST", "/api/room/1/release")]
    public async Task Sensitive_routes_reject_anonymous_requests(string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/bookings/1/cancel", "{}")]
    [InlineData("POST", "/api/bookings/due-transfers", """{"sourceBookingId":1,"targetBookingId":2,"amount":1,"remarks":""}""")]
    [InlineData("POST", "/api/payments", """{"bookingId":1,"amount":1,"paymentMode":"Cash"}""")]
    [InlineData("DELETE", "/api/payments/1", "")]
    [InlineData("POST", "/api/otherpayment", "{}")]
    [InlineData("DELETE", "/api/otherpayment/1", "")]
    public async Task Privileged_mutations_reject_user_role(string method, string path, string body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Add("X-Test-Role", "User");
        if (body.Length > 0)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/bookings/operations?screen=cancel")]
    [InlineData("GET", "/api/bookings/operations?screen=extended-checkout")]
    [InlineData("GET", "/api/bookings/operations?screen=due-transfer")]
    [InlineData("GET", "/api/payments/booking/1")]
    [InlineData("GET", "/api/otherpayment")]
    [InlineData("GET", "/api/bookings")]
    [InlineData("GET", "/api/bookings/report")]
    [InlineData("GET", "/api/bookings/checkin-list")]
    [InlineData("GET", "/api/bookings/upcoming-checkins")]
    [InlineData("GET", "/api/bookings/1")]
    [InlineData("GET", "/api/bookings/due-transfers")]
    [InlineData("GET", "/api/room")]
    [InlineData("GET", "/api/room/1")]
    [InlineData("GET", "/api/room/available")]
    [InlineData("GET", "/api/room/by-roomtype/1")]
    public async Task Property_scoped_reads_fail_closed_without_a_selected_hotel(string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Add("X-Test-Role", "User");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/bookings", "{}")]
    [InlineData("POST", "/api/bookings/1/checkin", "")]
    [InlineData("POST", "/api/bookings/1/checkout", """{"paymentMode":"Cash","subtotal":0,"additionalCharges":0,"adjustmentAmount":0}""")]
    [InlineData("POST", "/api/bookings/1/extend-checkout", """{"newCheckOut":"2027-01-01T00:00:00Z"}""")]
    [InlineData("POST", "/api/bookings/1/cancel", "")]
    [InlineData("POST", "/api/bookings/due-transfers", """{"sourceBookingId":1,"targetBookingId":2,"amount":1,"remarks":""}""")]
    [InlineData("POST", "/api/room/1/release", "")]
    public async Task Property_scoped_mutations_fail_closed_without_a_selected_hotel(
        string method,
        string path,
        string body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Add("X-Test-Role", "Admin");
        if (body.Length > 0)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/bookings/operations?screen=cancel")]
    [InlineData("GET", "/api/bookings/report")]
    [InlineData("GET", "/api/payments/booking/1")]
    [InlineData("GET", "/api/otherpayment")]
    public async Task Superadmin_without_cross_property_claim_cannot_select_a_hotel(string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Add("X-Test-Role", "SuperAdmin");
        request.Headers.Add("X-Hotel-Id", "7");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Superadmin_without_cross_property_claim_cannot_upload_to_a_selected_hotel()
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("1"), "BookingId");
        var file = new ByteArrayContent([1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "File", "test.txt");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/bookingdocuments/upload");
        request.Headers.Add("X-Test-Role", "SuperAdmin");
        request.Headers.Add("X-Hotel-Id", "7");
        request.Content = form;

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("cancel", new[] { 100 })]
    [InlineData("extended-checkout", new[] { 101 })]
    [InlineData("due-transfer", new[] { 101, 100 })]
    public async Task Reservation_operation_lists_only_include_the_selected_hotel(
        string screen,
        int[] expectedIds)
    {
        await _factory.ResetDatabaseAsync(context =>
        {
            context.Bookings.AddRange(
                CreateBooking(100, 7, BookingStatus.Pending),
                CreateBooking(101, 7, BookingStatus.CheckedIn),
                CreateBooking(102, 8, BookingStatus.Confirmed),
                CreateBooking(103, 7, BookingStatus.Cancelled));
            context.Guests.AddRange(
                CreateGuest(100, 7),
                CreateGuest(101, 7),
                CreateGuest(102, 8),
                CreateGuest(103, 7));
        });
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(4, context.Bookings.Count());
            Assert.Equal(1, context.Bookings.Count(booking =>
                booking.HotelId == 7 && booking.Status == BookingStatus.Pending));
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/bookings/operations?screen={screen}");
        request.Headers.Add("X-Test-Role", "User");
        request.Headers.Add("X-Test-Hotel", "7");

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var actualIds = result.RootElement.EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32())
            .ToArray();

        Assert.Equal(expectedIds, actualIds);
    }

    [Fact]
    public async Task Superadmin_booking_report_respects_all_company_and_hotel_scopes()
    {
        await _factory.ResetDatabaseAsync(context =>
        {
            context.Companies.AddRange(
                new Company { Id = 1, Name = "Company One" },
                new Company { Id = 2, Name = "Company Two" });
            context.Hotels.AddRange(
                new HotelRestaurant.Core.Entities.Hotel { Id = 7, CompanyId = 1, Name = "Hotel Seven" },
                new HotelRestaurant.Core.Entities.Hotel { Id = 8, CompanyId = 1, Name = "Hotel Eight" },
                new HotelRestaurant.Core.Entities.Hotel { Id = 9, CompanyId = 2, Name = "Hotel Nine" });
            context.Bookings.AddRange(
                CreateBooking(100, 7, BookingStatus.Confirmed),
                CreateBooking(101, 8, BookingStatus.CheckedIn),
                CreateBooking(102, 9, BookingStatus.Cancelled));
            context.Guests.AddRange(
                CreateGuest(100, 7),
                CreateGuest(101, 8),
                CreateGuest(102, 9));
        });

        using var allHotels = await GetBookingReportAsync();
        Assert.Equal(3, allHotels.RootElement.GetArrayLength());
        Assert.Equal(
            new[] { "Hotel Eight", "Hotel Nine", "Hotel Seven" },
            allHotels.RootElement.EnumerateArray()
                .Select(row => row.GetProperty("hotelName").GetString())
                .OrderBy(name => name)
                .ToArray());

        using var selectedCompany = await GetBookingReportAsync(companyId: "1");
        Assert.Equal(2, selectedCompany.RootElement.GetArrayLength());
        Assert.All(
            selectedCompany.RootElement.EnumerateArray(),
            row => Assert.Contains("Hotel ", row.GetProperty("hotelName").GetString()));
        Assert.DoesNotContain(
            selectedCompany.RootElement.EnumerateArray(),
            row => row.GetProperty("hotelName").GetString() == "Hotel Nine");

        using var selectedHotel = await GetBookingReportAsync(companyId: "1", hotelId: "8");
        var selectedHotelRow = Assert.Single(selectedHotel.RootElement.EnumerateArray());
        Assert.Equal(101, selectedHotelRow.GetProperty("id").GetInt32());
        Assert.Equal("Hotel Eight", selectedHotelRow.GetProperty("hotelName").GetString());
    }

    [Fact]
    public async Task Cancelling_a_booking_changes_only_the_selected_property_booking()
    {
        await _factory.ResetDatabaseAsync(context =>
        {
            context.Bookings.AddRange(
                CreateBooking(1, 7, BookingStatus.Pending),
                CreateBooking(2, 8, BookingStatus.Pending));
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/bookings/1/cancel");
        request.Headers.Add("X-Test-Role", "Admin");
        request.Headers.Add("X-Test-Hotel", "7");

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(BookingStatus.Cancelled, (await context.Bookings.FindAsync(1))!.Status);
        Assert.Equal(BookingStatus.Pending, (await context.Bookings.FindAsync(2))!.Status);
    }

    [Fact]
    public async Task Due_transfer_updates_invoices_only_for_the_selected_property()
    {
        await _factory.ResetDatabaseAsync(context =>
        {
            context.Bookings.AddRange(
                CreateBooking(1, 7, BookingStatus.Confirmed),
                CreateBooking(2, 7, BookingStatus.Confirmed),
                CreateBooking(3, 8, BookingStatus.Confirmed));
            context.Invoices.AddRange(
                new Invoice { Id = 11, HotelId = 7, BookingId = 1, Total = 100, DueAmount = 70, PaidAmount = 30 },
                new Invoice { Id = 12, HotelId = 7, BookingId = 2, Total = 20, DueAmount = 20 },
                new Invoice { Id = 13, HotelId = 8, BookingId = 3, Total = 50, DueAmount = 50 });
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/bookings/due-transfers");
        request.Headers.Add("X-Test-Role", "Admin");
        request.Headers.Add("X-Test-Hotel", "7");
        request.Content = new StringContent(
            """{"sourceBookingId":1,"targetBookingId":2,"amount":20,"remarks":"test"}""",
            Encoding.UTF8,
            "application/json");

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(50m, (await context.Invoices.FindAsync(11))!.DueAmount);
        Assert.Equal(40m, (await context.Invoices.FindAsync(12))!.DueAmount);
        Assert.Equal(50m, (await context.Invoices.FindAsync(13))!.DueAmount);
        Assert.Single(context.BookingDueTransfers);
    }

    [Fact]
    public async Task Extending_checkout_updates_a_booking_in_the_selected_property()
    {
        var currentCheckout = DateTime.Now.AddHours(1);
        var newCheckout = currentCheckout.AddDays(1);
        await _factory.ResetDatabaseAsync(context =>
        {
            var booking = CreateBooking(1, 7, BookingStatus.CheckedIn);
            booking.ReservationRooms.Add(new ReservationRoom
            {
                Id = 31,
                HotelId = 7,
                BookingId = 1,
                RoomId = 9,
                CheckInDate = DateTime.Now.AddDays(-1),
                CheckOutDate = currentCheckout,
                Status = BookingStatus.CheckedIn
            });
            booking.Invoices.Add(new Invoice
            {
                Id = 11,
                HotelId = 7,
                BookingId = 1,
                Total = 100,
                DueAmount = 100
            });
            context.Hotels.Add(new HotelRestaurant.Core.Entities.Hotel { Id = 7, Name = "Test Hotel" });
            context.Rooms.Add(new Room
            {
                Id = 9,
                HotelId = 7,
                RoomNumber = "101",
                Status = RoomStatus.Occupied
            });
            context.Bookings.Add(booking);
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/bookings/1/extend-checkout");
        request.Headers.Add("X-Test-Role", "User");
        request.Headers.Add("X-Test-Hotel", "7");
        request.Content = new StringContent(
            JsonSerializer.Serialize(new { newCheckOut = newCheckout }),
            Encoding.UTF8,
            "application/json");

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(newCheckout, (await context.ReservationRooms.FindAsync(31))!.CheckOutDate);
    }

    [Fact]
    public async Task Releasing_a_room_from_another_property_returns_not_found()
    {
        await _factory.ResetDatabaseAsync(context =>
        {
            context.Rooms.Add(new Room
            {
                Id = 9,
                HotelId = 8,
                RoomNumber = "201",
                Status = RoomStatus.Reserved
            });
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/room/9/release");
        request.Headers.Add("X-Test-Role", "Admin");
        request.Headers.Add("X-Test-Hotel", "7");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Financial_reads_return_only_records_for_the_active_hotel()
    {
        await _factory.ResetDatabaseAsync(context =>
        {
            context.Payments.AddRange(
                new Payment { Id = 1, HotelId = 7, BookingId = 5, ReceiptNo = "R-7", Amount = 10 },
                new Payment { Id = 2, HotelId = 8, BookingId = 5, ReceiptNo = "R-8", Amount = 20 });
            context.OtherPaymentInvoices.AddRange(
                new OtherPaymentInvoice { Id = 1, HotelId = 7, InvoiceNo = "OI-7", CustomerName = "Hotel 7", Mobile = "111" },
                new OtherPaymentInvoice { Id = 2, HotelId = 8, InvoiceNo = "OI-8", CustomerName = "Hotel 8", Mobile = "222" });
        });

        using var paymentsRequest = new HttpRequestMessage(HttpMethod.Get, "/api/payments/booking/5");
        paymentsRequest.Headers.Add("X-Test-Role", "User");
        paymentsRequest.Headers.Add("X-Test-Hotel", "7");
        var paymentsResponse = await _client.SendAsync(paymentsRequest);
        paymentsResponse.EnsureSuccessStatusCode();
        using var payments = JsonDocument.Parse(await paymentsResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            new[] { "R-7" },
            payments.RootElement.EnumerateArray()
                .Select(payment => payment.GetProperty("receiptNo").GetString())
                .ToArray());

        using var invoicesRequest = new HttpRequestMessage(HttpMethod.Get, "/api/otherpayment");
        invoicesRequest.Headers.Add("X-Test-Role", "SuperAdmin");
        invoicesRequest.Headers.Add("X-Test-Can-View-All-Hotels", "true");
        invoicesRequest.Headers.Add("X-Hotel-Id", "8");
        var invoicesResponse = await _client.SendAsync(invoicesRequest);
        invoicesResponse.EnsureSuccessStatusCode();
        using var invoices = JsonDocument.Parse(await invoicesResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            new[] { "OI-8" },
            invoices.RootElement.EnumerateArray()
                .Select(invoice => invoice.GetProperty("invoiceNo").GetString())
                .ToArray());
    }

    [Fact]
    public async Task Booking_document_upload_rejects_a_booking_from_another_hotel()
    {
        await _factory.ResetDatabaseAsync(context =>
            context.Bookings.Add(CreateBooking(2, 8, BookingStatus.Confirmed)));

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("2"), "BookingId");
        var file = new ByteArrayContent([1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "File", "test.txt");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/bookingdocuments/upload");
        request.Headers.Add("X-Test-Role", "User");
        request.Headers.Add("X-Test-Hotel", "7");
        request.Content = form;

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static Booking CreateBooking(int id, int hotelId, BookingStatus status) => new()
    {
        Id = id,
        HotelId = hotelId,
        BookingNumber = $"BK-{id}",
        GuestId = id,
        Status = status,
        TotalAmount = 100
    };

    private static Guest CreateGuest(int id, int hotelId) => new()
    {
        Id = id,
        HotelId = hotelId,
        FirstName = $"Guest{id}"
    };

    private async Task<JsonDocument> GetBookingReportAsync(string? companyId = null, string? hotelId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/bookings/report");
        request.Headers.Add("X-Test-Role", "SuperAdmin");
        request.Headers.Add("X-Test-Can-View-All-Hotels", "true");
        if (companyId is not null) request.Headers.Add("X-Company-Id", companyId);
        if (hotelId is not null) request.Headers.Add("X-Hotel-Id", hotelId);

        using var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Payment_creation_requires_a_selected_hotel()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments");
        request.Headers.Add("X-Test-Role", "Admin");
        request.Content = new StringContent(
            """{"bookingId":1,"amount":1,"paymentMode":"Cash"}""",
            Encoding.UTF8,
            "application/json");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Document_upload_requires_a_selected_hotel()
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("1"), "BookingId");
        var file = new ByteArrayContent([1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "File", "test.txt");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/bookingdocuments/upload");
        request.Headers.Add("X-Test-Role", "User");
        request.Content = form;

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
