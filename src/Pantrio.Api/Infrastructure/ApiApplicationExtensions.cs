using Microsoft.AspNetCore.HttpOverrides;

namespace Pantrio.Api.Infrastructure;

public static class ApiApplicationExtensions
{
    public static IApplicationBuilder UseForwardedHeadersFromProxies(this IApplicationBuilder app)
    {
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        return app.UseForwardedHeaders(options);
    }

    public static IApplicationBuilder UseProblemDetailsExceptionHandler(this IApplicationBuilder app) =>
        app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
        {
            await TypedResults.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected error occurred.")
                .ExecuteAsync(context);
        }));
}
