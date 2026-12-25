# Pantrio

Personal recipe and inventory app: a password-protected React SPA backed by a .NET 11 Minimal API and Azure SQL.

## Repository layout

- `src/Pantrio.AppHost` — Aspire AppHost that starts SQL Server, the API, and the Vite dev server with matching local configuration.
- `src/Pantrio.Api` — ASP.NET Core Minimal API, organized in feature folders such as `Features/Auth` and `Features/Tags`, with EF Core SQL Server migrations in `Data/Migrations`.
- `src/Pantrio.ServiceDefaults` — shared Aspire service defaults for the API: OpenTelemetry, service discovery, resilience, and health checks.
- `src/Pantrio.Web` — React + TypeScript + Vite SPA using TanStack Router (file-based routes), TanStack Query, TanStack Form + Zod, Tailwind CSS v4, and shadcn/ui components.
- `tests/Pantrio.Api.Tests` — HTTP integration tests that boot the real API through `WebApplicationFactory` against Testcontainers SQL Server.
- `tests/Pantrio.Web.E2E` — Playwright tests that drive the built SPA against the real API over two distinct HTTPS origins.
- `Directory.Packages.props` — central package management for all .NET projects.

## Documentation

- [MVP API and media contract](docs/api-contract.md)
- [Glossary](GLOSSARY.md)

## Running locally

The fastest path is the Aspire AppHost, which starts SQL Server in Docker, the API, and the Vite dev server with matching configuration.

In VS Code, install the **Aspire** extension and press F5. `.vscode/launch.json` and `aspire.config.json` launch `Pantrio.AppHost` with the `https` profile and attach debuggers to the AppHost and resources.

From a terminal:

```powershell
aspire start
```

Prerequisites: .NET 11 SDK, Docker, Node.js 24 with pnpm, an up-to-date Aspire CLI (`aspire doctor` reports outdated installs), and a trusted HTTPS development certificate (`dotnet dev-certs https --trust`). Install SPA dependencies once with `pnpm install` in `src/Pantrio.Web` before the first run. `aspire start` prints the dashboard URL; open the `web` endpoint link from the dashboard. The local password defaults to `pantrio`; override the `owner-password` parameter in AppHost user secrets (for example `aspire secret set Parameters:owner-password <password>`) to change it. Run `aspire stop` when finished.

The AppHost wires everything you would otherwise configure by hand:

- A SQL Server container and `pantrio` database, injected as `ConnectionStrings__pantrio`.
- A DbGate database UI container linked to SQL Server through `CommunityToolkit.Aspire.Hosting.SqlServer.Extensions`, for browsing the local database from the dashboard.
- The API in `Development`, using `Auth__Password` (hashed at startup; rejected outside Development) so no password hash needs to be generated locally.
- Both services on HTTPS using the trusted ASP.NET Core development certificate: Aspire wraps the Vite config with the certificate so the SPA dev server serves HTTPS locally.
- Credentialed CORS allowing only the SPA HTTPS origin, plus `VITE_API_BASE_URL` pointing at the API HTTPS endpoint.
- A health check on the API (`/health` includes the SQL Server connectivity check, `/alive` is the liveness probe, and both are mapped in Development by `Pantrio.ServiceDefaults`) and a `Scalar API reference` link on the `api` resource in the Aspire dashboard.

The SQL Server container uses a persistent lifetime, so it keeps its local port assignment across AppHost runs. If the AppHost is moved or renamed while an old `sql-*` container is still around, the new container can fail with `port is already allocated`; remove the stale container with `docker rm -f <container>` and start the AppHost again.

### Running without Aspire

Start a SQL Server container, for example:

```powershell
docker run --rm -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD="<password>" -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest
```

Then configure and start the API:

```powershell
$env:ConnectionStrings__pantrio = "Server=localhost,1433;Database=Pantrio;User Id=sa;Password=<password>;TrustServerCertificate=True"
$env:Auth__Password = "pantrio" # Development only. Production requires Auth__PasswordHash.
$env:Cors__AllowedOrigins__0 = "http://localhost:5173"
dotnet run --project src/Pantrio.Api --launch-profile https
```

The API enforces HTTPS, uses `HttpOnly; Secure; SameSite=None` session cookies, requires an authenticated session for every `/api` route except the auth endpoints, and returns RFC 7807 Problem Details for errors. Because the session cookie is `Secure` and cross-site, the API must be reachable over HTTPS the browser trusts. HTTPS redirection detects the local HTTPS port automatically.

OpenAPI documentation is served in Development at `/openapi/v1.json`, with the Scalar UI at `/scalar/v1`. Response metadata is generated from the strongly typed Minimal API results.

## Backend configuration

The API fails fast at startup when a required setting is missing. Provide settings through environment variables (use `__` for `:`):

| Setting | Required | Purpose |
| --- | --- | --- |
| `ConnectionStrings__pantrio` | Yes | SQL Server / Azure SQL connection string. Migrations are applied at startup. |
| `Auth__PasswordHash` | Yes (outside Development) | Slow one-way hash of the owner password (ASP.NET Core Identity password hasher format). Never store plaintext. |
| `Auth__Password` | No (Development only) | Plaintext local-development password used when `Auth__PasswordHash` is not set. Hashed at startup and rejected in other environments. |
| `Cors__AllowedOrigins__0` (and further indexes) | No | Frontend origins allowed for credentialed CORS, e.g. `http://localhost:5173` or `https://your-site.netlify.app`. |
| `Auth__SessionCookieName` | No | Session cookie name, defaults to `pantrio_session`. |
| `Auth__SessionLifetimeDays` | No | Sliding session expiry, defaults to `30`. |
| `Auth__MaxLoginFailures` / `Auth__FailureWindowMinutes` | No | Login throttle, defaults to `10` failures per `15` minutes per client IP. |

Generate a password hash for deployed environments:

```powershell
dotnet run --project src/Pantrio.Api -- hash-password "<password>"
```

## Frontend

```powershell
cd src/Pantrio.Web
pnpm install
Copy-Item .env.example .env
pnpm dev
```

TanStack Router uses file-based routing under `src/routes`; `src/routeTree.gen.ts` is generated by the Vite plugin during dev/build. Styling uses Tailwind CSS v4 with shadcn/ui components under `src/components/ui`; theme tokens live in `src/index.css`. Set `VITE_API_BASE_URL` at build time to the API origin. `public/_redirects` provides SPA fallback hosting on Netlify.

Running `pnpm dev` directly serves the SPA over HTTP (`http://localhost:5173`); `aspire start` serves it over HTTPS using the trusted development certificate.

## Tests

Docker must be running: backend tests use Testcontainers SQL Server, and the Playwright suite starts a SQL Server container, the real API, and a static HTTPS server for the built SPA.

```powershell
dotnet test tests/Pantrio.Api.Tests/Pantrio.Api.Tests.csproj
```

```powershell
cd tests/Pantrio.Web.E2E
pnpm install
pnpm exec playwright install chromium
pnpm test
```

The Playwright setup builds the API and SPA, generates a self-signed certificate valid for `localhost` and `127.0.0.1`, and serves the SPA from `https://localhost:<port>` against the API at `https://127.0.0.1:<port>` so cross-origin credentialed requests and the `SameSite=None; Secure` cookie are exercised for real.