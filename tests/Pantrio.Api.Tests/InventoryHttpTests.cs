using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Pantrio.Api.Tests.Infrastructure;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class InventoryHttpTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Inventory_endpoints_require_session_and_return_canonical_resources()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var anonymousList = await client.GetAsync("/api/inventory");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousList.StatusCode);
        Assert.Equal("application/problem+json", anonymousList.Content.Headers.ContentType?.MediaType);

        var anonymousCreate = await client.PostAsJsonAsync("/api/inventory", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCreate.StatusCode);
        Assert.Equal("application/problem+json", anonymousCreate.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");

        var create = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "2",
            unit = "kg",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal("application/json", create.Content.Headers.ContentType?.MediaType);
        var created = await create.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(tomatoId, created.IngredientId);
        Assert.Equal("Tomato", created.IngredientName);
        Assert.Equal("2000.000000", created.Quantity);
        Assert.Equal("g", created.Unit);
        Assert.Equal(new DateOnly(2026, 1, 20), created.ExpirationDate);
        Assert.Equal("useBy", created.ExpirationKind);
        Assert.Equal($"/api/inventory/{created.Id}", create.Headers.Location?.OriginalString);

        var get = await client.GetAsync($"/api/inventory/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        AssertMatches(created, await get.Content.ReadFromJsonAsync<InventoryDto>());

        var createWithoutExpiration = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "1500",
            unit = "ml",
        });
        Assert.Equal(HttpStatusCode.Created, createWithoutExpiration.StatusCode);
        var withoutExpirationJson = await createWithoutExpiration.Content.ReadAsStringAsync();
        using (var document = JsonDocument.Parse(withoutExpirationJson))
        {
            AssertNoExpirationProperties(document.RootElement);
            Assert.Equal("1500.000000", document.RootElement.GetProperty("quantity").GetString());
            Assert.Equal("ml", document.RootElement.GetProperty("unit").GetString());
        }

        var withoutExpiration = JsonSerializer.Deserialize<InventoryDto>(withoutExpirationJson, JsonSerializerOptions.Web);
        Assert.NotNull(withoutExpiration);
        Assert.Equal("Tomato", withoutExpiration.IngredientName);
        Assert.Null(withoutExpiration.ExpirationDate);
        Assert.Null(withoutExpiration.ExpirationKind);

        var listed = await client.GetFromJsonAsync<InventoryDto[]>("/api/inventory");
        Assert.NotNull(listed);
        Assert.Equal(2, listed.Length);
        Assert.Contains(listed, item => item.Id == created.Id && item.Quantity == "2000.000000" && item.Unit == "g");
        Assert.Contains(listed, item => item.Id == withoutExpiration.Id && item.Quantity == "1500.000000" && item.Unit == "ml");
    }

    [Fact]
    public async Task Inventory_quantities_normalize_to_canonical_units()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var cases = new (string Unit, string Quantity, string ExpectedQuantity, string ExpectedUnit)[]
        {
            ("g", "500", "500.000000", "g"),
            ("kg", "1.25", "1250.000000", "g"),
            ("kg", "0.000001", "0.001000", "g"),
            ("ml", "250.5", "250.500000", "ml"),
            ("l", "0.75", "750.000000", "ml"),
            ("tsp", "2", "10.000000", "ml"),
            ("tbsp", "3", "45.000000", "ml"),
            ("piece", "4", "4.000000", "piece"),
            ("slice", "2", "2.000000", "slice"),
            ("can", "1", "1.000000", "can"),
            ("package", "0.5", "0.500000", "package"),
            ("g", "1.234567", "1.234567", "g"),
        };

        for (var index = 0; index < cases.Length; index++)
        {
            var testCase = cases[index];
            var ingredientId = await CreateIngredientAsync(client, $"Food {index}");

            var response = await client.PostAsJsonAsync("/api/inventory", new
            {
                ingredientId,
                quantity = testCase.Quantity,
                unit = testCase.Unit,
            });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var item = await response.Content.ReadFromJsonAsync<InventoryDto>();
            Assert.NotNull(item);
            Assert.Equal(testCase.ExpectedQuantity, item.Quantity);
            Assert.Equal(testCase.ExpectedUnit, item.Unit);
        }
    }

    [Fact]
    public async Task Inventory_requests_validate_input_and_report_missing_items()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var archivedBasilId = await CreateIngredientAsync(client, "Basil", archived: true);

        var invalidCases = new (object Body, string Field)[]
        {
            (new { ingredientId = tomatoId, quantity = "0", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "-1", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "1.2345678", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "0.000000", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "abc", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "1e3", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "1,5", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = " 1 ", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = (string?)null, unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "", unit = "g" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "999999999999", unit = "kg" }, "quantity"),
            (new { ingredientId = tomatoId, quantity = "1", unit = "oz" }, "unit"),
            (new { ingredientId = tomatoId, quantity = "1", unit = "KG" }, "unit"),
            (new { ingredientId = tomatoId, quantity = "1", unit = (string?)null }, "unit"),
            (new { ingredientId = tomatoId, quantity = "1", unit = "" }, "unit"),
            (new { ingredientId = (Guid?)null, quantity = "1", unit = "g" }, "ingredientId"),
            (new { ingredientId = Guid.Empty, quantity = "1", unit = "g" }, "ingredientId"),
            (new { ingredientId = Guid.NewGuid(), quantity = "1", unit = "g" }, "ingredientId"),
            (new { ingredientId = archivedBasilId, quantity = "1", unit = "g" }, "ingredientId"),
            (new { quantity = "1", unit = "g" }, "ingredientId"),
            (new
            {
                ingredientId = tomatoId,
                quantity = "1",
                unit = "g",
                expirationDate = "2026-01-20",
            }, "expirationKind"),
            (new
            {
                ingredientId = tomatoId,
                quantity = "1",
                unit = "g",
                expirationDate = "2026-01-20",
                expirationKind = "useby",
            }, "expirationKind"),
            (new
            {
                ingredientId = tomatoId,
                quantity = "1",
                unit = "g",
                expirationDate = "2026-01-20",
                expirationKind = "",
            }, "expirationKind"),
            (new
            {
                ingredientId = tomatoId,
                quantity = "1",
                unit = "g",
                expirationKind = "useBy",
            }, "expirationKind"),
            (new
            {
                ingredientId = tomatoId,
                quantity = "1",
                unit = "g",
                expirationDate = (string?)null,
                expirationKind = "useBy",
            }, "expirationKind"),
            (new
            {
                ingredientId = tomatoId,
                quantity = "1",
                unit = "g",
                expirationDate = "2026-1-2",
                expirationKind = "useBy",
            }, "expirationDate"),
            (new
            {
                ingredientId = tomatoId,
                quantity = "1",
                unit = "g",
                expirationDate = "2026-02-30",
                expirationKind = "useBy",
            }, "expirationDate"),
            (new
            {
                ingredientId = tomatoId,
                quantity = "1",
                unit = "g",
                expirationDate = "",
                expirationKind = "useBy",
            }, "expirationDate"),
        };

        foreach (var (body, field) in invalidCases)
        {
            var response = await client.PostAsJsonAsync("/api/inventory", body);
            await AssertValidationProblemAsync(response, field);
        }

        var malformed = await client.PostAsync(
            "/api/inventory",
            new StringContent("{not json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("application/problem+json", malformed.Content.Headers.ContentType?.MediaType);

        foreach (var emptyBody in new[] { string.Empty, "{}", "null" })
        {
            var missingBody = await client.PostAsync(
                "/api/inventory",
                new StringContent(emptyBody, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.BadRequest, missingBody.StatusCode);
            Assert.Equal("application/problem+json", missingBody.Content.Headers.ContentType?.MediaType);
        }

        Assert.Empty((await client.GetFromJsonAsync<InventoryDto[]>("/api/inventory"))!);

        var pastDate = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "g",
            expirationDate = "2020-01-01",
            expirationKind = "unknown",
        });
        Assert.Equal(HttpStatusCode.Created, pastDate.StatusCode);
        var pastItem = await pastDate.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(pastItem);
        Assert.Equal(new DateOnly(2020, 1, 1), pastItem.ExpirationDate);
        Assert.Equal("unknown", pastItem.ExpirationKind);
        AssertMatches(pastItem, await client.GetFromJsonAsync<InventoryDto>($"/api/inventory/{pastItem.Id}"));

        var bestBefore = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "g",
            expirationDate = "2026-02-01",
            expirationKind = "bestBefore",
        });
        Assert.Equal(HttpStatusCode.Created, bestBefore.StatusCode);

        var missingId = Guid.NewGuid();
        var missingGet = await client.GetAsync($"/api/inventory/{missingId}");
        await AssertNotFoundAsync(missingGet, missingId);

        var missingPut = await client.PutAsJsonAsync($"/api/inventory/{missingId}", new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "g",
        });
        await AssertNotFoundAsync(missingPut, missingId);

        var missingPutInvalidBody = await client.PutAsJsonAsync($"/api/inventory/{missingId}", new
        {
            ingredientId = tomatoId,
            quantity = "0",
            unit = "g",
        });
        await AssertNotFoundAsync(missingPutInvalidBody, missingId);

        var missingDelete = await client.DeleteAsync($"/api/inventory/{missingId}");
        await AssertNotFoundAsync(missingDelete, missingId);
    }

    [Fact]
    public async Task Inventory_create_merges_only_matching_ingredient_expiration_and_compatible_units()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var basilId = await CreateIngredientAsync(client, "Basil");

        var itemA = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "500",
            unit = "g",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal("500.000000", itemA.Quantity);

        var mergeA = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "kg",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal(HttpStatusCode.OK, mergeA.StatusCode);
        var mergedA = await mergeA.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(mergedA);
        Assert.Equal(itemA.Id, mergedA.Id);
        Assert.Equal("1500.000000", mergedA.Quantity);
        Assert.Equal("g", mergedA.Unit);
        Assert.Equal("2026-01-20", mergedA.ExpirationDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Assert.Equal("useBy", mergedA.ExpirationKind);

        var itemB = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "250",
            unit = "g",
            expirationDate = "2026-01-20",
            expirationKind = "bestBefore",
        });
        var itemC = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "250",
            unit = "g",
            expirationDate = "2026-01-21",
            expirationKind = "useBy",
        });

        var itemD = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "100",
            unit = "g",
        });
        var mergeD = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "50",
            unit = "g",
        });
        Assert.Equal(HttpStatusCode.OK, mergeD.StatusCode);
        var mergedD = await mergeD.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(mergedD);
        Assert.Equal(itemD.Id, mergedD.Id);
        Assert.Equal("150.000000", mergedD.Quantity);
        Assert.Null(mergedD.ExpirationDate);
        Assert.Null(mergedD.ExpirationKind);

        var itemE = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "250",
            unit = "ml",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        var mergeE = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "l",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal(HttpStatusCode.OK, mergeE.StatusCode);
        var mergedE = await mergeE.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(mergedE);
        Assert.Equal(itemE.Id, mergedE.Id);
        Assert.Equal("1250.000000", mergedE.Quantity);
        Assert.Equal("ml", mergedE.Unit);

        var mergeTablespoons = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "2",
            unit = "tbsp",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal(HttpStatusCode.OK, mergeTablespoons.StatusCode);
        var mergedTablespoons = await mergeTablespoons.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(mergedTablespoons);
        Assert.Equal(itemE.Id, mergedTablespoons.Id);
        Assert.Equal("1280.000000", mergedTablespoons.Quantity);

        var itemF = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "piece",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        var mergeF = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "2",
            unit = "piece",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal(HttpStatusCode.OK, mergeF.StatusCode);
        var mergedF = await mergeF.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(mergedF);
        Assert.Equal(itemF.Id, mergedF.Id);
        Assert.Equal("3.000000", mergedF.Quantity);
        Assert.Equal("piece", mergedF.Unit);

        var itemH = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "slice",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        var mergeH = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "slice",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal(HttpStatusCode.OK, mergeH.StatusCode);
        var mergedH = await mergeH.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(mergedH);
        Assert.Equal(itemH.Id, mergedH.Id);
        Assert.Equal("2.000000", mergedH.Quantity);

        var itemG = await CreateItemAsync(client, new
        {
            ingredientId = basilId,
            quantity = "100",
            unit = "g",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });

        var listed = await client.GetFromJsonAsync<InventoryDto[]>("/api/inventory");
        Assert.NotNull(listed);
        Assert.Equal(8, listed.Length);
        Assert.Equal(8, listed.Select(item => item.Id).Distinct().Count());

        AssertItem(listed, itemA.Id, "Tomato", "1500.000000", "g", "2026-01-20", "useBy");
        AssertItem(listed, itemB.Id, "Tomato", "250.000000", "g", "2026-01-20", "bestBefore");
        AssertItem(listed, itemC.Id, "Tomato", "250.000000", "g", "2026-01-21", "useBy");
        AssertItem(listed, itemD.Id, "Tomato", "150.000000", "g", null, null);
        AssertItem(listed, itemE.Id, "Tomato", "1280.000000", "ml", "2026-01-20", "useBy");
        AssertItem(listed, itemF.Id, "Tomato", "3.000000", "piece", "2026-01-20", "useBy");
        AssertItem(listed, itemH.Id, "Tomato", "2.000000", "slice", "2026-01-20", "useBy");
        AssertItem(listed, itemG.Id, "Basil", "100.000000", "g", "2026-01-20", "useBy");
    }

    [Fact]
    public async Task Inventory_update_merges_into_matching_item_or_updates_in_place_and_delete_removes_it()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var basilId = await CreateIngredientAsync(client, "Basil");

        var target = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "kg",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal("1000.000000", target.Quantity);
        Assert.Equal("g", target.Unit);

        var edited = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "500",
            unit = "g",
            expirationDate = "2026-01-25",
            expirationKind = "useBy",
        });

        var mergeUpdate = await client.PutAsJsonAsync($"/api/inventory/{edited.Id}", new
        {
            ingredientId = tomatoId,
            quantity = "2.5",
            unit = "kg",
            expirationDate = "2026-01-20",
            expirationKind = "useBy",
        });
        Assert.Equal(HttpStatusCode.OK, mergeUpdate.StatusCode);
        var merged = await mergeUpdate.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(merged);
        Assert.Equal(target.Id, merged.Id);
        Assert.Equal("3500.000000", merged.Quantity);
        Assert.Equal("g", merged.Unit);
        Assert.Equal("useBy", merged.ExpirationKind);

        var deletedEdited = await client.GetAsync($"/api/inventory/{edited.Id}");
        Assert.Equal(HttpStatusCode.NotFound, deletedEdited.StatusCode);

        var afterMerge = await client.GetFromJsonAsync<InventoryDto[]>("/api/inventory");
        var remaining = Assert.Single(afterMerge!);
        AssertMatches(merged, remaining);

        var update = await client.PutAsJsonAsync($"/api/inventory/{target.Id}", new
        {
            ingredientId = tomatoId,
            quantity = "750",
            unit = "g",
            expirationDate = "2026-03-01",
            expirationKind = "bestBefore",
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(updated);
        Assert.Equal(target.Id, updated.Id);
        Assert.Equal("750.000000", updated.Quantity);
        Assert.Equal("g", updated.Unit);
        Assert.Equal(new DateOnly(2026, 3, 1), updated.ExpirationDate);
        Assert.Equal("bestBefore", updated.ExpirationKind);

        var convertUpdate = await client.PutAsJsonAsync($"/api/inventory/{target.Id}", new
        {
            ingredientId = tomatoId,
            quantity = "1.5",
            unit = "kg",
            expirationDate = "2026-03-01",
            expirationKind = "bestBefore",
        });
        Assert.Equal(HttpStatusCode.OK, convertUpdate.StatusCode);
        var converted = await convertUpdate.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(converted);
        Assert.Equal(target.Id, converted.Id);
        Assert.Equal("1500.000000", converted.Quantity);
        Assert.Equal("g", converted.Unit);

        var clearExpiration = await client.PutAsJsonAsync($"/api/inventory/{target.Id}", new
        {
            ingredientId = basilId,
            quantity = "3",
            unit = "piece",
        });
        Assert.Equal(HttpStatusCode.OK, clearExpiration.StatusCode);
        var clearExpirationJson = await clearExpiration.Content.ReadAsStringAsync();
        using (var document = JsonDocument.Parse(clearExpirationJson))
        {
            AssertNoExpirationProperties(document.RootElement);
        }

        var cleared = JsonSerializer.Deserialize<InventoryDto>(clearExpirationJson, JsonSerializerOptions.Web);
        Assert.NotNull(cleared);
        Assert.Equal(target.Id, cleared.Id);
        Assert.Equal(basilId, cleared.IngredientId);
        Assert.Equal("Basil", cleared.IngredientName);
        Assert.Equal("3.000000", cleared.Quantity);
        Assert.Equal("piece", cleared.Unit);
        Assert.Null(cleared.ExpirationDate);
        Assert.Null(cleared.ExpirationKind);

        var addMatchingBasil = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = basilId,
            quantity = "2",
            unit = "piece",
        });
        Assert.Equal(HttpStatusCode.OK, addMatchingBasil.StatusCode);
        var mergedBasil = await addMatchingBasil.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(mergedBasil);
        Assert.Equal(target.Id, mergedBasil.Id);
        Assert.Equal("5.000000", mergedBasil.Quantity);

        var invalidUpdate = await client.PutAsJsonAsync($"/api/inventory/{target.Id}", new
        {
            ingredientId = basilId,
            quantity = "0",
            unit = "piece",
        });
        await AssertValidationProblemAsync(invalidUpdate, "quantity");

        var missingPut = await client.PutAsJsonAsync($"/api/inventory/{Guid.NewGuid()}", new
        {
            ingredientId = basilId,
            quantity = "1",
            unit = "piece",
        });
        Assert.Equal(HttpStatusCode.NotFound, missingPut.StatusCode);
        Assert.Equal("application/problem+json", missingPut.Content.Headers.ContentType?.MediaType);

        var delete = await client.DeleteAsync($"/api/inventory/{target.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var getDeleted = await client.GetAsync($"/api/inventory/{target.Id}");
        await AssertNotFoundAsync(getDeleted, target.Id);

        Assert.Empty((await client.GetFromJsonAsync<InventoryDto[]>("/api/inventory"))!);

        var deleteAgain = await client.DeleteAsync($"/api/inventory/{target.Id}");
        await AssertNotFoundAsync(deleteAgain, target.Id);
    }

    [Fact]
    public async Task Inventory_merge_rejects_overflowing_combined_quantity()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var item = await CreateItemAsync(client, new
        {
            ingredientId = tomatoId,
            quantity = "999999999999",
            unit = "g",
        });
        Assert.Equal("999999999999.000000", item.Quantity);

        var overflow = await client.PostAsJsonAsync("/api/inventory", new
        {
            ingredientId = tomatoId,
            quantity = "1",
            unit = "g",
        });
        await AssertValidationProblemAsync(overflow, "quantity");

        var listed = await client.GetFromJsonAsync<InventoryDto[]>("/api/inventory");
        var unchanged = Assert.Single(listed!);
        Assert.Equal("999999999999.000000", unchanged.Quantity);
    }

    private static async Task<Guid> CreateIngredientAsync(HttpClient client, string name, bool archived = false)
    {
        var create = await client.PostAsJsonAsync("/api/ingredients", new { name });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var ingredient = await create.Content.ReadFromJsonAsync<IngredientDto>();
        Assert.NotNull(ingredient);
        if (archived)
        {
            var archive = await client.PostAsync($"/api/ingredients/{ingredient.Id}/archive", null);
            Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        }

        return ingredient.Id;
    }

    private static async Task<InventoryDto> CreateItemAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/inventory", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<InventoryDto>();
        Assert.NotNull(item);
        return item;
    }

    private static async Task AssertValidationProblemAsync(HttpResponseMessage response, string expectedField)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty(expectedField, out var fieldErrors), $"Expected errors.{expectedField}");
        Assert.NotEmpty(fieldErrors.EnumerateArray().ToArray());
    }

    private static async Task AssertNotFoundAsync(HttpResponseMessage response, Guid id)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Contains(id.ToString(), problem.RootElement.GetProperty("detail").GetString());
    }

    private static void AssertMatches(InventoryDto expected, InventoryDto? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.IngredientId, actual.IngredientId);
        Assert.Equal(expected.IngredientName, actual.IngredientName);
        Assert.Equal(expected.Quantity, actual.Quantity);
        Assert.Equal(expected.Unit, actual.Unit);
        Assert.Equal(expected.ExpirationDate, actual.ExpirationDate);
        Assert.Equal(expected.ExpirationKind, actual.ExpirationKind);
    }

    private static void AssertItem(
        IReadOnlyList<InventoryDto> items,
        Guid id,
        string ingredientName,
        string quantity,
        string unit,
        string? expirationDate,
        string? expirationKind)
    {
        var item = Assert.Single(items, candidate => candidate.Id == id);
        Assert.Equal(ingredientName, item.IngredientName);
        Assert.Equal(quantity, item.Quantity);
        Assert.Equal(unit, item.Unit);
        Assert.Equal(expirationDate, item.ExpirationDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Assert.Equal(expirationKind, item.ExpirationKind);
    }

    private static void AssertNoExpirationProperties(JsonElement element)
    {
        Assert.False(element.TryGetProperty("expirationDate", out _));
        Assert.False(element.TryGetProperty("expirationKind", out _));
    }

    private sealed record IngredientDto(Guid Id, string Name, bool Archived);

    private sealed record InventoryDto(
        Guid Id,
        Guid IngredientId,
        string IngredientName,
        string Quantity,
        string Unit,
        DateOnly? ExpirationDate,
        string? ExpirationKind);
}
