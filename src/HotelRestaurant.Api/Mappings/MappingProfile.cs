using Mapster;
using HotelRestaurant.Application.DTOs.RoomSettings;
using HotelRestaurant.Core.Entities;

namespace HotelRestaurant.Api.Mappings
{
    public class MappingProfile : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<BedType, BedTypeDto>().TwoWays();
            config.NewConfig<BookingType, BookingTypeDto>().TwoWays();
            config.NewConfig<BookingSource, BookingSourceDto>().TwoWays();
            config.NewConfig<Complementary, ComplementaryDto>().TwoWays();
            config.NewConfig<FloorPlan, FloorPlanDto>().TwoWays();
        }
    }
}