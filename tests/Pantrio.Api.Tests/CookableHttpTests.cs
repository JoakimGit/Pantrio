using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class CookableHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Cookable_endpoint_requires_session_and_returns_ranked_entries_with_shortfalls()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var anonymous = await client.GetAsync("/api/recipes/cookable");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("application/problem+json", anonymous.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var basilId = await CreateIngredientAsync(client, "Basil");
        var pastaId = await CreateIngredientAsync(client, "Pasta");
        var saltId = await CreateIngredientAsync(client, "Salt");
        var appleId = await CreateIngredientAsync(client, "Apple");

        var basilSoup = await CreateRecipeAsync(client, "Basil Soup", new object[]
        {
            new { ingredientId = basilId, quantity = "30", unit = "ml" },
        });
        var tomatoToast = await CreateRecipeAsync(client, "Tomato Toast", new object[]
        {
            new { ingredientId = tomatoId, quantity = "500", unit = "g" },
        });
        await CreateRecipeAsync(client, "Apple Snack", new object[]
        {
            new { ingredientId = appleId, quantity = "2", unit = "piece" },
        });
        var zestyPasta = await CreateRecipeAsync(client, "Zesty Pasta", new object[]
        {
            new { ingredientId = pastaId, quantity = "500", unit = "g" },
            new { ingredientId = tomatoId, quantity = "2", unit = "kg" },
            new { ingredientId = saltId, quantity = "1", unit = "tsp" },
        });

        await CreateInventoryItemAsync(client, pastaId, "200", "g");
        await CreateInventoryItemAsync(client, tomatoId, "1", "kg");
        await CreateInventoryItemAsync(client, basilId, "2", "tbsp");

        var response = await client.GetAsync("/api/recipes/cookable");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var entries = await response.Content.ReadFromJsonAsync<CookableEntryDto[]>();
        Assert.NotNull(entries);

        Assert.Equal(
            new[] { "Basil Soup", "Tomato Toast", "Apple Snack", "Zesty Pasta" },
            entries.Select(entry => entry.Recipe.Title).ToArray());

        var basilEntry = entries[0];
        Assert.True(basilEntry.CanCookNow);
        Assert.Empty(basilEntry.MissingIngredients);
        Assert.Equal(basilSoup.Id, basilEntry.Recipe.Id);
        Assert.Equal(basilSoup.Ingredients.Length, basilEntry.Recipe.Ingredients.Length);
        Assert.Equal(basilSoup.Steps.Length, basilEntry.Recipe.Steps.Length);
        Assert.Equal(basilSoup.CreatedAt, basilEntry.Recipe.CreatedAt);

        var tomatoEntry = entries[1];
        Assert.True(tomatoEntry.CanCookNow);
        Assert.Empty(tomatoEntry.MissingIngredients);
        Assert.Equal(tomatoToast.Id, tomatoEntry.Recipe.Id);

        var appleEntry = entries[2];
        Assert.False(appleEntry.CanCookNow);
        var appleMissing = Assert.Single(appleEntry.MissingIngredients);
        Assert.Equal(appleId, appleMissing.IngredientId);
        Assert.Equal("Apple", appleMissing.IngredientName);
        var appleShortfall = Assert.Single(appleMissing.Shortfalls);
        Assert.Equal("2.000000", appleShortfall.Quantity);
        Assert.Equal("piece", appleShortfall.Unit);

        var pastaEntry = entries[3];
        Assert.False(pastaEntry.CanCookNow);
        Assert.Equal(zestyPasta.Id, pastaEntry.Recipe.Id);
        Assert.Equal(3, pastaEntry.MissingIngredients.Length);
        Assert.Equal(
            new[] { "Pasta", "Salt", "Tomato" },
            pastaEntry.MissingIngredients.Select(missing => missing.IngredientName).ToArray());

        var pastaMissing = pastaEntry.MissingIngredients[0];
        Assert.Equal(pastaId, pastaMissing.IngredientId);
        var pastaShortfall = Assert.Single(pastaMissing.Shortfalls);
        Assert.Equal("300.000000", pastaShortfall.Quantity);
        Assert.Equal("g", pastaShortfall.Unit);

        var saltMissing = pastaEntry.MissingIngredients[1];
        Assert.Equal(saltId, saltMissing.IngredientId);
        var saltShortfall = Assert.Single(saltMissing.Shortfalls);
        Assert.Equal("5.000000", saltShortfall.Quantity);
        Assert.Equal("ml", saltShortfall.Unit);

        var tomatoMissing = pastaEntry.MissingIngredients[2];
        Assert.Equal(tomatoId, tomatoMissing.IngredientId);
        var tomatoShortfall = Assert.Single(tomatoMissing.Shortfalls);
        Assert.Equal("1000.000000", tomatoShortfall.Quantity);
        Assert.Equal("g", tomatoShortfall.Unit);
    }

    [Fact]
    public async Task Cookable_aggregates_quantities_per_dimension_and_converts_compatible_units()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var flourId = await CreateIngredientAsync(client, "Flour");
        var oilId = await CreateIngredientAsync(client, "Oil");
        var sugarId = await CreateIngredientAsync(client, "Sugar");

        await CreateRecipeAsync(client, "Baking Mix", new object[]
        {
            new { ingredientId = flourId, quantity = "0.5", unit = "kg" },
            new { ingredientId = flourId, quantity = "250", unit = "g" },
            new { ingredientId = oilId, quantity = "2", unit = "tbsp" },
            new { ingredientId = oilId, quantity = "4", unit = "tsp" },
            new { ingredientId = sugarId, quantity = "1", unit = "kg" },
        });

        await CreateInventoryItemAsync(client, flourId, "1", "kg");
        await CreateInventoryItemAsync(client, oilId, "0.04", "l");
        await CreateInventoryItemAsync(client, sugarId, "500", "g", "2030-01-01", "useBy");
        await CreateInventoryItemAsync(client, sugarId, "0.25", "kg", "2025-01-01", "bestBefore");
        await CreateInventoryItemAsync(client, sugarId, "250", "g");

        var entries = await GetCookableAsync(client);
        var entry = Assert.Single(entries);
        Assert.Equal("Baking Mix", entry.Recipe.Title);
        Assert.False(entry.CanCookNow);
        var missing = Assert.Single(entry.MissingIngredients);
        Assert.Equal(oilId, missing.IngredientId);
        Assert.Equal("Oil", missing.IngredientName);
        var shortfall = Assert.Single(missing.Shortfalls);
        Assert.Equal("10.000000", shortfall.Quantity);
        Assert.Equal("ml", shortfall.Unit);
    }

    [Fact]
    public async Task Cookable_keeps_each_count_unit_in_its_own_dimension()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var beansId = await CreateIngredientAsync(client, "Beans");
        var cheddarId = await CreateIngredientAsync(client, "Cheddar");
        var eggsId = await CreateIngredientAsync(client, "Eggs");

        await CreateRecipeAsync(client, "Cheese Omelette", new object[]
        {
            new { ingredientId = eggsId, quantity = "2", unit = "piece" },
            new { ingredientId = eggsId, quantity = "1", unit = "package" },
            new { ingredientId = cheddarId, quantity = "2", unit = "slice" },
            new { ingredientId = beansId, quantity = "1", unit = "can" },
        });

        await CreateInventoryItemAsync(client, eggsId, "10", "piece");
        await CreateInventoryItemAsync(client, cheddarId, "5", "piece");
        await CreateInventoryItemAsync(client, beansId, "2", "package");

        var entries = await GetCookableAsync(client);
        var entry = Assert.Single(entries);
        Assert.False(entry.CanCookNow);
        Assert.Equal(
            new[] { "Beans", "Cheddar", "Eggs" },
            entry.MissingIngredients.Select(missing => missing.IngredientName).ToArray());

        var beansShortfall = Assert.Single(entry.MissingIngredients[0].Shortfalls);
        Assert.Equal("1.000000", beansShortfall.Quantity);
        Assert.Equal("can", beansShortfall.Unit);

        var cheddarShortfall = Assert.Single(entry.MissingIngredients[1].Shortfalls);
        Assert.Equal("2.000000", cheddarShortfall.Quantity);
        Assert.Equal("slice", cheddarShortfall.Unit);

        var eggsShortfall = Assert.Single(entry.MissingIngredients[2].Shortfalls);
        Assert.Equal("1.000000", eggsShortfall.Quantity);
        Assert.Equal("package", eggsShortfall.Unit);
    }

    [Fact]
    public async Task Cookable_ignores_expiration_dates_and_kinds_for_past_dated_items()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var breadId = await CreateIngredientAsync(client, "Bread");
        var milkId = await CreateIngredientAsync(client, "Milk");

        await CreateRecipeAsync(client, "Old Toast", new object[]
        {
            new { ingredientId = breadId, quantity = "2", unit = "slice" },
            new { ingredientId = milkId, quantity = "500", unit = "ml" },
        });

        await CreateInventoryItemAsync(client, breadId, "2", "slice", "2020-01-01", "useBy");
        await CreateInventoryItemAsync(client, milkId, "0.5", "l", "2020-01-01", "unknown");

        var entries = await GetCookableAsync(client);
        var entry = Assert.Single(entries);
        Assert.True(entry.CanCookNow);
        Assert.Empty(entry.MissingIngredients);
    }

    [Fact]
    public async Task Cookable_orders_missing_ingredients_case_insensitively_and_shortfalls_by_unit()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var spiceId = await CreateIngredientAsync(client, "spice");
        var basilId = await CreateIngredientAsync(client, "Basil");
        var zucchiniId = await CreateIngredientAsync(client, "Zucchini");

        await CreateRecipeAsync(client, "Spice Blend", new object[]
        {
            new { ingredientId = spiceId, quantity = "100", unit = "g" },
            new { ingredientId = spiceId, quantity = "50", unit = "ml" },
            new { ingredientId = spiceId, quantity = "1", unit = "can" },
            new { ingredientId = spiceId, quantity = "2", unit = "piece" },
            new { ingredientId = spiceId, quantity = "1", unit = "slice" },
            new { ingredientId = spiceId, quantity = "1", unit = "package" },
            new { ingredientId = basilId, quantity = "5", unit = "g" },
            new { ingredientId = zucchiniId, quantity = "1", unit = "piece" },
        });

        await CreateInventoryItemAsync(client, spiceId, "40", "g");
        await CreateInventoryItemAsync(client, spiceId, "10", "ml");
        await CreateInventoryItemAsync(client, spiceId, "1", "piece");
        await CreateInventoryItemAsync(client, spiceId, "1", "slice");

        var entries = await GetCookableAsync(client);
        var entry = Assert.Single(entries);
        Assert.Equal(
            new[] { "Basil", "spice", "Zucchini" },
            entry.MissingIngredients.Select(missing => missing.IngredientName).ToArray());

        var basilShortfall = Assert.Single(entry.MissingIngredients[0].Shortfalls);
        Assert.Equal("5.000000", basilShortfall.Quantity);
        Assert.Equal("g", basilShortfall.Unit);

        var spiceShortfalls = entry.MissingIngredients[1].Shortfalls;
        Assert.Equal(
            new[] { "can", "g", "ml", "package", "piece" },
            spiceShortfalls.Select(shortfall => shortfall.Unit).ToArray());
        Assert.Equal(
            new[] { "1.000000", "60.000000", "40.000000", "1.000000", "1.000000" },
            spiceShortfalls.Select(shortfall => shortfall.Quantity).ToArray());

        var zucchiniShortfall = Assert.Single(entry.MissingIngredients[2].Shortfalls);
        Assert.Equal("1.000000", zucchiniShortfall.Quantity);
        Assert.Equal("piece", zucchiniShortfall.Unit);
    }

    [Fact]
    public async Task Cookable_ranks_by_missing_count_then_title_case_insensitively_then_id()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var stockedId = await CreateIngredientAsync(client, "Stocked");
        var missingAId = await CreateIngredientAsync(client, "Missing A");
        var missingBId = await CreateIngredientAsync(client, "Missing B");

        var ready = await CreateRecipeAsync(client, "zeta", new object[]
        {
            new { ingredientId = stockedId, quantity = "1", unit = "g" },
        });
        var alphaLower = await CreateRecipeAsync(client, "alpha", new object[]
        {
            new { ingredientId = missingAId, quantity = "1", unit = "g" },
        });
        var alphaUpper = await CreateRecipeAsync(client, "Alpha", new object[]
        {
            new { ingredientId = missingAId, quantity = "1", unit = "g" },
        });
        var apple = await CreateRecipeAsync(client, "apple", new object[]
        {
            new { ingredientId = missingAId, quantity = "1", unit = "g" },
        });
        var banana = await CreateRecipeAsync(client, "Banana", new object[]
        {
            new { ingredientId = missingAId, quantity = "1", unit = "g" },
        });
        var beta = await CreateRecipeAsync(client, "beta", new object[]
        {
            new { ingredientId = missingAId, quantity = "1", unit = "g" },
            new { ingredientId = missingAId, quantity = "2", unit = "g" },
        });
        var gamma = await CreateRecipeAsync(client, "Gamma", new object[]
        {
            new { ingredientId = missingAId, quantity = "1", unit = "g" },
            new { ingredientId = missingBId, quantity = "1", unit = "g" },
        });

        await CreateInventoryItemAsync(client, stockedId, "1", "g");

        var entries = await GetCookableAsync(client);
        Assert.Equal(7, entries.Length);
        Assert.Equal(ready.Id, entries[0].Recipe.Id);

        var alphaPair = new[] { alphaLower, alphaUpper }.OrderBy(recipe => recipe.Id).ToArray();
        Assert.Equal(alphaPair[0].Id, entries[1].Recipe.Id);
        Assert.Equal(alphaPair[1].Id, entries[2].Recipe.Id);
        Assert.Equal(apple.Id, entries[3].Recipe.Id);
        Assert.Equal(banana.Id, entries[4].Recipe.Id);
        Assert.Equal(beta.Id, entries[5].Recipe.Id);
        Assert.Equal(gamma.Id, entries[6].Recipe.Id);

        Assert.True(entries[0].CanCookNow);
        Assert.Empty(entries[0].MissingIngredients);

        var betaEntry = entries[5];
        var betaMissing = Assert.Single(betaEntry.MissingIngredients);
        var betaShortfall = Assert.Single(betaMissing.Shortfalls);
        Assert.Equal("3.000000", betaShortfall.Quantity);
    }

    [Fact]
    public async Task Cookable_evaluates_recipes_independently_without_consuming_inventory()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        await CreateRecipeAsync(client, "First Stew", new object[]
        {
            new { ingredientId = tomatoId, quantity = "1", unit = "kg" },
        });
        await CreateRecipeAsync(client, "Second Stew", new object[]
        {
            new { ingredientId = tomatoId, quantity = "1", unit = "kg" },
        });
        await CreateInventoryItemAsync(client, tomatoId, "1.2", "kg");

        var before = await client.GetStringAsync("/api/inventory");
        var recipesBefore = await client.GetStringAsync("/api/recipes");

        var entries = await GetCookableAsync(client);
        Assert.Equal(2, entries.Length);
        Assert.All(entries, entry =>
        {
            Assert.True(entry.CanCookNow);
            Assert.Empty(entry.MissingIngredients);
        });

        var firstAgain = await GetCookableAsync(client);
        Assert.Equal(
            entries.Select(entry => entry.Recipe.Id).ToArray(),
            firstAgain.Select(entry => entry.Recipe.Id).ToArray());
        Assert.Equal(before, await client.GetStringAsync("/api/inventory"));
        Assert.Equal(recipesBefore, await client.GetStringAsync("/api/recipes"));
    }

    [Fact]
    public async Task Cookable_matches_by_ingredient_identity_across_rename_and_distinct_names()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var tomatoesId = await CreateIngredientAsync(client, "Tomatoes");
        var cannedTomatoId = await CreateIngredientAsync(client, "Canned Tomato");

        await CreateRecipeAsync(client, "Rename Soup", new object[]
        {
            new { ingredientId = tomatoId, quantity = "500", unit = "g" },
        });
        await CreateRecipeAsync(client, "Plural Soup", new object[]
        {
            new { ingredientId = tomatoesId, quantity = "500", unit = "g" },
        });
        await CreateRecipeAsync(client, "Canned Soup", new object[]
        {
            new { ingredientId = cannedTomatoId, quantity = "500", unit = "g" },
        });
        await CreateInventoryItemAsync(client, tomatoId, "1", "kg");

        var beforeRename = await GetCookableAsync(client);
        var renameBefore = Assert.Single(beforeRename, entry => entry.Recipe.Title == "Rename Soup");
        Assert.True(renameBefore.CanCookNow);

        var rename = await client.PatchAsJsonAsync($"/api/ingredients/{tomatoId}", new { name = "Roma Tomato" });
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);

        var archive = await client.PostAsync($"/api/ingredients/{tomatoId}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);

        var entries = await GetCookableAsync(client);
        var renameEntry = Assert.Single(entries, entry => entry.Recipe.Title == "Rename Soup");
        Assert.True(renameEntry.CanCookNow);
        Assert.Empty(renameEntry.MissingIngredients);
        Assert.Equal("Roma Tomato", renameEntry.Recipe.Ingredients[0].IngredientName);

        var pluralEntry = Assert.Single(entries, entry => entry.Recipe.Title == "Plural Soup");
        Assert.False(pluralEntry.CanCookNow);
        var pluralMissing = Assert.Single(pluralEntry.MissingIngredients);
        Assert.Equal(tomatoesId, pluralMissing.IngredientId);
        Assert.Equal("500.000000", Assert.Single(pluralMissing.Shortfalls).Quantity);

        var cannedEntry = Assert.Single(entries, entry => entry.Recipe.Title == "Canned Soup");
        Assert.False(cannedEntry.CanCookNow);
        var cannedMissing = Assert.Single(cannedEntry.MissingIngredients);
        Assert.Equal(cannedTomatoId, cannedMissing.IngredientId);
        Assert.Equal("500.000000", Assert.Single(cannedMissing.Shortfalls).Quantity);
    }

    [Fact]
    public async Task Cookable_excludes_recipes_missing_more_than_four_unique_ingredients()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var ingredientIds = new List<Guid>();
        for (var index = 1; index <= 5; index++)
        {
            ingredientIds.Add(await CreateIngredientAsync(client, $"Missing {index}"));
        }

        var ingredients = ingredientIds
            .Select(id => (object)new { ingredientId = id, quantity = "1", unit = "g" })
            .ToArray();
        await CreateRecipeAsync(client, "Four Missing", ingredients.Take(4).ToArray());
        await CreateRecipeAsync(client, "Five Missing", ingredients);

        var entries = await GetCookableAsync(client);

        Assert.Equal(new[] { "Four Missing" }, entries.Select(entry => entry.Recipe.Title).ToArray());
        Assert.Equal(4, entries[0].MissingIngredients.Length);
    }

    [Fact]
    public async Task Cookable_returns_empty_array_when_no_recipes_exist()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var entries = await GetCookableAsync(client);
        Assert.Empty(entries);
    }

    private static async Task<CookableEntryDto[]> GetCookableAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/recipes/cookable");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var entries = await response.Content.ReadFromJsonAsync<CookableEntryDto[]>();
        Assert.NotNull(entries);
        return entries;
    }

    private static async Task<Guid> CreateIngredientAsync(HttpClient client, string name)
    {
        var create = await client.PostAsJsonAsync("/api/ingredients", new { name });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var ingredient = await create.Content.ReadFromJsonAsync<IngredientDto>();
        Assert.NotNull(ingredient);
        return ingredient.Id;
    }

    private static async Task<RecipeDto> CreateRecipeAsync(HttpClient client, string title, object[] ingredients)
    {
        var content = new MultipartFormDataContent
        {
            {
                new StringContent(
                    JsonSerializer.Serialize(new
                    {
                        title,
                        ingredients,
                        steps = new object[] { new { instruction = "Cook." } },
                    }),
                    Encoding.UTF8,
                    "application/json"),
                "recipe"
            },
        };
        var response = await client.PostAsync("/api/recipes", content);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var recipe = await response.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(recipe);
        return recipe;
    }

    private static async Task CreateInventoryItemAsync(
        HttpClient client,
        Guid ingredientId,
        string quantity,
        string unit,
        string? expirationDate = null,
        string? expirationKind = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["ingredientId"] = ingredientId,
            ["quantity"] = quantity,
            ["unit"] = unit,
        };
        if (expirationDate is not null)
        {
            payload["expirationDate"] = expirationDate;
            payload["expirationKind"] = expirationKind;
        }

        var response = await client.PostAsJsonAsync("/api/inventory", payload);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private sealed record IngredientDto(Guid Id, string Name, bool Archived);

    private sealed record CookableEntryDto(
        RecipeDto Recipe,
        bool CanCookNow,
        MissingIngredientDto[] MissingIngredients);

    private sealed record MissingIngredientDto(
        Guid IngredientId,
        string IngredientName,
        ShortfallDto[] Shortfalls);

    private sealed record ShortfallDto(string Quantity, string Unit);

    private sealed record RecipeDto(
        Guid Id,
        string Title,
        int? Rating,
        int? PrepTimeMinutes,
        int? CookTimeMinutes,
        int? Servings,
        string? Notes,
        Guid? CoverPhotoId,
        string? CoverPhotoUrl,
        TagDto[] Tags,
        RecipeIngredientDto[] Ingredients,
        RecipeStepDto[] Steps,
        string CreatedAt,
        string UpdatedAt);

    private sealed record TagDto(Guid Id, string Name);

    private sealed record RecipeIngredientDto(
        Guid Id,
        int Position,
        Guid IngredientId,
        string IngredientName,
        string Quantity,
        string Unit,
        string? Note);

    private sealed record RecipeStepDto(
        Guid Id,
        int Position,
        string Instruction,
        Guid? PhotoId,
        string? PhotoUrl);
}
