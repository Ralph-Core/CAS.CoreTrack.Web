# CAS.SystemTemplate.Web

Reusable .NET 9 clean-architecture system template. Future CAS projects are generated from this skeleton.

## Solution structure

```
CAS.SystemTemplate.Web.sln
src/
  CAS.SystemTemplate.Domain/          class library, net9.0
  CAS.SystemTemplate.Application/     class library, net9.0
  CAS.SystemTemplate.Infrastructure/  class library, net9.0
  CAS.SystemTemplate.Web.Server/      ASP.NET Core Web API, net9.0
```

## Reference graph

```
Web.Server  -->  Application
Web.Server  -->  Infrastructure
Infrastructure  -->  Application
Infrastructure  -->  Domain
Application  -->  Domain
Domain  -->  (nothing)
```

`Domain` has zero project references and zero package references — this is enforced, not incidental. `Application` never references Entity Framework.

## Build

```powershell
dotnet build CAS.SystemTemplate.Web.sln
```
