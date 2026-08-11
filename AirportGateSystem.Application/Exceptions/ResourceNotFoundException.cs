namespace AirportGateSystem.Application.Exceptions;

/// <summary>
/// A requested resource does not exist. Distinct from a validation failure: the request
/// was well-formed, so it maps to 404 rather than 400 and tells the caller to stop
/// retrying with the same identifier.
/// </summary>
public sealed class ResourceNotFoundException(string resource, object identifier)
    : Exception($"{resource} '{identifier}' was not found.");
