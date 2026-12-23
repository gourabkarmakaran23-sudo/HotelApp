using Mapster;
using HotelRestaurant.Application.DTOs.Rooms;
using HotelRestaurant.Core.Entities;

namespace HotelRestaurant.Api.Mappings
{
    public class RoomMappingProfile : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<Room, RoomDto>().TwoWays();
            config.NewConfig<Room, CreateRoomDto>().TwoWays();
            config.NewConfig<Room, UpdateRoomDto>().TwoWays();
        }
    }
}