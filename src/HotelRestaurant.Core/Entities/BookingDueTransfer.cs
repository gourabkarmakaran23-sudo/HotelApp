using HotelRestaurant.Core.Interfaces;

namespace HotelRestaurant.Core.Entities
{
    public sealed class BookingDueTransfer : BaseEntity, IMultiHotelEntity
    {
        public int HotelId { get; set; }
        public Hotel? Hotel { get; set; }
        public int SourceBookingId { get; set; }
        public Booking? SourceBooking { get; set; }
        public int TargetBookingId { get; set; }
        public Booking? TargetBooking { get; set; }
        public decimal Amount { get; set; }
        public string Remarks { get; set; } = string.Empty;
    }
}
