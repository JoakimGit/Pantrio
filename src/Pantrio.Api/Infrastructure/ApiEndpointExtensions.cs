using Pantrio.Api.Features.Auth;
using Pantrio.Api.Features.Cookable;
using Pantrio.Api.Features.Ingredients;
using Pantrio.Api.Features.Inventory;
using Pantrio.Api.Features.Recipes;
using Pantrio.Api.Features.Tags;
using Scalar.AspNetCore;

namespace Pantrio.Api.Infrastructure;

public static class ApiEndpointExtensions
{
    public static WebApplication MapApiEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.MapAuthEndpoints();
        api.MapIngredientEndpoints();
        api.MapInventoryEndpoints();
        api.MapRecipeEndpoints();
        api.MapCookableEndpoints();
        api.MapTagEndpoints();

        app.MapFallback("/api/{**slug}", () => TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Not Found"))
            .RequireAuthorization();

        app.MapDefaultEndpoints();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
            app.MapScalarApiReference().AllowAnonymous();
        }

        return app;
    }
}
