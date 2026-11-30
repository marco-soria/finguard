using FinGuard.BuildingBlocks.Results;
using FinGuard.Tenancy.Features.GetCurrentTenant;
using FinGuard.Tenancy.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FinGuard.Tenancy.Features.Onboarding;

/// <summary>
/// Creates the tenant and the identity's user mapping in one transaction (one <c>SaveChangesAsync</c>). Runs without
/// Wolverine because no tenant exists yet and publishes no events (ADR-0018). Stores issuer, subject and timestamps
/// only: no email, no name (D-375).
/// </summary>
internal sealed partial class OnboardOrganizationHandler(
    TenancyDbContext db, IOptions<TenancyOptions> options, TimeProvider timeProvider, ILogger<OnboardOrganizationHandler> logger)
{
    public const string AlreadyOnboardedCode = "Tenancy.AlreadyOnboarded";
    public const string CapacityReachedCode = "Tenancy.CapacityReached";

    private static readonly Error AlreadyOnboarded =
        Error.Conflict(AlreadyOnboardedCode, "The signed-in user already belongs to an organization.");

    private static readonly Error CapacityReached =
        Error.Unavailable(CapacityReachedCode, "New organizations cannot be created right now.");

    public async Task<Result<CurrentTenantResponse>> Handle(OnboardOrganization command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var name = OrganizationName.Parse(command.OrganizationName);
        if (name.IsFailure)
        {
            return name.Error;
        }

        if (await db.Users.AnyAsync(u => u.Issuer == command.Issuer && u.Subject == command.Subject, ct))
        {
            return AlreadyOnboarded;
        }

        // shortcut: count-then-insert, so concurrent sign-ups can pass the cap by a few; lock the count if it ever matters.
        var maxTenants = options.Value.MaxTenants;
        if (await db.Tenants.CountAsync(ct) >= maxTenants)
        {
            LogCapacityReached(logger, maxTenants);
            return CapacityReached;
        }

        var now = timeProvider.GetUtcNow();
        var tenant = new Tenant { Id = Guid.CreateVersion7(now), Name = name.Value, CreatedAt = now };
        db.Tenants.Add(tenant);
        db.Users.Add(new User
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenant.Id,
            Issuer = command.Issuer,
            Subject = command.Subject,
            CreatedAt = now,
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent submit for the same identity won the race on the unique (issuer, subject) index.
            return AlreadyOnboarded;
        }

        LogOnboarded(logger, tenant.Id);
        return new CurrentTenantResponse(tenant.Id, tenant.Name);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Onboarded tenant {TenantId}")]
    private static partial void LogOnboarded(ILogger logger, Guid tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Onboarding refused: the tenant cap of {MaxTenants} is reached")]
    private static partial void LogCapacityReached(ILogger logger, int maxTenants);
}
