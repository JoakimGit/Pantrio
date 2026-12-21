using System.Data.Common;
using Testcontainers.MsSql;

namespace Pantrio.Api.Tests.Infrastructure;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public async Task InitializeAsync() => await _container.StartAsync();

    public async Task DisposeAsync() => await _container.DisposeAsync();

    public string ConnectionStringFor(string databaseName)
    {
        var builder = new DbConnectionStringBuilder
        {
            ConnectionString = _container.GetConnectionString(),
        };
        builder["Database"] = databaseName;
        return builder.ConnectionString;
    }
}

[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "sqlserver";
}
