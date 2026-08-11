using AirportGateSystem.Application.Interfaces;
using AirportGateSystem.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AirportGateSystem.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationLayer(this IServiceCollection services)
    {
        // Scoped, not singleton: the service holds an IUnitOfWork, and a singleton would
        // pin one DbContext — and its change tracker — for the lifetime of the process.
        services.AddScoped<IGateAssignmentService, GateAssignmentService>();
        services.AddScoped<IGateService, GateService>();

        // Assembly scan rather than one registration per validator, so adding a DTO means
        // adding its validator class and touching nothing else.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }
}
