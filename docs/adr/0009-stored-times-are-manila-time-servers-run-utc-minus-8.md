# 0009. Every stored date and time is Manila time; the database servers run at UTC-8

- **Status:** Accepted
- **Date:** 2026-11-24
- **Deciders:** Ralph Magat

## Context

On 2026-11-23 Ralph checked the clock of the SQL Servers:

```sql
SELECT SYSDATETIMEOFFSET(), DATENAME(TZOFFSET, SYSDATETIMEOFFSET());
-- 11/23/2026 10:34:30 AM -08:00
```

Both the dev server (172.16.254.4) and production (172.16.254.3) report **-08:00**, which is US Pacific
time. Manila is **+08:00**, so the servers' clock is 16 hours behind Manila (15 hours while US
daylight saving time is in effect, if the servers follow it).

- Every `*At` column in `[cas.coretrack]` defaults to `GETDATE()`, which is the server's clock, so
  any default that fires stores US Pacific time.
- The old Ops Portal stored Manila time (`DateTime.UtcNow.AddHours(8)`), and HRIS keeps
  Manila copies of its times (`MnlShiftDate`, `MnlActualClockIn`, ...). The data being migrated is
  Manila time.
- The application already writes Manila time: `DateTimeProvider.Now` converts UTC to `Asia/Manila`
  (falling back to `Singapore Standard Time`, also UTC+8 with no daylight saving). It never reads
  the server's local clock.

## Decision

**Every date and time stored in `[cas.coretrack]` is Manila local time** (no offset stored), and
nothing is allowed to fall back to the server's clock.

1. **Application:** values come from `IDateTimeProvider.Now`. Never `DateTime.Now` (the web
   server's local time), never `DateTime.UtcNow` for a stored value, never a database default.
2. **EF mappings:** a `*At` column that has a `GETDATE()` default is mapped
   `.ValueGeneratedNever()`, so EF always sends the application's value. A row that forgot to stamp
   then fails loudly (a `DATETIME` cannot hold `0001-01-01`) instead of silently storing Pacific time.
3. **SQL scripts** (seeds, align, migration): never `GETDATE()`, `SYSDATETIME()` or
   `CURRENT_TIMESTAMP` to stamp a value. Use
   `CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME)`.
4. **Column defaults stay as they are.** They are never relied on (points 1–3), and rewriting the
   default on 84 tables would gain nothing.
5. **Date-only business values** (review periods, quarter deadlines, "today") are worked out in
   Manila time, from `IDateTimeProvider.Now`.

## Alternatives considered

- **Store UTC (`datetime2`/`datetimeoffset`).** Rejected: the migrated data and the HRIS `Mnl*`
  columns are Manila time, so every report, PDF and comparison would need a conversion, and the
  columns are already `DATETIME`.
- **Change the servers' time zone.** Not CoreTrack's call: other systems share the servers.
- **Change every `GETDATE()` default to a Manila expression.** Possible later, but large, and by
  point 1–3 the defaults should never fire.

## Consequences

- Done with this ADR (2026-11-24):
  - `EmployeeSavedSignatures.CreatedAt` and `UserAccessTypeMenus.CreatedAt` are now
    `ValueGeneratedNever` (the other app tables already were).
  - The not-yet-run migration scripts (01, 02, 03, 06, 07) and `App_Menus_And_Grants.sql` no
    longer use `GETDATE()`.
- The align scripts already run on the dev server used `GETDATE()` to back-fill `CreatedAt` where it
  was NULL. Those few rows hold Pacific time. They are history and are left as they are.
- `GETDATE()` in a time comparison inside SQL (e.g. "older than 30 days") is also server time.
  Pass the Manila time in from the application or use the expression above.
- Background jobs (evaluation reminders, scheduled clean-ups) decide "today" and send times in
  Manila time, not the server's.
