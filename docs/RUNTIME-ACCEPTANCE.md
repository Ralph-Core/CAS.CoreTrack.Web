# Runtime Acceptance Checks

This file records runtime verification steps that could not be executed in the
implementation environment (no reachable super-application SQL Server, no
issued bearer token) and must be run by a developer with access to a real
environment before the corresponding task is considered fully accepted.

## Task 8

These checks require a reachable super-application database (for
`ConnectionStrings:DefaultConnection`, resolved at startup by
`AddInfrastructure`) and, for any endpoint that isn't `[AllowAnonymous]`, a
valid bearer token issued by the configured `Authentication:Authority`. The
HTTPS port below is taken from
`src/CAS.SystemTemplate.Web.Server/Properties/launchSettings.json` (profile
`https`), not the plan's placeholder `7001`.

### Step 7: Verify the API starts and both envelopes are correct

```powershell
dotnet run --project src/CAS.SystemTemplate.Web.Server
```

In a second shell:

```powershell
Invoke-RestMethod https://localhost:7013/api/health | ConvertTo-Json
```

Expected — success envelope, and `serverTime` in Philippine time, not UTC:

```json
{ "isSuccess": true, "message": "", "data": { "status": "ok", "serverTime": "2026-09-03T20:15:00" } }
```

```powershell
try { Invoke-RestMethod https://localhost:7013/api/health/boom } catch { $_.ErrorDetails.Message }
```

Expected — the 500 envelope with a trace reference and no stack trace:

```json
{ "isSuccess": false, "message": "An unexpected error occurred. Reference: 0HN..." }
```

Confirm the full exception, with stack trace, appears in the console log and in `logs/log-<date>.txt`.

### Step 8: Verify the EF model against the real databases

```powershell
dotnet ef dbcontext info --project src/CAS.SystemTemplate.Infrastructure --startup-project src/CAS.SystemTemplate.Web.Server --context CurrentApplicationDbContext
```

Expected: context information printed with no model errors. A failure here means a configuration in Task 5 disagrees with the database.
