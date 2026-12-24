namespace HotelRestaurant.Application.DTOs
{
    public class HotelLookupDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int CompanyId { get; set; }
    }

    public class HotelDto
    {
        public int Id { get; set; }
        public int CompanyId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public double Rating { get; set; }
        public string? LogoUrl { get; set; }
        public int ChildExtraBedAgeThreshold { get; set; }
        public decimal ChildExtraBedCharge { get; set; }
        public int CheckoutGracePeriodMinutes { get; set; }
        public decimal CheckoutHourlyCharge { get; set; }
    }

    public class CreateHotelDto
    {
        public int CompanyId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public double Rating { get; set; }
        public string? LogoUrl { get; set; }
        public int ChildExtraBedAgeThreshold { get; set; } = 6;
        public decimal ChildExtraBedCharge { get; set; } = 300m;
        public int CheckoutGracePeriodMinutes { get; set; } = 60;
        public decimal CheckoutHourlyCharge { get; set; }
    }

    public class UpdateHotelDto
    {
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public double Rating { get; set; }
        public string? LogoUrl { get; set; }
        public int ChildExtraBedAgeThreshold { get; set; } = 6;
        public decimal ChildExtraBedCharge { get; set; } = 300m;
        public int CheckoutGracePeriodMinutes { get; set; } = 60;
        public decimal CheckoutHourlyCharge { get; set; }
    }
}