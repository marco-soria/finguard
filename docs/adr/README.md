# Architecture Decision Records

Format: Status, Date, Context, Decision, Consequences, Alternatives. One decision per file. Never edit an accepted
ADR to change its meaning: add a new one that supersedes it.

| ADR | Title | Status |
| --- | --- | --- |
| [0001](0001-modular-monolith-vsa.md) | Modular monolith with vertical slices | Accepted |
| [0002](0002-deterministic-engine-ai-narrator.md) | Deterministic compliance engine, AI only explains | Accepted |
| [0003](0003-wolverine-messaging-outbox.md) | Wolverine for CQRS and messaging with PostgreSQL outbox | Accepted |
| [0004](0004-multi-tenancy.md) | Multi-tenancy with `tenant_id` and a Tenancy module | Accepted |
| [0005](0005-local-first-cloud-ready.md) | Local-first delivery, cloud-ready code | Accepted |
| [0006](0006-ai-stack-agent-framework.md) | Microsoft Agent Framework behind a narrator port | Accepted |
| [0007](0007-persistence-ef-commands-dapper-queries.md) | EF Core for commands, Dapper for queries | Accepted |
| [0008](0008-development-identity.md) | Development identity with an in-process token issuer | Accepted |
| [0009](0009-module-messaging-conventions.md) | Module messaging conventions (outbox, retries, tenant propagation, events) | Accepted |
| [0010](0010-valuation-basis-book-value.md) | Limits are evaluated on book value | Accepted |
| [0011](0011-portfolio-compliance-integration-contract.md) | Portfolio to Compliance integration contract | Accepted |
| [0012](0012-compliance-domain-model.md) | Compliance domain model | Accepted |
| [0013](0013-rebalance-engine.md) | Rebalance engine | Accepted |
| [0014](0014-advisory-narrative.md) | Advisory facts, template narrator and narrative validation | Accepted |
| [0015](0015-model-narrator.md) | Model narrator: an AI context paragraph beside the template | Accepted |
| [0016](0016-request-protection.md) | Request protection: rate limiting and forwarded headers | Accepted |
| [0017](0017-azure-deployment.md) | Azure deployment: Aspire to Container Apps, passwordless PostgreSQL, startup migrations, OIDC CD | Accepted |
| [0018](0018-identity-entra-external-id.md) | Identity: Entra External ID, scope check, self-service onboarding | Accepted |
| [0019](0019-web-app-hosting.md) | Web app hosting: Static Web Apps, CORS and security headers | Accepted |
| [0020](0020-ai-context-in-azure-foundry.md) | AI context in Azure: Foundry model with managed identity | Accepted |
| [0021](0021-phase-6-joint-vps-deployment.md) | Phase 6: joint VPS deployment with VestAlign | Accepted |
| [0022](0022-compose-deployment-shape.md) | Compose deployment shape: entry container, external database, images on GHCR | Accepted |
| [0023](0023-precomputed-ai-context.md) | Precomputed AI context for non-Azure hosts | Accepted |
