# System Architecture

**Target architecture status:** Undetermined pending the correct assignment. This document distinguishes observed structure from any future target design.

## Current structure (observed)

The nested solution contains four projects. `Support.API` references `Support.Shared`; the worker and notification projects also reference `Support.Shared`. No project references connect the worker or notification service to `Support.API`.

```mermaid
flowchart LR
    Client[HTTP client / Swagger]
    API[Support.API\nControllers, AuthService, EF DbContext]
    Shared[Support.Shared\nEntities, enums, DTOs]
    DB[(SQL Server\nCustomerSupportDb from config)]
    Worker[Assignment.Worker\nGeneric timed logger]
    Notify[Notification.Service\nHello World endpoint]

    Client --> API
    API --> Shared
    API --> DB
    Worker --> Shared
    Notify --> Shared
```

The diagram records project references and configured database access. It does not assert that a database is currently available or that the worker/notification projects provide useful assignment functionality.

## Existing request flows

- **API request:** HTTP request → controller → injected `ApplicationDbContext` or `IAuthService` → SQL Server through EF Core where used → HTTP result.
- **Authentication:** Register/login controller → `AuthService` → password hash verification/storage → JWT generation. The API validates bearer tokens and uses role claims for authorization.
- **Background work:** `Assignment.Worker` runs a generic hosted loop and logs once per second. No assignment-specific job is present.
- **Notification:** `Notification.Service` maps `/` to a fixed greeting. No notification integration is present in inspected source.

## Assignment-driven design decisions still open

- Whether to retain one API, a modular monolith, a worker, a notification process, or another project structure.
- Whether HTTP APIs, a frontend, authentication, or role-based authorization are required.
- Whether SQL Server, EF Core, or the existing .NET version are required or merely current choices.
- Whether any external services or background processing are required.

No target architecture or new service boundary is proposed until these questions can be answered from the assignment.
