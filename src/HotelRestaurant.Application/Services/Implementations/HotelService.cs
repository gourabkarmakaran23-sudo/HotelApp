using HotelRestaurant.Application.DTOs;
using HotelRestaurant.Application.Services.Interfaces;
using HotelRestaurant.Core.Entities;
using HotelRestaurant.Core.Interfaces;

namespace HotelRestaurant.Application.Services.Implementations
{
    public class HotelService : IHotelService
    {
        private readonly IUnitOfWork _unitOfWork;

        public HotelService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<IEnumerable<HotelLookupDto>> GetLookupAsync()
        {
            var hotels = await _unitOfWork.Hotels.GetAllAsync();
            
            return hotels
                .Where(h => !h.IsDeleted)
                .Select(h => new HotelLookupDto
                {
                    Id = h.Id,
                    Name = h.Name,
                    CompanyId = h.CompanyId
                });
        }

        public async Task<IEnumerable<HotelDto>> GetAllAsync()
        {
            var hotels = await _unitOfWork.Hotels.GetAllAsync();
            return hotels
                .Where(h => !h.IsDeleted)
                .Select(MapToDto);
        }

        public async Task<HotelDto?> GetByIdAsync(int id)
        {
            var hotel = await _unitOfWork.Hotels.GetByIdAsync(id);
            if (hotel == null || hotel.IsDeleted) return null;
            
            return MapToDto(hotel);
        }

        public async Task<HotelDto> CreateAsync(CreateHotelDto dto)
        {
            ValidateSettings(
                dto.Name,
                dto.ChildExtraBedAgeThreshold,
                dto.ChildExtraBedCharge,
                dto.CheckoutGracePeriodMinutes,
                dto.CheckoutHourlyCharge);

            if (dto.CompanyId <= 0)
            {
                throw new InvalidOperationException("A valid company is required to create a hotel.");
            }

            var company = await _unitOfWork.Companies.GetByIdAsync(dto.CompanyId);
            if (company == null || company.IsDeleted)
            {
                throw new InvalidOperationException("The selected company does not exist.");
            }

            var hotel = new HotelRestaurant.Core.Entities.Hotel
            {
                CompanyId = dto.CompanyId,
                Name = dto.Name,
                Address = dto.Address,
                City = dto.City,
                Country = dto.Country,
                Phone = dto.Phone,
                Email = dto.Email,
                Rating = (decimal)dto.Rating,
                LogoUrl = dto.LogoUrl,
                ChildExtraBedAgeThreshold = dto.ChildExtraBedAgeThreshold,
                ChildExtraBedCharge = dto.ChildExtraBedCharge,
                CheckoutGracePeriodMinutes = dto.CheckoutGracePeriodMinutes,
                CheckoutHourlyCharge = dto.CheckoutHourlyCharge,
                //Rating = dto.Rating
            };

            await _unitOfWork.Hotels.AddAsync(hotel);
            await _unitOfWork.SaveChangesAsync();

            return MapToDto(hotel);
        }

        public async Task<HotelDto?> UpdateAsync(int id, UpdateHotelDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new InvalidOperationException("Hotel name is required.");
            ValidateSettings(
                dto.Name,
                dto.ChildExtraBedAgeThreshold,
                dto.ChildExtraBedCharge,
                dto.CheckoutGracePeriodMinutes,
                dto.CheckoutHourlyCharge);

            var hotel = await _unitOfWork.Hotels.GetByIdAsync(id);
            if (hotel == null || hotel.IsDeleted)
                return null;

            hotel.Name = dto.Name.Trim();
            hotel.Address = dto.Address;
            hotel.City = dto.City;
            hotel.Country = dto.Country;
            hotel.Phone = dto.Phone;
            hotel.Email = dto.Email;
            hotel.Rating = (decimal)dto.Rating;
            hotel.LogoUrl = string.IsNullOrWhiteSpace(dto.LogoUrl) ? null : dto.LogoUrl.Trim();
            hotel.ChildExtraBedAgeThreshold = dto.ChildExtraBedAgeThreshold;
            hotel.ChildExtraBedCharge = dto.ChildExtraBedCharge;
            hotel.CheckoutGracePeriodMinutes = dto.CheckoutGracePeriodMinutes;
            hotel.CheckoutHourlyCharge = dto.CheckoutHourlyCharge;

            _unitOfWork.Hotels.Update(hotel);
            await _unitOfWork.SaveChangesAsync();
            return MapToDto(hotel);
        }

        private static HotelDto MapToDto(HotelRestaurant.Core.Entities.Hotel hotel) => new()
        {
            Id = hotel.Id,
            CompanyId = hotel.CompanyId,
            Name = hotel.Name,
            Address = hotel.Address,
            City = hotel.City,
            Country = hotel.Country,
            Phone = hotel.Phone,
            Email = hotel.Email,
            Rating = (double)hotel.Rating,
            LogoUrl = hotel.LogoUrl,
            ChildExtraBedAgeThreshold = hotel.ChildExtraBedAgeThreshold,
            ChildExtraBedCharge = hotel.ChildExtraBedCharge,
            CheckoutGracePeriodMinutes = hotel.CheckoutGracePeriodMinutes,
            CheckoutHourlyCharge = hotel.CheckoutHourlyCharge,
            //Rating = hotel.Rating
        };

        private static void ValidateSettings(
            string name,
            int childAgeThreshold,
            decimal childCharge,
            int checkoutGraceMinutes,
            decimal checkoutHourlyCharge)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("Hotel name is required.");
            if (childAgeThreshold < 0 ||
                childCharge < 0 ||
                checkoutGraceMinutes < 0 ||
                checkoutHourlyCharge < 0)
                throw new InvalidOperationException("Hotel settings cannot contain negative values.");
        }
    }
}