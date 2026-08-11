using System.Text.Json.Serialization;
using AirportGateSystem.API.BackgroundServices;
using AirportGateSystem.API.Handlers;
using AirportGateSystem.API.Hubs;
using AirportGateSystem.API.Notifications;
using AirportGateSystem.Application.Interfaces;
using AirportGateSystem.Application;
using AirportGateSystem.Data;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Serilog replaces the default provider outright, which is what lets the inner layers
// keep depending on ILogger<T> alone. No project below the API references Serilog, so
// changing the sink is a change here and nowhere else.
builder.Host.UseSerilog((context, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services
    .AddControllers()
    // Enums cross the wire as "NarrowBody" rather than 1. Numeric enum values are a
    // versioning trap: reordering the enum silently changes the meaning of stored and
    // in-flight payloads. Integers are still accepted on input for compatibility.
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// The hub speaks its own protocol, so the enum-as-string decision above has to be repeated
// here. Miss this and the board receives Status: 2 over the socket and "Completed" over
// REST for the same flight.
builder.Services
    .AddSignalR()
    .AddJsonProtocol(options =>
        options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "Smart Gate Assignment API",
    Version = "v1",
    Description = "Assigns arriving flights to gates that match their aircraft size and terminal."
}));

// Named origin instead of AllowAnyOrigin: one word shorter, and it would let every site
// the operator's browser visits call this API on their behalf.
// TODO: For production, read the allowed origins from configuration — a hardcoded
// localhost is a deployment-time failure waiting to happen.
builder.Services.AddCors(options => options.AddPolicy(FidsCorsPolicy, policy => policy
    .WithOrigins("http://localhost:3000")
    .AllowAnyHeader()
    .AllowAnyMethod()
    // Required by SignalR's negotiate handshake. It is also why the origin above must stay
    // explicit: the CORS spec forbids credentials together with a wildcard origin.
    .AllowCredentials()));

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
// Required for the parameterless UseExceptionHandler() below to resolve its options.
builder.Services.AddProblemDetails();

// Each layer registers itself; the composition root names layers, not their internals.
// That is what stops this file from becoming the place that knows about every class.
builder.Services.AddDataLayer(useInMemory: true);
builder.Services.AddApplicationLayer();

// The Application layer declares the port; the API is the only place that knows it is
// served by a WebSocket. Singleton because IHubContext is itself safe to hold.
builder.Services.AddSingleton<IOperationsNotifier, SignalROperationsNotifier>();

builder.Services.AddHostedService<FlightSimulationBackgroundService>();

var app = builder.Build();

// Awaited before the first request rather than fired off in the background: an empty
// board on the first page load would look like a bug to whoever is watching.
await app.Services.InitializeDatabaseAsync();

// Order is load-bearing, not stylistic. Request logging sits OUTSIDE the exception
// handler so it reads the status after translation. Swap these two lines and every full
// apron is logged as a 500 at Error level — the on-call engineer gets paged by ordinary
// traffic, and the alert is a lie.
app.UseSerilogRequestLogging();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Ahead of the endpoints: the preflight OPTIONS never reaches a controller, so the
// policy has to answer it from the pipeline.
app.UseCors(FidsCorsPolicy);

app.MapControllers();
app.MapHub<GateOperationsHub>(GateOperationsHub.Route);

app.Run();

// The policy name is declared once and referenced by both AddCors and UseCors. A typo in
// a repeated string literal would not fail the build — it would silently disable CORS.
public partial class Program
{
    private const string FidsCorsPolicy = "FidsFrontend";
}
