---
paths:
  - "src/backend/**/*.cs"
---

# Backend rules (VSA modular monolith)

- One folder per use case: `Features/<UseCase>/` with endpoint, command or query record, Wolverine handler,
  validator and response DTO. A slice owns its whole path down to the database.
- Endpoints are Minimal APIs and contain no logic: bind the request, call
  `bus.InvokeForCurrentTenantAsync<Result<T>>(tenant, command, ct)`, map the result with `ToHttpResult()`. Never call
  `InvokeAsync` or `InvokeForTenantAsync` directly (architecture test).
  Exception: Tenancy onboarding runs without Wolverine because no tenant exists yet (ADR-0018); enforced by the
  architecture allow-list.
- Handlers are plain classes with a `Handle` method (Wolverine convention) and return `Result<T>`.
- Expected failures (validation, business rule, not found, conflict) are `Error` values from BuildingBlocks.
  Throw only for unexpected faults. Never use exceptions for control flow.
- The global `IExceptionHandler` maps unexpected exceptions to RFC 9457 ProblemDetails with a correlation id.
  Never leak stack traces, SQL or CSV content.
- Reference another module only through its `*.Contracts` project. Communicate through integration events
  published via the Wolverine outbox. No cross-schema joins, foreign keys or shared DbContext.
- Each module owns one DbContext, a schema named after the module (lowercase) and its own migrations history table.
- Tenant-owned entities implement `ITenantOwned`: global query filter plus a SaveChanges interceptor that sets
  `tenant_id`. The tenant always comes from `ITenantContext`, never from the request.
- Module DbContexts derive from `TenantAwareDbContext` (named filter `"Tenant"` + `TenantStampingInterceptor`),
  except Tenancy's, whose tables are global. `IgnoreQueryFilters` is banned (RS0030).
- Module endpoint groups call `.RequireAuthorization(AuthorizationPolicies.TenantMember)`, except the Tenancy group:
  it uses `ApiUser` because onboarding and `tenancy/me` serve callers without a tenant (D-374). Both policies and the
  fallback require an authenticated user whose `scp` contains `access_as_user` (D-370); only health checks,
  `/dev/token` and the API docs (`/openapi`, `/scalar`, mapped only when `Api:Docs:Enabled`) allow anonymous callers.
- Routes (D-302): module groups map under `ApiRoutes.V1` (`/api/v1/<module>`); a route test fails otherwise. API
  changes are additive only (new optional parameters, new response fields); a breaking change needs a `/api/v2`
  decision first.
- OpenAPI (D-303): every endpoint declares `WithName`, `WithSummary`, `WithDescription`, `Produces<T>` and a
  `ProducesProblem` per expected 4xx (list its error codes in the description); the module group adds `WithTags` and
  401/403. When the contract changes, run `scripts/update-openapi-snapshot.ps1` and commit `docs/api/openapi.v1.json`.
- Upload endpoints (`IFormFile`) call `.DisableAntiforgery()` only because authentication is JWT bearer, no cookies
  (D-92). They set a per-endpoint body limit (`RequestSizeLimitAttribute` metadata) and a matching `WithFormOptions`.
  Never log file names, file contents or file hashes; log the submission id and the size only (D-91).
- Rate limiting (ADR-0016): every request passes the global limiter (tenant or client IP). A new endpoint that does
  expensive work (uploads, evaluations, model calls) also requires a named policy from `RateLimitPolicies` and declares
  `ProducesProblem(429)`. Health endpoints are never rate limited (`DisableRateLimiting()`). Rate-limit and
  forwarded-header logs carry the policy and partition kind only: never tenant ids, IPs, user ids or paths with ids.
- Never call `TenantContext.SetTenant` outside the Tenancy module and the BuildingBlocks `TenantPropagationMiddleware`;
  everything else reads `ITenantContext`. Handlers get the tenant from the envelope (ADR-0009).
- One DbContext per handler. Cross-module effects go only through integration events.
- Integration events cascade from the command handler inside its transaction; never publish after the response.
  A publishing command handler returns `(Result<T>, OutgoingMessages)`: Wolverine answers
  `InvokeAsync<Result<T>>` with the first item and cascades the second through the outbox (D-155).
- Event payloads carry the data consumers need (event-carried state); consumers never call back into the publisher.
- Integration events (ADR-0009) are `sealed record`s in `FinGuard.<Module>.Contracts.Events` carrying `EventId`,
  `TenantId`, `OccurredAt`. Additive changes only (a new field appended last, ADR-0011); a breaking change is a new
  versioned type (`...V2`).
- Consumers are idempotent by `EventId`: store it with a unique index and ignore duplicates.
- Module DbContexts use the shared data source: `AddDbContext<T>((sp, o) => o.UseModuleNpgsql(
  sp.GetRequiredService<NpgsqlDataSource>(), T.Schema))`. Never a connection string in runtime code: the data source
  carries Entra tokens in Azure (D-351). Only BuildingBlocks calls `UseNpgsql` (architecture test); the string overload
  is for design-time factories and test probes.
- Module DbContext registration: singleton options (`optionsLifetime: ServiceLifetime.Singleton`),
  `TenantStampingInterceptor.Instance`, and `DisableRetry = true` in `EnrichNpgsqlDbContext`. Otherwise Wolverine code
  generation or Eager transactions fail.
- Module DbContexts are `sealed`. A module whose command handlers inject it makes it `public` (Wolverine's generated
  code needs public types, D-94); other modules still cannot reach it (they reference only Contracts). Its entities
  stay `internal` and are reached through `Set<T>()`.
- Wolverine resolves `ITenantContext` from the message scope (`AlwaysUseServiceLocationFor`, D-95). Never remove it:
  module DbContexts are service-located, and an inlined tenant context would leave them without a tenant.
- Every message type (handled message, integration event) overrides `ToString()` to return its type name and
  identifiers only, because Wolverine logs failed messages with `ToString()` (D-77, architecture test).
- Logs and message `ToString()` carry identifiers, never dates, amounts, file names or hashes.
- Use `TimeProvider`, `CancellationToken` everywhere, nullable enabled, warnings as errors.
- Logging: message templates, never string interpolation; log ids and counts, never monetary values or CSV rows.
- Do not add generic repositories or MediatR. Aggregates with repositories exist only in Compliance.
- Persistence (ADR-0007): command handlers write with EF Core through the module DbContext. Query handlers read with
  Dapper over `NpgsqlDataSource` and return read DTOs; they never load aggregates and never write.
- Query SQL is a parameterized `const string` in the query handler. No string concatenation.
- Every query on tenant-owned tables filters `tenant_id = @TenantId`, with the value from `ITenantContext`
  (EF global query filters do not apply to Dapper).
- A query reads only its own module schema. No cross-schema SQL; cross-module data comes from Contracts.
- Read queries never select `portfolio.submission_contents` (file bytes) or `portfolio.positions` unless the slice is
  about positions; they return metadata, counts and stored errors. List queries have a named cap constant and a
  deterministic order (a unique tiebreaker such as `id`) (D-100); long lists page with a keyset cursor, never
  offsets (D-299).
- Upload validation has two layers (D-112). Transport problems (no file, empty, over 5 MB, not `.csv`, bad, future
  or pre-2000 cut-off date, D-190) return 400/413 and store nothing. Content problems store a `Rejected` submission
  with its errors and answer 201; a valid file stores an `Accepted` submission with its positions and answers 201.
- Idempotent uploads (D-139, D-140): after the transport checks and the hash, the handler looks up the earliest
  submission with the same `cut_off_date` and SHA-256 through the module DbContext (tenant filter applies). A match
  answers `200 OK` with `duplicate: true` and the existing submission's `Location`, and writes nothing.
- Derived values such as `isCurrent` (latest accepted per cut-off date, D-141) are computed in the read queries,
  never stored.
- Validation messages are fixed sentences per code and never echo a cell value or a column name from the file (D-115).
- Free-text and identifier columns from uploaded files are rejected when they start with a formula trigger; any export
  escapes them again (OWASP CSV Injection).
- Npgsql hands `timestamptz` to Dapper as a UTC `DateTime`; a positional record with a `DateTimeOffset` parameter fails
  to materialize. Read into a private row record and map to the response DTO.

## Slice template (D-81)
Copy `src/backend/Modules/Tenancy/FinGuard.Tenancy/Features/GetCurrentTenant/` for every new slice:
- `<UseCase>.cs`: public sealed record command or query with a `ToString()` override (identifiers only).
- `<Response>.cs`: public sealed record read DTO.
- `<UseCase>Handler.cs`: public Wolverine handler returning `Result<T>`; queries use Dapper over `NpgsqlDataSource`
  with a `const` SQL string and the tenant from `ITenantContext`; commands use the module DbContext, add entities and
  never call `SaveChangesAsync` (Wolverine's EF transaction middleware saves and commits).
- `<UseCase>Endpoint.cs`: internal `Map<UseCase>(this RouteGroupBuilder)` extension, called from the module's
  `Map<Module>Endpoints`; it sends with `InvokeForCurrentTenantAsync<Result<T>>` and maps with `ToHttpResult`.
- Wolverine discovers only public handler and message types.
- CORS origins come only from configuration (`Cors:AllowedOrigins`, exact https origins, D-395): never
  `AllowAnyOrigin`, wildcards or origins in code. The `Spa` policy applies to `/api/*` only.
