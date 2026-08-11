"use client";

import { useCallback, useEffect, useState } from "react";
import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";

// TODO: For production, read this from NEXT_PUBLIC_API_URL. A hardcoded localhost works
// only because the browser and the API happen to share a host in the demo.
const API_BASE = "http://localhost:5219";
const FLIGHTS_URL = `${API_BASE}/api/flights`;
const GATES_URL = `${API_BASE}/api/gates`;
const HUB_URL = `${API_BASE}/hubs/gate-operations`;

// The board only ever shows live traffic, and the apron cannot hold more stands than it
// has. One generous page is therefore the whole working set — pagination exists on the
// API for history and reporting, not for this screen.
const BOARD_PAGE_SIZE = 50;

type FlightStatus = "Scheduled" | "Completed" | "Cancelled";

type Flight = {
  id: number;
  flightNumber: string;
  aircraftSize: string;
  flightType: string;
  arrivalTime: string;
  gateNumber: string | null;
  status: FlightStatus;
  releasedAt: string | null;
};

type Gate = {
  gateNumber: string;
  supportedSize: string;
  supportedType: string;
  isAvailable: boolean;
  isOperational: boolean;
  canAcceptTraffic: boolean;
};

type PagedResult<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
};

/** RFC 9457 payload the API returns for validation, business and conflict failures. */
type ProblemDetails = {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
};

type ConnectionState = "connecting" | "live" | "reconnecting" | "offline";

const AIRCRAFT_SIZES = [
  { value: "1", label: "Narrow-body" },
  { value: "2", label: "Wide-body" },
];

const FLIGHT_TYPES = [
  { value: "1", label: "Domestic" },
  { value: "2", label: "International" },
];

/**
 * Presentation-only translation of the API's PascalCase enum names. Mapped rather than
 * regex-split so an unrecognised value falls through to the raw string instead of being
 * mangled — the board should degrade readably if the API adds a category.
 */
const DISPLAY_LABELS: Record<string, string> = {
  NarrowBody: "Narrow-body",
  WideBody: "Wide-body",
  Domestic: "Domestic",
  International: "International",
};

function toDisplayLabel(value: string): string {
  return DISPLAY_LABELS[value] ?? value;
}

function formatArrival(iso: string): string {
  const parsed = new Date(iso);
  return Number.isNaN(parsed.getTime())
    ? "--:--"
    : parsed.toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit" });
}

/**
 * The API answers a rejection with one of two ProblemDetails shapes — per-field `errors`
 * for validation, a single `detail` for a business rule or a state conflict. Both are
 * collapsed here so the alert component never has to know which failure it is rendering.
 */
function describeProblem(problem: ProblemDetails): string {
  const validationMessages = problem.errors
    ? Object.values(problem.errors).flat()
    : [];

  if (validationMessages.length > 0) {
    return validationMessages.join(" ");
  }

  return problem.detail ?? problem.title ?? "The request was rejected.";
}

const byArrival = (a: Flight, b: Flight) => a.arrivalTime.localeCompare(b.arrivalTime);

/**
 * Applies one pushed flight to the board. A flight that has left Scheduled no longer holds
 * a stand, so it drops off rather than lingering as a completed row — the same rule the
 * API applies to its own board query, kept in sync deliberately.
 */
function mergeFlight(current: Flight[], incoming: Flight): Flight[] {
  const remaining = current.filter((flight) => flight.id !== incoming.id);

  return incoming.status === "Scheduled"
    ? [...remaining, incoming].sort(byArrival)
    : remaining;
}

function mergeGate(current: Gate[], incoming: Gate): Gate[] {
  const isKnown = current.some((gate) => gate.gateNumber === incoming.gateNumber);

  return isKnown
    ? current.map((gate) => (gate.gateNumber === incoming.gateNumber ? incoming : gate))
    : [...current, incoming].sort((a, b) => a.gateNumber.localeCompare(b.gateNumber));
}

export default function GateOperationsPage() {
  const [flights, setFlights] = useState<Flight[]>([]);
  const [gates, setGates] = useState<Gate[]>([]);
  const [flightNumber, setFlightNumber] = useState("");
  const [aircraftSize, setAircraftSize] = useState("1");
  const [flightType, setFlightType] = useState("1");
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [connection, setConnection] = useState<ConnectionState>("connecting");
  const [now, setNow] = useState<Date | null>(null);

  /**
   * One REST read to establish the current state. The hub only carries deltas, so a client
   * that joined mid-stream would otherwise render an empty board until something happened.
   * Also re-run after a reconnect, since events raised while the socket was down are gone.
   */
  const loadBoard = useCallback(async () => {
    try {
      const [flightsResponse, gatesResponse] = await Promise.all([
        fetch(`${FLIGHTS_URL}?status=Scheduled&pageSize=${BOARD_PAGE_SIZE}`, { cache: "no-store" }),
        fetch(GATES_URL, { cache: "no-store" }),
      ]);

      if (!flightsResponse.ok || !gatesResponse.ok) {
        throw new Error("Board request failed");
      }

      const page = (await flightsResponse.json()) as PagedResult<Flight>;
      setFlights([...page.items].sort(byArrival));
      setGates((await gatesResponse.json()) as Gate[]);
    } catch {
      // The last known board is left on screen rather than cleared. An operations display
      // that empties itself during a network blip is worse than one that is briefly stale,
      // so the failure is surfaced through the status indicator instead of the data.
      setConnection("offline");
    }
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    void loadBoard();
  }, [loadBoard]);

  useEffect(() => {
    const hub = new HubConnectionBuilder()
      .withUrl(HUB_URL)
      // Exponential backoff by default. Left to the client library rather than
      // hand-rolled: reconnect storms after a server restart are the failure mode, and
      // this is the part everyone gets wrong writing it themselves.
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    hub.on("ReceiveFlightUpdate", (flight: Flight) =>
      setFlights((current) => mergeFlight(current, flight)),
    );

    hub.on("ReceiveGateUpdate", (gate: Gate) =>
      setGates((current) => mergeGate(current, gate)),
    );

    hub.onreconnecting(() => setConnection("reconnecting"));
    hub.onclose(() => setConnection("offline"));

    hub.onreconnected(() => {
      setConnection("live");
      void loadBoard();
    });

    let disposed = false;

    const started = hub
      .start()
      .then(() => {
        if (!disposed) setConnection("live");
      })
      .catch(() => {
        if (!disposed) setConnection("offline");
      });

    return () => {
      disposed = true;

      // Stopping mid-negotiation makes start() reject with "the connection was stopped
      // during negotiation". React's development double-invoke of effects hits exactly
      // that window, so the teardown waits for the handshake to settle first.
      void started.finally(() => {
        if (hub.state !== HubConnectionState.Disconnected) {
          void hub.stop();
        }
      });
    };
  }, [loadBoard]);

  // Initialised in an effect, not in useState: the server would render one timestamp and
  // the client another, which is a hydration mismatch.
  // The 10s interval is deliberate too — the label is minute-precision, and a per-second
  // tick would re-render the entire board, table included, for a value that never changed.
  useEffect(() => {
    const tick = () => setNow(new Date());

    tick();
    const timer = setInterval(tick, 10_000);
    return () => clearInterval(timer);
  }, []);

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setIsSubmitting(true);
    setError(null);
    setSuccess(null);

    try {
      const response = await fetch(FLIGHTS_URL, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          flightNumber,
          aircraftSize: Number(aircraftSize),
          flightType: Number(flightType),
          // Stamped client-side because the form has no time field: an operator announces
          // an arrival at the moment it happens. ISO-8601 in UTC, since the API stores UTC
          // and the board converts to local time on display.
          arrivalTime: new Date().toISOString(),
        }),
      });

      if (!response.ok) {
        const problem = (await response.json()) as ProblemDetails;
        setError(describeProblem(problem));
        return;
      }

      const assigned = (await response.json()) as Flight;
      setSuccess(`Flight ${assigned.flightNumber} assigned to gate ${assigned.gateNumber}.`);
      setFlightNumber("");

      // No refetch here. The server broadcasts this same assignment over the hub, and
      // fetching as well would render it twice for one event.
    } catch {
      setError("Cannot reach the gate assignment service.");
    } finally {
      setIsSubmitting(false);
    }
  }

  async function handleRelease(flight: Flight) {
    setError(null);
    setSuccess(null);

    try {
      const response = await fetch(`${FLIGHTS_URL}/${flight.id}/release`, { method: "PATCH" });

      if (!response.ok) {
        const problem = (await response.json()) as ProblemDetails;
        setError(describeProblem(problem));
        return;
      }

      setSuccess(`Flight ${flight.flightNumber} released from gate ${flight.gateNumber}.`);
    } catch {
      setError("Cannot reach the gate assignment service.");
    }
  }

  const timeLabel =
    now?.toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit" }) ?? "--:--";
  const dateLabel =
    now?.toLocaleDateString("en-GB", { weekday: "short", day: "numeric", month: "short" }) ?? "";

  const statusChip = {
    live: { label: "Live", dot: "bg-emerald-500", text: "bg-emerald-50 text-emerald-700" },
    connecting: { label: "Connecting", dot: "bg-slate-400", text: "bg-slate-100 text-slate-600" },
    reconnecting: { label: "Reconnecting", dot: "bg-amber-500", text: "bg-amber-50 text-amber-700" },
    offline: { label: "Disconnected", dot: "bg-rose-500", text: "bg-rose-50 text-rose-700" },
  }[connection];

  const availableGates = gates.filter((gate) => gate.canAcceptTraffic).length;

  return (
    <div className="min-h-screen bg-[#F7F5F1] font-sans text-slate-800">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3 px-4 py-4 sm:px-6 sm:py-5">
          <div className="flex min-w-0 items-center gap-3">
            <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-blue-900 text-xs font-semibold text-white sm:h-10 sm:w-10 sm:text-sm">
              AYT
            </div>
            <div className="min-w-0">
              <h1 className="truncate text-base font-semibold tracking-tight text-blue-950 sm:text-lg">
                Gate Operations
              </h1>
              <p className="truncate text-xs text-slate-500 sm:text-sm">
                Antalya International Airport — Arrivals
              </p>
            </div>
          </div>

          <div className="flex items-center gap-3 sm:gap-5">
            <span
              className={`inline-flex items-center gap-2 rounded-full px-2.5 py-1 text-xs font-medium ${statusChip.text}`}
            >
              <span className={`h-1.5 w-1.5 rounded-full ${statusChip.dot}`} />
              {statusChip.label}
            </span>

            <div className="text-right">
              <p className="text-[10px] font-medium tracking-wider text-slate-400 uppercase sm:text-[11px]">
                Local time
              </p>
              <p className="text-sm text-blue-950">
                <span className="font-semibold tabular-nums">{timeLabel}</span>
                {dateLabel && (
                  <span className="hidden font-normal text-slate-500 sm:inline"> · {dateLabel}</span>
                )}
              </p>
            </div>
          </div>
        </div>
      </header>

      <main className="mx-auto grid max-w-7xl gap-4 px-4 py-6 sm:gap-6 sm:px-6 sm:py-8 lg:grid-cols-3">
        <section className="min-w-0 lg:col-span-2">
          <div className="overflow-hidden rounded-xl bg-white shadow-lg ring-1 ring-slate-900/5">
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 px-4 py-4 sm:px-6">
              <div className="min-w-0">
                <h2 className="font-semibold tracking-tight text-blue-950">Arrivals Board</h2>
                <p className="mt-0.5 text-sm text-slate-500">
                  {flights.length} on stand · {availableGates} gate
                  {availableGates === 1 ? "" : "s"} free
                </p>
              </div>
              <span className="hidden text-xs text-slate-400 sm:block">Live via SignalR</span>
            </div>

            <table className="w-full border-collapse text-left">
              <thead>
                <tr className="bg-blue-900 text-xs font-medium tracking-wider text-blue-50 uppercase">
                  <th className="px-4 py-3 sm:px-6">Flight</th>
                  {/* Aircraft and terminal fold into the flight cell below md; a phone
                      cannot show five columns without either scrolling sideways or
                      shrinking the two numbers an operator actually reads. */}
                  <th className="hidden px-6 py-3 md:table-cell">Aircraft</th>
                  <th className="hidden px-6 py-3 md:table-cell">Type</th>
                  <th className="px-2 py-3 sm:px-6">Arrival</th>
                  <th className="px-4 py-3 text-right sm:px-6">Gate</th>
                  <th className="px-2 py-3 text-right sm:px-6">
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {flights.length === 0 ? (
                  <tr>
                    <td colSpan={6} className="px-4 py-16 text-center sm:px-6 sm:py-20">
                      <p className="font-medium text-slate-600">No flights on stand</p>
                      <p className="mt-1 text-sm text-slate-400">
                        Assign a gate from the panel to get started.
                      </p>
                    </td>
                  </tr>
                ) : (
                  flights.map((flight) => (
                    <tr
                      key={flight.id}
                      className="border-b border-slate-100 transition-colors odd:bg-white even:bg-[#FBFAF7] hover:bg-blue-50/40"
                    >
                      <td className="px-4 py-3 sm:px-6 sm:py-4">
                        <span className="font-semibold tracking-tight text-blue-950">
                          {flight.flightNumber}
                        </span>
                        <span className="mt-0.5 block text-xs text-slate-500 md:hidden">
                          {toDisplayLabel(flight.aircraftSize)} ·{" "}
                          {toDisplayLabel(flight.flightType)}
                        </span>
                      </td>
                      <td className="hidden px-6 py-4 text-sm text-slate-600 md:table-cell">
                        {toDisplayLabel(flight.aircraftSize)}
                      </td>
                      <td className="hidden px-6 py-4 text-sm text-slate-600 md:table-cell">
                        {toDisplayLabel(flight.flightType)}
                      </td>
                      <td className="px-2 py-3 tabular-nums text-slate-700 sm:px-6 sm:py-4">
                        {formatArrival(flight.arrivalTime)}
                      </td>
                      <td className="px-4 py-3 text-right sm:px-6 sm:py-4">
                        {flight.gateNumber ? (
                          <span className="inline-flex rounded-full bg-blue-100 px-2.5 py-1 text-sm font-semibold text-blue-800 sm:px-3">
                            {flight.gateNumber}
                          </span>
                        ) : (
                          <span className="inline-flex rounded-full bg-slate-100 px-2.5 py-1 text-sm font-medium text-slate-500 sm:px-3">
                            Pending
                          </span>
                        )}
                      </td>
                      <td className="px-2 py-3 text-right sm:px-6 sm:py-4">
                        <button
                          type="button"
                          onClick={() => void handleRelease(flight)}
                          className="rounded-md px-2 py-1 text-xs font-medium text-blue-700 transition-colors hover:bg-blue-50 hover:text-blue-900"
                        >
                          Release
                        </button>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </section>

        <div className="flex min-w-0 flex-col gap-4 sm:gap-6">
          <section className="rounded-xl bg-white shadow-lg ring-1 ring-slate-900/5">
            <div className="border-b border-slate-100 px-4 py-4 sm:px-6">
              <h2 className="font-semibold tracking-tight text-blue-950">Assign a Gate</h2>
              <p className="mt-0.5 text-sm text-slate-500">
                The system selects the smallest suitable stand.
              </p>
            </div>

            <form onSubmit={handleSubmit} className="flex flex-col gap-4 px-4 py-5 sm:gap-5 sm:px-6">
              <label className="flex flex-col gap-1.5">
                <span className="text-sm font-medium text-slate-700">Flight number</span>
                <input
                  value={flightNumber}
                  onChange={(event) => setFlightNumber(event.target.value)}
                  placeholder="TK2416"
                  className="w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-slate-800 outline-none transition placeholder:text-slate-400 focus:border-blue-900 focus:ring-2 focus:ring-blue-900/20"
                />
              </label>

              <label className="flex flex-col gap-1.5">
                <span className="text-sm font-medium text-slate-700">Aircraft size</span>
                <select
                  value={aircraftSize}
                  onChange={(event) => setAircraftSize(event.target.value)}
                  className="w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-slate-800 outline-none transition focus:border-blue-900 focus:ring-2 focus:ring-blue-900/20"
                >
                  {AIRCRAFT_SIZES.map((option) => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </select>
              </label>

              <label className="flex flex-col gap-1.5">
                <span className="text-sm font-medium text-slate-700">Flight type</span>
                <select
                  value={flightType}
                  onChange={(event) => setFlightType(event.target.value)}
                  className="w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-slate-800 outline-none transition focus:border-blue-900 focus:ring-2 focus:ring-blue-900/20"
                >
                  {FLIGHT_TYPES.map((option) => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </select>
              </label>

              <button
                type="submit"
                disabled={isSubmitting}
                className="w-full rounded-lg bg-blue-700 px-4 py-2.5 text-sm font-semibold text-white transition-colors hover:bg-blue-800 focus:ring-2 focus:ring-blue-900/30 focus:outline-none disabled:cursor-not-allowed disabled:bg-blue-700/50"
              >
                {isSubmitting ? "Assigning…" : "Assign Gate"}
              </button>
            </form>

            {(error || success) && (
              <div className="px-4 pb-5 sm:px-6 sm:pb-6">
                {error && (
                  <div
                    role="alert"
                    className="rounded-lg border border-rose-200 bg-rose-50 px-4 py-3"
                  >
                    <p className="text-sm font-semibold text-rose-900">Request rejected</p>
                    <p className="mt-1 text-sm leading-relaxed break-words text-rose-800">
                      {error}
                    </p>
                  </div>
                )}

                {success && (
                  <div className="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3">
                    <p className="text-sm break-words text-emerald-900">{success}</p>
                  </div>
                )}
              </div>
            )}
          </section>

          <section className="rounded-xl bg-white shadow-lg ring-1 ring-slate-900/5">
            <div className="border-b border-slate-100 px-4 py-4 sm:px-6">
              <h2 className="font-semibold tracking-tight text-blue-950">Stand Status</h2>
              <p className="mt-0.5 text-sm text-slate-500">
                Maintenance is set through <code className="text-xs">PATCH /api/gates</code>.
              </p>
            </div>

            <ul className="grid grid-cols-2 gap-2 px-4 py-4 sm:grid-cols-3 sm:px-6 lg:grid-cols-2">
              {gates.map((gate) => {
                const tone = !gate.isOperational
                  ? "border-amber-200 bg-amber-50 text-amber-800"
                  : gate.isAvailable
                    ? "border-emerald-200 bg-emerald-50 text-emerald-800"
                    : "border-slate-200 bg-slate-50 text-slate-600";

                const label = !gate.isOperational
                  ? "Maintenance"
                  : gate.isAvailable
                    ? "Free"
                    : "Occupied";

                return (
                  <li
                    key={gate.gateNumber}
                    className={`rounded-lg border px-3 py-2 ${tone}`}
                  >
                    <p className="text-sm font-semibold">{gate.gateNumber}</p>
                    <p className="text-xs">{label}</p>
                  </li>
                );
              })}
            </ul>
          </section>
        </div>
      </main>
    </div>
  );
}
