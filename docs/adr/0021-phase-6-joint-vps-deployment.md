# ADR-0021: Phase 6: joint VPS deployment with VestAlign

- Status: Accepted
- Date: 2026-12-04
- Supersedes in part: D-230 and D-277 (Dokploy, Tailscale and Hetzner become Phase 6 choices, not decisions)

## Context
Phase 5 ran FinGuard on Azure (ADR-0017 to ADR-0020), was recorded on video and released as `v1.0.0-azure`. Keeping
it online on Azure costs money every month (registry, PostgreSQL after the free year, the model), against ADR-0005. The
owner has a second portfolio project, VestAlign, that also needs hosting. Hosting both on one small VPS costs one
fixed monthly price. VestAlign reaches deployment readiness in about a month; until then FinGuard is offline and the
README links the videos.

Phase 5 was designed to be portable (D-230): one standard Api image configured by environment variables, migrations
at startup under a lock, the OTLP exporter chosen by configuration, the SPA as a static build with a runtime config,
Entra External ID in its own resource group (D-275) and the AI provider behind `IAdvisoryNarrator` (ADR-0006).

## Decision
Phase 6 deploys FinGuard and VestAlign together on one VPS:
- **Docker Compose** on the VPS, generated from the AppHost where Aspire's Docker Compose publisher allows it.
- **One reverse proxy** in front of both apps, terminating TLS for their hostnames.
- **One PostgreSQL server** shared by both apps, **one database per app** with its own login. FinGuard keeps its
  module schemas inside its own database (ADR-0007).
- **Entra External ID kept**: the tenant in `rg-finguard-shared-cus` stays (D-444); Phase 6 adds the new web origin
  as a redirect URI.
- **Images on GitHub Container Registry**, built by GitHub Actions.

Tooling (a deployment panel such as Dokploy, the proxy product, the VPS provider and size, the AI provider without
Azure, the telemetry backend) is chosen in Phase 6, with current documentation, in the Phase 6 brief.

## Consequences
- FinGuard is offline from December 2026 until Phase 6. The Azure deploy stays in `main` and reproducible, guarded by
  `AZURE_DEPLOY_ENABLED` (D-443).
- A database per app keeps FinGuard's tenant isolation and migrations independent of VestAlign; a shared server makes
  backups and upgrades one job, and one app's load can affect the other.
- Without Azure, the AI context needs another provider behind `IAdvisoryNarrator`, or stays off (template only).
- Open items are listed in `docs/phase-6-handover.md`.

## Alternatives considered
- **Keep Azure running**: monthly cost with no new learning; rejected (ADR-0005).
- **Separate VPS per app**: double the fixed cost and operations for two low-traffic demos.
- **Decide the tooling now**: Aspire's Compose publisher and the panels change fast; deciding a month early risks
  deciding on stale docs.
