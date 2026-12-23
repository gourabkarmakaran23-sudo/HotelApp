using Mapster;
using HotelRestaurant.Application.DTOs.Master;
using HotelRestaurant.Core.Entities;

namespace HotelRestaurant.Api.Mappings
{
    public class MasterMappingProfile : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<WakeUpCall, WakeUpCallDto>().TwoWays();
            config.NewConfig<Currency, CurrencyDto>().TwoWays();
            config.NewConfig<PaymentMethod, PaymentMethodDto>().TwoWays();
            config.NewConfig<CommissionAgent, CommissionAgentDto>().TwoWays();
            config.NewConfig<AgentCommission, AgentCommissionDto>().TwoWays();
            config.NewConfig<FinancialYear, FinancialYearDto>().TwoWays();
            config.NewConfig<PurchaseItemDto, PurchaseItem>().TwoWays();
            config.NewConfig<PurchaseReturnDto, PurchaseReturn>().TwoWays();
            config.NewConfig<PaymentMethods, PaymentMethodDto>()
                .Map(dest => dest.Id, src => src.Id)
                .Map(dest => dest.MethodName, src => src.MethodName)
                .Map(dest => dest.IsActive, src => src.IsActive)
                .TwoWays();
        }
    }
}