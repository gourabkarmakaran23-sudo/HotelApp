using Mapster;
using HotelRestaurant.Application.DTOs.RoomTypes;
using HotelRestaurant.Core.Entities;

namespace HotelRestaurant.Api.Mappings
{
    public class RoomTypeMappingProfile : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<CreateRoomTypeDto, RoomTypes>();
            config.NewConfig<RoomTypes, RoomTypeDto>();
        }
    }
}