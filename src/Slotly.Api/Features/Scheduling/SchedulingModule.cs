using Slotly.Api.Features.Scheduling.Contracts;
namespace Slotly.Api.Features.Scheduling;

public static class SchedulingModule
{
    public static WebApplicationBuilder AddScheduling(this WebApplicationBuilder builder)
    {
        IServiceCollection services = builder.Services;


        services.AddScoped<ISchedulingReader, SchedulingReader>();
        return builder;

    }
}