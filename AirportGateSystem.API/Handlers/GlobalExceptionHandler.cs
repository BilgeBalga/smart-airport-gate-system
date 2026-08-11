using System.Diagnostics;
using AirportGateSystem.Application.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AirportGateSystem.API.Handlers;

/// <summary>
/// Translates unhandled exceptions into RFC 9457 ProblemDetails responses. Centralising
/// this is what lets controllers stay free of try-catch: the mapping from exception type
/// to status code is a cross-cutting policy, and duplicating it per action guarantees the
/// copies eventually disagree.
/// </summary>
internal sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string BadRequestType = "https://tools.ietf.org/html/rfc9110#section-15.5.1";
    private const string NotFoundType = "https://tools.ietf.org/html/rfc9110#section-15.5.5";
    private const string ConflictType = "https://tools.ietf.org/html/rfc9110#section-15.5.10";
    private const string ServerErrorType = "https://tools.ietf.org/html/rfc9110#section-15.6.1";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problemDetails = Translate(exception);

        problemDetails.Instance = httpContext.Request.Path;
        problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = problemDetails.Status!.Value;

        // The <object> is deliberate. System.Text.Json serialises the declared type, so
        // writing this as ProblemDetails would silently drop the "errors" dictionary of a
        // ValidationProblemDetails and the client would receive a 400 with no field detail.
        await httpContext.Response.WriteAsJsonAsync<object>(
            problemDetails,
            options: null,
            contentType: "application/problem+json",
            cancellationToken);

        return true;
    }

    private ProblemDetails Translate(Exception exception)
    {
        switch (exception)
        {
            case NoAvailableGateException noAvailableGate:
                // Not logged here on purpose: GateAssignmentService already recorded it
                // with the full flight context, and logging it twice would double-count
                // the rejection rate in any dashboard built on these logs.
                return new ProblemDetails
                {
                    Type = BadRequestType,
                    Title = "No available gate",
                    Status = StatusCodes.Status400BadRequest,
                    Detail = noAvailableGate.Message
                };

            case ResourceNotFoundException notFound:
                // Not logged at all. A caller asking for an id that does not exist is
                // routine traffic, and logging it would let anyone fill the log by
                // walking identifiers.
                return new ProblemDetails
                {
                    Type = NotFoundType,
                    Title = "Resource not found",
                    Status = StatusCodes.Status404NotFound,
                    Detail = notFound.Message
                };

            case FlightStateConflictException conflict:
                // Warning rather than Error: the request was legitimate, but the resource
                // moved on. A burst of these usually means two operators are working the
                // same flight, which is worth seeing without being an incident.
                logger.LogWarning("State conflict rejected: {Reason}", conflict.Message);

                return new ProblemDetails
                {
                    Type = ConflictType,
                    Title = "Conflicting flight state",
                    Status = StatusCodes.Status409Conflict,
                    Detail = conflict.Message
                };

            case ValidationException validation:
                // Flattened rather than logging Message directly: that property is
                // multi-line, and one request spanning several log lines defeats grep and
                // breaks correlation in any structured log aggregator.
                logger.LogWarning(
                    "Request rejected by validation: {ValidationErrors}",
                    string.Join("; ", validation.Errors.Select(f => $"{f.PropertyName}: {f.ErrorMessage}")));

                var errors = validation.Errors
                    .GroupBy(failure => failure.PropertyName)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Select(failure => failure.ErrorMessage).ToArray());

                return new ValidationProblemDetails(errors)
                {
                    Type = BadRequestType,
                    Title = "One or more validation errors occurred.",
                    Status = StatusCodes.Status400BadRequest
                };

            default:
                logger.LogError(exception, "Unhandled exception while processing the request");

                return new ProblemDetails
                {
                    Type = ServerErrorType,
                    Title = "An unexpected error occurred",
                    Status = StatusCodes.Status500InternalServerError,
                    // Vague by design. Stack traces and connection strings in an error
                    // body are reconnaissance for an attacker; the trace id lets support
                    // find the real cause in the logs without exposing it here.
                    Detail = "The request could not be processed. Please contact support with the trace id."
                };
        }
    }
}
