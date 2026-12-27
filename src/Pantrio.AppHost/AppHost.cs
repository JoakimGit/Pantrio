#pragma warning disable ASPIRECERTIFICATES001

var builder = DistributedApplication.CreateBuilder(args);

var ownerPassword = builder.AddParameter(
    "owner-password",
    () => builder.Configuration["Parameters:owner-password"] ?? "pantrio",
    secret: true);

var sql = builder.AddSqlServer("sql")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume()
    .WithDbGate();

var db = sql.AddDatabase("pantrio");

var api = builder.AddDotnetProject(
        "api",
        "../Pantrio.Api/Pantrio.Api.csproj",
        options => options.LaunchProfileName = "https")
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Auth__Password", ownerPassword);

api.WithUrl($"{api.GetEndpoint("https")}/scalar/v1", "Scalar API reference");

// AddViteApp exposes one endpoint named "http"; WithHttpsDeveloperCertificate switches its scheme to https.
var web = builder.AddViteApp("web", "../Pantrio.Web")
    .WithPnpm(install: false)
    .WithHttpsDeveloperCertificate()
    .WaitFor(api)
    .WithEnvironment("VITE_API_BASE_URL", api.GetEndpoint("https").PrimaryBrowserOrigin)
    .WithEndpoint("http", endpoint => endpoint.Port = 5173);

api.WithEnvironment("Cors__AllowedOrigins__0", web.GetEndpoint("http").PrimaryBrowserOrigin);

builder.Build().Run();
