using AirportGateSystem.Application.DTOs;
using AirportGateSystem.Application.Exceptions;
using AirportGateSystem.Application.Interfaces;
using AirportGateSystem.Core.Enums;

namespace AirportGateSystem.API.BackgroundServices;

/// <summary>
/// Keeps the board alive: every tick it hands back the stands whose turnaround window
/// has elapsed, then announces one new arrival. Without the release step the apron
/// would fill after six flights and every later arrival would be rejected.
/// </summary>
internal sealed class FlightSimulationBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<FlightSimulationBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(15);

    /// <summary>Real IATA carrier prefixes, so the board reads like Antalya traffic.</summary>
    private static readonly string[] CarrierCodes =
        ["TK", "PC", "XQ", "LH", "SU", "AF", "BA", "QR", "KL", "AZ"];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Flight simulation started; one arrival every {Interval} seconds",
            TickInterval.TotalSeconds);

        using var timer = new PeriodicTimer(TickInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunTickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // A failed tick must never take the loop down with it.
                logger.LogError(exception, "Flight simulation tick failed");
            }
        }

        logger.LogInformation("Flight simulation stopped");
    }

    private async Task RunTickAsync(CancellationToken cancellationToken)
    {
        // A BackgroundService is a singleton; the assignment service and its DbContext
        // are scoped, so each tick gets its own scope and its own change tracker.
        using var scope = scopeFactory.CreateScope();
        var gateAssignmentService = scope.ServiceProvider.GetRequiredService<IGateAssignmentService>();

        await gateAssignmentService.ReleaseOldFlightsAsync(cancellationToken);

        var arrival = CreateRandomArrival();

        try
        {
            var assigned = await gateAssignmentService.AssignGateAsync(arrival, cancellationToken);

            logger.LogInformation(
                "Simulated arrival {FlightNumber} assigned to gate {GateNumber}",
                assigned.FlightNumber,
                assigned.GateNumber);
        }
        catch (NoAvailableGateException)
        {
            // Expected whenever the apron is momentarily full, and already logged as a
            // warning by the assignment service. The next tick tries again.
        }
    }

    private static FlightCreateDto CreateRandomArrival()
    {
        var carrier = CarrierCodes[Random.Shared.Next(CarrierCodes.Length)];

        return new FlightCreateDto
        {
            FlightNumber = $"{carrier}{Random.Shared.Next(100, 10_000)}",
            // Roughly one arrival in four is a wide-body, which is about right for a
            // leisure airport and keeps the two wide-body stands from thrashing.
            AircraftSize = Random.Shared.Next(4) == 0
                ? AircraftSize.WideBody
                : AircraftSize.NarrowBody,
            FlightType = Random.Shared.Next(2) == 0
                ? FlightType.Domestic
                : FlightType.International,
            ArrivalTime = DateTime.UtcNow
        };
    }
}
