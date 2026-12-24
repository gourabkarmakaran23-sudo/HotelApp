using HotelRestaurant.Core.Interfaces;

namespace HotelRestaurant.Core.Entities
{
    public class Hotel : BaseEntity, IMultiCompanyEntity
    {
        public int CompanyId { get; set; }
        public Company? Company { get; set; }

        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public decimal Rating { get; set; }
        public string? LogoUrl { get; set; }
        public int ChildExtraBedAgeThreshold { get; set; } = 6;
        public decimal ChildExtraBedCharge { get; set; } = 300m;
        public int CheckoutGracePeriodMinutes { get; set; } = 60;
        public decimal CheckoutHourlyCharge { get; set; }

        public ICollection<Room> Rooms { get; set; } = new List<Room>();
        public ICollection<Employee> Employees { get; set; } = new List<Employee>();
    }
}
