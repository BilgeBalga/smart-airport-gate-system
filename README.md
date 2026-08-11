# Smart Airport Gate Assignment System

A gate allocation service for arriving flights, built as a Clean Architecture reference
implementation with a live Flight Information Display System (FIDS) front end.

When a flight is announced, the system picks a stand for it automatically. A gate is
eligible only if it is free, serves the same terminal as the flight, and can physically
take the aircraft. If nothing fits, the request is rejected with a reason the operator
can act on rather than a generic failure.

---

## The allocation rule

Two constraints decide whether a stand can take a flight:

| Constraint | Rule |
| --- | --- |
| **Terminal** | Must match exactly. There is no customs and immigration path between the domestic and international piers, so a domestic flight can never use an international stand. |
| **Aircraft size** | The stand rating must be greater than or equal to the aircraft. A wide-body cannot park on a narrow-body stand; a narrow-body physically fits anywhere. |

Among the eligible stands the system picks the **smallest one that still fits**. This is
the part worth calling out: a first-match implementation would happily park an A320 on a
wide-body pier and leave the next long-haul arrival with nowhere to go. Sorting by
capacity ascending keeps the scarce wide-body stands free for the traffic that needs them.

A stand is taken out of the pool the moment a flight is assigned to it.

### Seeded apron

The in-memory database is seeded at startup with a small but realistic apron:

| Gate | Terminal | Max aircraft | Status |
| --- | --- | --- | --- |
| A1 | International | Wide-body | In service |
| A2 | International | Wide-body | In service |
| A3 | International | Narrow-body | In service |
| B1 | Domestic | Narrow-body | In service |
| B2 | Domestic | Narrow-body | In service |
| C1 | Domestic | Wide-body | **Out of service** |

C1 ships as unavailable on purpose: it makes the "no suitable gate" path reachable in a
demo without having to fill the apron first. A domestic wide-body arrival is always
rejected, and a third domestic narrow-body arrival exhausts B1 and B2.

---

## Live simulation

The board is not a static screenshot. Opening the dashboard shows a working apron
immediately, and it keeps moving on its own.

**Seeded arrivals.** Three flights (TK1903, LH1323, XQ456) are placed on B1, A1 and A3 at
startup, so the first page load is never an empty table. They are stamped relative to
startup rather than through EF Core's `HasData`: `HasData` accepts compile-time constants
only, and a flight pinned to a fixed past timestamp would be recycled by the release job
on its first pass — leaving exactly the empty board the seed exists to prevent.

**Arrival simulator.** `FlightSimulationBackgroundService` is a hosted service that ticks
every 15 seconds on a `PeriodicTimer`. Each tick opens its own DI scope — the service is a
singleton, the `DbContext` behind it is scoped — releases whatever has finished, then
announces one randomly generated arrival with a real IATA carrier prefix. Roughly one
arrival in four is a wide-body, which keeps the two wide-body stands from thrashing.

**Turnaround and release.** `ReleaseOldFlightsAsync` completes every flight older than the
turnaround window and hands its stand back to the pool. Without it the apron would fill
after six arrivals and every later arrival would be rejected forever.

The demo turnaround window is one minute (`GateAssignmentService.TurnaroundWindow`) against
a real-world 30–90. At one arrival per 15 seconds this settles at about four aircraft on
stand against five usable gates, so the system runs close to saturation on purpose:
rejections appear in the logs regularly and demonstrate the allocation rule working rather
than a board that never says no. Both constants are single-line changes if a calmer or
busier apron is wanted.

A completed flight keeps its `AssignedGateId` as the historical record of which stand it
used; only `IsAvailable` governs allocation.

---

## Tech stack

**Backend**

- .NET 8 (`net8.0`), C# 12
- Clean Architecture — four projects, dependencies point inward only
- Entity Framework Core 8 — In-Memory provider for the demo, SQLite behind a single flag
- FluentValidation 11
- Serilog — structured console logging
- Swashbuckle / Swagger UI
- `BackgroundService` hosted service driving the arrival simulation

**Frontend**

- Next.js 16.3 (App Router, Turbopack)
- React 19
- TypeScript 5
- Tailwind CSS v4

**Tooling**

- Docker Compose — one command brings up both services

---

## Architecture

```
AirportGateSystem.Core          Entities, enums, repository and unit-of-work contracts.
        ▲                       Zero dependencies — no EF Core, no ASP.NET.
        │
AirportGateSystem.Data          EF Core DbContext, entity configurations, seed data,
        ▲                       generic repository and unit-of-work implementations.
        │
AirportGateSystem.Application   DTOs, validators, the gate assignment use case.
        ▲                       Knows Core, knows nothing about HTTP.
        │
AirportGateSystem.API           Controllers, global exception handler, arrival simulator,
                                composition root.
```

Every layer registers its own services through an `AddDataLayer()` /
`AddApplicationLayer()` extension method, so the composition root in `Program.cs` names
the layers without knowing what is inside them.

---

## Architectural decisions

### Why the read path does not use `Include`

`GetAllFlightsAsync` needs each flight together with its gate number. The obvious
implementation is `.Include(f => f.AssignedGate)` — but `Include` is an EF Core extension
method, and calling it would make the Application layer reference the ORM. Every use case
written afterwards would inherit that dependency, and swapping the persistence technology
would stop being a Data-layer concern.

Instead the service loads flights and gates through the repository contracts and resolves
the gate numbers in memory against a dictionary. The gate list is a small, slow-moving
lookup table, so the cost is one extra query and the Application layer stays free of EF
Core entirely.

This is a deliberate trade-off, not an oversight. If the gate table ever grew to a size
where this mattered, the correct fix would be to add an include-capable method to
`IGenericRepository<T>` — the abstraction absorbs the change, the use case does not.

The mapping helper takes the gate number as an explicit parameter rather than reading
`flight.AssignedGate?.GateNumber`. Reading the navigation property would make "no gate
assigned" and "gate not loaded" indistinguishable — both would silently render as `null`.

### Why the repository interface is only four methods

`IGenericRepository<T>` exposes `GetAllAsync`, `FindAsync`, `AddAsync` and `Update`, and
nothing else. Earlier drafts carried the usual full CRUD surface — `GetByIdAsync`,
`FirstOrDefaultAsync`, `AnyAsync`, `Remove`, and an `IQueryable` escape hatch — none of
which any use case ever called.

Speculative API surface is not free: every method is code that must be read, kept
compiling, and eventually tested, while contributing nothing. It was removed rather than
left in place on the theory that something might need it one day. Adding a method back
when a use case actually requires it is a two-line change; carrying five unused ones
through every future refactor is not.

### Why FluentValidation lives in the Application layer

The validators are not wired into the ASP.NET model-binding pipeline. `IValidator<T>` is
injected into `GateAssignmentService`, and validation is the first step of the use case:

```csharp
await validator.ValidateAndThrowAsync(dto, cancellationToken);
```

A rule such as "a flight number is at least three characters" is a property of the domain,
not of the HTTP endpoint that happens to carry it today. Validating inside the use case
means the rule holds no matter who calls it — a controller, a background job importing a
schedule file, or a future gRPC endpoint. Wiring it into MVC would have made the rule an
artifact of one transport.

The data annotations that originally sat on `FlightCreateDto` were removed when the
validator was introduced. Keeping both would have meant two sources of truth for the same
question, and they had already started to disagree on the minimum length.

### Global exception handling

The API implements `IExceptionHandler` (the .NET 8 mechanism) in `GlobalExceptionHandler`.
There is not a single `try-catch` block in the controller — the exception type decides the
response:

| Exception | Status | Body |
| --- | --- | --- |
| `NoAvailableGateException` | 400 | `ProblemDetails` with the reason |
| `ValidationException` | 400 | `ValidationProblemDetails` with a per-field error list |
| Anything else | 500 | Generic `ProblemDetails`; internals are never leaked |

Everything is RFC 9457 `application/problem+json`, so the front end has one shape to parse
regardless of which of the two failure modes occurred.

A full apron is an expected business outcome, not a server fault. It is answered with 400
and logged at Warning; only genuinely unexpected exceptions are logged at Error with a
stack trace.

Two details in this area are easy to get wrong:

- **Middleware order.** `UseSerilogRequestLogging()` is registered *before*
  `UseExceptionHandler()`, which puts the request logger on the outside. Registered the
  other way round, the request log sees the exception before it has been translated and
  records every business rejection as `500`, at Error level. In production that means a
  full apron pages the on-call engineer.
- **Serialization.** The handler writes the response with `WriteAsJsonAsync<object>`.
  Serializing against the declared `ProblemDetails` type would drop the `errors`
  dictionary of a `ValidationProblemDetails`, because `System.Text.Json` serializes the
  declared type by default.

### CORS

The front end is served from a different origin, so the API grants access explicitly —
scoped to the front-end origin, not opened to the world:

```csharp
policy.WithOrigins("http://localhost:3000").AllowAnyHeader().AllowAnyMethod();
```

`AllowAnyOrigin()` would have been one word shorter and would have made every site the
browser visits able to call this API. For a deployment the origin belongs in
configuration rather than in code.

### Transactional boundary

Assigning a gate touches two aggregates: the flight is created and the gate is marked
occupied. Both are staged on the same `IUnitOfWork` and written with a single
`CommitAsync`, so a failure can never leave a stand blocked by a flight that was never
saved.

---

## API

Base URL: `http://localhost:5219`. Swagger UI at `/swagger`.

### `POST /api/flights`

Registers an arriving flight and assigns it a gate.

```json
{
  "flightNumber": "TK2416",
  "aircraftSize": 1,
  "flightType": 1,
  "arrivalTime": "2026-08-12T09:30:00Z"
}
```

`aircraftSize`: `1` NarrowBody, `2` WideBody. `flightType`: `1` Domestic, `2` International.
Both accept the string form (`"NarrowBody"`) as well, and responses always use the string
form for readability.

**200 OK**

```json
{
  "id": 1,
  "flightNumber": "TK2416",
  "aircraftSize": "NarrowBody",
  "flightType": "Domestic",
  "arrivalTime": "2026-08-12T09:30:00Z",
  "gateNumber": "B1"
}
```

**400 Bad Request** — no suitable gate

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "No available gate",
  "status": 400,
  "detail": "No available gate for flight 'TK9999' (Domestic, WideBody).",
  "instance": "/api/flights",
  "traceId": "00-b1bb638786bb3e9d29ee52c87142cd75-dc5e2fba0e6a003a-00"
}
```

**400 Bad Request** — validation

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "FlightNumber": ["Flight number must be at least 3 characters long."]
  }
}
```

### `GET /api/flights`

Returns the active flights with their assigned gates, ordered by arrival time. Completed
flights are excluded — their stands are back in the pool, and including them would grow
the board without bound while the simulation runs. A flight still waiting for a stand is
returned with `"gateNumber": null` rather than being hidden.

---

## Front end

A single-screen operations dashboard: the arrivals table on the left, the dispatch form on
the right, both as white cards on a warm off-white background with a navy and corporate
blue palette.

- Polls `GET /api/flights` every 3 seconds. Polling was chosen over SignalR deliberately:
  an arrivals board tolerates three seconds of staleness, and a stateless request per tick
  is cheaper than a persistent connection per screen plus its reconnection handling.
- Assigned gates render as blue badges; a flight awaiting a stand shows a grey `Pending`
  badge
- A rejected assignment surfaces the API's own message in a muted red alert, so a
  validation failure and a full apron read differently
- If the API is unreachable the board keeps the last known state and switches the status
  chip to `Disconnected` rather than blanking out — an operations display that empties
  itself during a network blip is worse than one that is briefly stale

---

## Running the project

### With Docker (recommended)

```bash
docker compose up --build
```

- FIDS board: <http://localhost:3000>
- Swagger UI: <http://localhost:5219/swagger>

Both images are built from `dockerfile_inline` blocks inside `docker-compose.yml`; there
are no separate Dockerfiles to keep in sync. The API is published into the ASP.NET runtime
image rather than the SDK image.

### Without Docker

Requires the .NET 8 SDK and Node.js 20 or newer.

Terminal 1 — API:

```bash
dotnet run --project AirportGateSystem.API
```

Terminal 2 — front end:

```bash
cd airport-fids-ui && npm install && npm run dev
```

If the API fails to start with `address already in use`, an earlier instance is still
holding the port:

```bash
lsof -nP -iTCP:5219 -sTCP:LISTEN
```

---

## Data persistence

The demo runs on the EF Core **In-Memory** provider, so the apron resets to its seeded
state on every restart — convenient for a walkthrough, and no database server to install.

SQLite is already wired up and switching is a one-flag change in `Program.cs`:

```csharp
builder.Services.AddDataLayer(useInMemory: false);
```

Both providers have been verified against the seed data and the flight-to-gate
relationship. For a persistent deployment, `EnsureCreated()` in
`InitializeDatabaseAsync()` should be replaced with `MigrateAsync()` so the schema can be
versioned.

---

## Known limitations

These are deliberate scope decisions for an MVP, listed so they are not mistaken for
oversights:

- **No concurrency control.** Reading a gate as available and writing the assignment are
  not one atomic operation, so two simultaneous callers can be handed the same stand. A
  production system needs optimistic concurrency (`RowVersion` on `Gate`) or a per-gate
  lock. This is the first thing to fix before running more than one instance.
- **Gates are released on a timer, not on departure.** `ReleaseOldFlightsAsync` frees a
  stand once the turnaround window elapses. Real operations would release on an actual
  departure event, and a `PATCH /api/flights/{id}/release` endpoint would let a controller
  do it by hand.
- **No duplicate flight number check.** The same flight can be registered twice.
- **`arrivalTime` is not user-supplied from the UI.** The form has three fields, so the
  front end stamps the request with the current time. The API accepts any timestamp.
- **The simulator runs in every environment.** There is no configuration flag to disable
  it, so a manual walkthrough happens against a board that is also moving on its own.
- **No automated test suite.** Behaviour was verified end to end through HTTP requests and
  the browser rather than through unit tests. A test project targeting
  `GateAssignmentService` with an in-memory `IUnitOfWork` would be the first addition.

Four `TODO` notes in the code mark the same ground from the inside: optimistic concurrency
in `GateAssignmentService`, `MigrateAsync` over `EnsureCreatedAsync` in the Data layer,
configuration-driven CORS origins in `Program.cs`, and `NEXT_PUBLIC_API_URL` in the front
end.
