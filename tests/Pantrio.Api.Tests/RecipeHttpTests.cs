using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantrio.Api.Data;
using Pantrio.Api.Tests.Infrastructure;
using SkiaSharp;

namespace Pantrio.Api.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class RecipeHttpTests(SqlServerFixture sqlServer)
{
    private const string StartTimestamp = "2026-01-15T12:00:00Z";

    [Fact]
    public async Task Recipe_endpoints_require_session_and_round_trip_full_resources()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();

        var anonymousList = await client.GetAsync("/api/recipes");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousList.StatusCode);
        Assert.Equal("application/problem+json", anonymousList.Content.Headers.ContentType?.MediaType);

        var anonymousCreate = await PostRecipeAsync(client, new { title = "Anonymous" });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCreate.StatusCode);
        Assert.Equal("application/problem+json", anonymousCreate.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var basilId = await CreateIngredientAsync(client, "Basil");
        var dinnerId = await CreateTagAsync(client, "Dinner");
        var lunchId = await CreateTagAsync(client, "Lunch");

        var create = await PostRecipeAsync(client, new
        {
            title = "  Tomato soup  ",
            rating = 5,
            prepTimeMinutes = 15,
            cookTimeMinutes = 30,
            servings = 4,
            notes = "Blend before serving.",
            tagIds = new[] { dinnerId, lunchId },
            ingredients = new object[]
            {
                new { ingredientId = tomatoId, quantity = "500", unit = "g", note = "Diced" },
                new { sectionBreak = true },
                new { ingredientId = tomatoId, quantity = "0.5", unit = "kg" },
                new { ingredientId = basilId, quantity = "2", unit = "tbsp" },
            },
            steps = new object[]
            {
                new { instruction = "  Add the tomatoes.  " },
                new { instruction = "Simmer until soft." },
            },
        });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal("application/json", create.Content.Headers.ContentType?.MediaType);
        var created = await create.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal($"/api/recipes/{created.Id}", create.Headers.Location?.OriginalString);
        Assert.Equal("Tomato soup", created.Title);
        Assert.Equal(5, created.Rating);
        Assert.Equal(15, created.PrepTimeMinutes);
        Assert.Equal(30, created.CookTimeMinutes);
        Assert.Equal(4, created.Servings);
        Assert.Equal("Blend before serving.", created.Notes);
        Assert.Equal(StartTimestamp, created.CreatedAt);
        Assert.Equal(StartTimestamp, created.UpdatedAt);

        Assert.Equal(2, created.Tags.Length);
        Assert.Contains(created.Tags, tag => tag.Id == dinnerId && tag.Name == "Dinner");
        Assert.Contains(created.Tags, tag => tag.Id == lunchId && tag.Name == "Lunch");

        Assert.Equal(3, created.Ingredients.Length);
        Assert.All(created.Ingredients, line => Assert.NotEqual(Guid.Empty, line.Id));
        Assert.Equal(1, created.Ingredients[0].Position);
        Assert.Equal(tomatoId, created.Ingredients[0].IngredientId);
        Assert.Equal("Tomato", created.Ingredients[0].IngredientName);
        Assert.Equal("500.000000", created.Ingredients[0].Quantity);
        Assert.Equal("g", created.Ingredients[0].Unit);
        Assert.Equal("Diced", created.Ingredients[0].Note);
        Assert.Equal(3, created.Ingredients[1].Position);
        Assert.Equal(tomatoId, created.Ingredients[1].IngredientId);
        Assert.Equal("500.000000", created.Ingredients[1].Quantity);
        Assert.Equal("g", created.Ingredients[1].Unit);
        Assert.Null(created.Ingredients[1].Note);
        Assert.Equal(4, created.Ingredients[2].Position);
        Assert.Equal(basilId, created.Ingredients[2].IngredientId);
        Assert.Equal("30.000000", created.Ingredients[2].Quantity);
        Assert.Equal("ml", created.Ingredients[2].Unit);

        Assert.Equal(2, created.Steps.Length);
        Assert.All(created.Steps, step => Assert.NotEqual(Guid.Empty, step.Id));
        Assert.Equal(1, created.Steps[0].Position);
        Assert.Equal("Add the tomatoes.", created.Steps[0].Instruction);
        Assert.Equal(2, created.Steps[1].Position);
        Assert.Equal("Simmer until soft.", created.Steps[1].Instruction);
        Assert.NotEqual(created.Steps[0].Id, created.Steps[1].Id);

        var get = await client.GetAsync($"/api/recipes/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        AssertMatches(created, await get.Content.ReadFromJsonAsync<RecipeDto>());

        var listed = await client.GetFromJsonAsync<RecipeDto[]>("/api/recipes");
        Assert.NotNull(listed);
        var listedRecipe = Assert.Single(listed);
        AssertMatches(created, listedRecipe);

        api.Time.Advance(TimeSpan.FromMinutes(5));
        var updatedSteps = new object[]
        {
            new { id = created.Steps[1].Id, instruction = "Simmer gently until soft." },
            new { instruction = "Serve hot." },
            new { id = created.Steps[0].Id, instruction = "Add the chopped tomatoes." },
        };
        var update = await client.PutAsJsonAsync($"/api/recipes/{created.Id}", new
        {
            title = "Roasted tomato soup",
            rating = 4,
            prepTimeMinutes = 20,
            cookTimeMinutes = 40,
            servings = 6,
            notes = "Roast first.",
            tagIds = new[] { lunchId },
            ingredients = new object[]
            {
                new { ingredientId = basilId, quantity = "1", unit = "l", note = "Stock" },
                new { sectionBreak = true },
                new { ingredientId = tomatoId, quantity = "750.5", unit = "g" },
            },
            steps = updatedSteps,
        });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(updated);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("Roasted tomato soup", updated.Title);
        Assert.Equal(4, updated.Rating);
        Assert.Equal(20, updated.PrepTimeMinutes);
        Assert.Equal(40, updated.CookTimeMinutes);
        Assert.Equal(6, updated.Servings);
        Assert.Equal("Roast first.", updated.Notes);
        Assert.Equal(StartTimestamp, updated.CreatedAt);
        Assert.Equal("2026-01-15T12:05:00Z", updated.UpdatedAt);

        var updatedTag = Assert.Single(updated.Tags);
        Assert.Equal(lunchId, updatedTag.Id);
        Assert.Equal("Lunch", updatedTag.Name);

        Assert.Equal(2, updated.Ingredients.Length);
        Assert.Equal(1, updated.Ingredients[0].Position);
        Assert.Equal("1000.000000", updated.Ingredients[0].Quantity);
        Assert.Equal("ml", updated.Ingredients[0].Unit);
        Assert.Equal("Stock", updated.Ingredients[0].Note);
        Assert.Equal(3, updated.Ingredients[1].Position);
        Assert.Equal("750.500000", updated.Ingredients[1].Quantity);
        Assert.Equal("g", updated.Ingredients[1].Unit);
        Assert.Null(updated.Ingredients[1].Note);

        Assert.Equal(3, updated.Steps.Length);
        Assert.Equal(created.Steps[1].Id, updated.Steps[0].Id);
        Assert.Equal(1, updated.Steps[0].Position);
        Assert.Equal("Simmer gently until soft.", updated.Steps[0].Instruction);
        Assert.NotEqual(Guid.Empty, updated.Steps[1].Id);
        Assert.NotEqual(created.Steps[0].Id, updated.Steps[1].Id);
        Assert.NotEqual(created.Steps[1].Id, updated.Steps[1].Id);
        Assert.Equal(2, updated.Steps[1].Position);
        Assert.Equal("Serve hot.", updated.Steps[1].Instruction);
        Assert.Equal(created.Steps[0].Id, updated.Steps[2].Id);
        Assert.Equal(3, updated.Steps[2].Position);
        Assert.Equal("Add the chopped tomatoes.", updated.Steps[2].Instruction);

        api.Time.Advance(TimeSpan.FromMinutes(5));
        var clearOptional = await client.PutAsJsonAsync($"/api/recipes/{created.Id}", new
        {
            title = "Roasted tomato soup",
            ingredients = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } },
            steps = new object[] { new { id = created.Steps[0].Id, instruction = "Add the tomatoes." } },
        });
        Assert.Equal(HttpStatusCode.OK, clearOptional.StatusCode);
        using (var document = JsonDocument.Parse(await clearOptional.Content.ReadAsStringAsync()))
        {
            var root = document.RootElement;
            foreach (var optional in new[]
                     {
                         "rating", "prepTimeMinutes", "cookTimeMinutes", "servings", "notes",
                     })
            {
                Assert.False(root.TryGetProperty(optional, out _), $"Expected {optional} to be omitted.");
            }

            Assert.Equal(StartTimestamp, root.GetProperty("createdAt").GetString());
            Assert.Equal("2026-01-15T12:10:00Z", root.GetProperty("updatedAt").GetString());
            Assert.Empty(root.GetProperty("tags").EnumerateArray().ToArray());
        }

        var delete = await client.DeleteAsync($"/api/recipes/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var getDeleted = await client.GetAsync($"/api/recipes/{created.Id}");
        await AssertNotFoundAsync(getDeleted, created.Id);

        Assert.Empty((await client.GetFromJsonAsync<RecipeDto[]>("/api/recipes"))!);

        var deleteAgain = await client.DeleteAsync($"/api/recipes/{created.Id}");
        await AssertNotFoundAsync(deleteAgain, created.Id);
    }

    [Fact]
    public async Task Recipe_photos_are_normalized_stored_and_streamed_through_protected_urls()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);
        var tomatoId = await CreateIngredientAsync(client, "Tomato");

        var coverUpload = CreateImageBytes(2000, 1000, SKEncodedImageFormat.Jpeg);
        var exifStepUpload = Convert.FromBase64String(ExifFixtureJpegBase64);
        var exifStepSourceText = Encoding.ASCII.GetString(exifStepUpload);
        Assert.Contains("Exif", exifStepSourceText);
        Assert.Contains("PantrioTestCamera", exifStepSourceText);
        var pngStepUpload = CreateImageBytes(800, 1200, SKEncodedImageFormat.Png);
        var create = await PostRecipeWithMediaAsync(
            client,
            new
            {
                title = "Photo soup",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } },
                steps = new object[]
                {
                    new { instruction = "Add the tomatoes." },
                    new { instruction = "Serve." },
                    new { instruction = "Garnish." },
                },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (coverUpload, "image/jpeg", "cover.jpg"),
                ["stepPhoto_0"] = (exifStepUpload, "image/jpeg", "step.jpg"),
                ["stepPhoto_1"] = (pngStepUpload, "image/png", "step.png"),
            });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.CoverPhotoId);
        Assert.Equal($"/api/recipes/{created.Id}/cover", created.CoverPhotoUrl);
        Assert.Equal(3, created.Steps.Length);
        Assert.NotEqual(Guid.Empty, created.Steps[0].PhotoId);
        Assert.Equal($"/api/recipes/{created.Id}/steps/{created.Steps[0].Id}/photo", created.Steps[0].PhotoUrl);
        Assert.NotEqual(Guid.Empty, created.Steps[1].PhotoId);
        Assert.Equal($"/api/recipes/{created.Id}/steps/{created.Steps[1].Id}/photo", created.Steps[1].PhotoUrl);
        Assert.Null(created.Steps[2].PhotoId);
        Assert.Null(created.Steps[2].PhotoUrl);

        using var anonymousClient = api.CreateClient();
        var anonymousCover = await anonymousClient.GetAsync(created.CoverPhotoUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCover.StatusCode);
        Assert.Equal("application/problem+json", anonymousCover.Content.Headers.ContentType?.MediaType);
        var anonymousStep = await anonymousClient.GetAsync(created.Steps[0].PhotoUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousStep.StatusCode);

        var coverResponse = await client.GetAsync(created.CoverPhotoUrl);
        Assert.Equal(HttpStatusCode.OK, coverResponse.StatusCode);
        Assert.Equal("image/webp", coverResponse.Content.Headers.ContentType?.MediaType);
        var coverBytes = await coverResponse.Content.ReadAsByteArrayAsync();
        AssertWebpImage(coverBytes, 1600, 800);

        var exifStepResponse = await client.GetAsync(created.Steps[0].PhotoUrl);
        Assert.Equal(HttpStatusCode.OK, exifStepResponse.StatusCode);
        Assert.Equal("image/webp", exifStepResponse.Content.Headers.ContentType?.MediaType);
        var exifStepBytes = await exifStepResponse.Content.ReadAsByteArrayAsync();
        AssertWebpImage(exifStepBytes, 64, 48);
        var exifStepText = Encoding.ASCII.GetString(exifStepBytes);
        Assert.DoesNotContain("PantrioTestCamera", exifStepText);
        Assert.DoesNotContain("Secret metadata", exifStepText);
        Assert.DoesNotContain("Exif", exifStepText);

        var pngStepResponse = await client.GetAsync(created.Steps[1].PhotoUrl);
        Assert.Equal(HttpStatusCode.OK, pngStepResponse.StatusCode);
        Assert.Equal("image/webp", pngStepResponse.Content.Headers.ContentType?.MediaType);
        AssertWebpImage(await pngStepResponse.Content.ReadAsByteArrayAsync(), 800, 1200);

        using var scope = api.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var storedCover = await db.RecipePhotos.SingleAsync(photo => photo.Id == created.CoverPhotoId);
        Assert.Equal("image/webp", storedCover.ContentType);
        Assert.Equal(1600, storedCover.Width);
        Assert.Equal(800, storedCover.Height);
        Assert.Equal(coverBytes.Length, storedCover.SizeBytes);
        Assert.NotEmpty(storedCover.Data);
    }

    [Fact]
    public async Task Recipe_media_uploads_reject_unsupported_and_oversized_files_without_writing()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);
        var tomatoId = await CreateIngredientAsync(client, "Tomato");

        var validRecipe = new
        {
            title = "Media validation soup",
            ingredients = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } },
            steps = new object[] { new { instruction = "Cook." } },
        };
        var validImage = CreateImageBytes(320, 200, SKEncodedImageFormat.Png);

        var unsupported = await PostRecipeWithMediaAsync(
            client,
            validRecipe,
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (validImage, "image/gif", "cover.gif"),
            });
        await AssertProblemWithFieldAsync(unsupported, HttpStatusCode.UnsupportedMediaType, "coverPhoto");

        var mismatched = await PostRecipeWithMediaAsync(
            client,
            validRecipe,
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["stepPhoto_0"] = (validImage, "image/jpeg", "step.jpg"),
            });
        await AssertProblemWithFieldAsync(mismatched, HttpStatusCode.UnsupportedMediaType, "stepPhoto_0");

        var invalidImage = await PostRecipeWithMediaAsync(
            client,
            validRecipe,
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = ([1, 2, 3, 4, 5], "image/jpeg", "cover.jpg"),
            });
        await AssertProblemWithFieldAsync(invalidImage, HttpStatusCode.UnsupportedMediaType, "coverPhoto");

        var oversize = new byte[(10 * 1024 * 1024) + 1];
        var tooLarge = await PostRecipeWithMediaAsync(
            client,
            validRecipe,
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (oversize, "image/jpeg", "large.jpg"),
            });
        await AssertProblemWithFieldAsync(tooLarge, HttpStatusCode.RequestEntityTooLarge, "coverPhoto");

        var invalidFields = await PostRecipeWithMediaAsync(
            client,
            new
            {
                title = "   ",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } },
                steps = new object[] { new { instruction = "Cook." } },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (validImage, "image/png", "cover.png"),
            });
        await AssertValidationProblemAsync(invalidFields, "title");
        Assert.Empty((await client.GetFromJsonAsync<RecipeDto[]>("/api/recipes"))!);
        Assert.Equal(0, await CountPhotosAsync(api));

        var webpUpload = CreateImageBytes(320, 200, SKEncodedImageFormat.Webp);
        var webpCreate = await PostRecipeWithMediaAsync(
            client,
            validRecipe,
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (webpUpload, "image/webp", "cover.webp"),
            });
        Assert.Equal(HttpStatusCode.Created, webpCreate.StatusCode);
        var webpRecipe = await webpCreate.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(webpRecipe);
        AssertWebpImage(await GetPhotoBytesAsync(client, webpRecipe.CoverPhotoUrl!), 320, 200);
    }

    [Fact]
    public async Task Recipe_media_upload_over_request_limit_returns_payload_too_large()
    {
        await using var api = await TestApi.CreateAsync(
            sqlServer,
            configureServices: services =>
            {
                services.Configure<FormOptions>(options =>
                {
                    options.MultipartBodyLengthLimit = 1024;
                });
            });
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);
        var tomatoId = await CreateIngredientAsync(client, "Tomato");

        var tooLarge = await PostRecipeWithMediaAsync(
            client,
            new
            {
                title = "Too large request",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } },
                steps = new object[] { new { instruction = "Cook." } },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (new byte[4096], "image/png", "cover.png"),
            });

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        Assert.Equal("application/problem+json", tooLarge.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await tooLarge.Content.ReadAsStringAsync());
        Assert.Equal(413, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Empty((await client.GetFromJsonAsync<RecipeDto[]>("/api/recipes"))!);
        Assert.Equal(0, await CountPhotosAsync(api));
    }

    [Fact]
    public async Task Recipe_updates_retain_replace_and_remove_photos_and_clean_up_deleted_steps_and_recipes()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);
        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var ingredientLines = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } };

        var create = await PostRecipeWithMediaAsync(
            client,
            new
            {
                title = "Media soup",
                ingredients = ingredientLines,
                steps = new object[]
                {
                    new { instruction = "Step one." },
                    new { instruction = "Step two." },
                },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (CreateImageBytes(1000, 500, SKEncodedImageFormat.Jpeg), "image/jpeg", "cover.jpg"),
                ["stepPhoto_0"] = (CreateImageBytes(300, 200, SKEncodedImageFormat.Png), "image/png", "step0.png"),
                ["stepPhoto_1"] = (CreateImageBytes(200, 300, SKEncodedImageFormat.Webp), "image/webp", "step1.webp"),
            });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = (await create.Content.ReadFromJsonAsync<RecipeDto>())!;
        Assert.Equal(3, await CountPhotosAsync(api));
        var firstStep = created.Steps[0];
        var secondStep = created.Steps[1];
        var firstCoverUrl = created.CoverPhotoUrl!;
        var firstStepPhotoUrl = firstStep.PhotoUrl!;
        var secondStepPhotoUrl = secondStep.PhotoUrl!;

        var retainedResponse = await PutRecipeAsync(client, created.Id, new
        {
            title = "Media soup",
            ingredients = ingredientLines,
            coverPhotoId = created.CoverPhotoId,
            steps = new object[]
            {
                new { id = firstStep.Id, instruction = "Step one retained.", photoId = firstStep.PhotoId },
                new { id = secondStep.Id, instruction = "Step two retained.", photoId = secondStep.PhotoId },
                new { instruction = "Step three." },
            },
        });
        Assert.Equal(HttpStatusCode.OK, retainedResponse.StatusCode);
        var retained = (await retainedResponse.Content.ReadFromJsonAsync<RecipeDto>())!;
        Assert.Equal(created.CoverPhotoId, retained.CoverPhotoId);
        Assert.Equal(firstStep.Id, retained.Steps[0].Id);
        Assert.Equal(firstStep.PhotoId, retained.Steps[0].PhotoId);
        Assert.Equal(secondStep.Id, retained.Steps[1].Id);
        Assert.Equal(secondStep.PhotoId, retained.Steps[1].PhotoId);
        Assert.Null(retained.Steps[2].PhotoId);
        var thirdStep = retained.Steps[2];
        Assert.Equal(3, await CountPhotosAsync(api));

        var removedResponse = await PutRecipeAsync(client, created.Id, new
        {
            title = "Media soup",
            ingredients = ingredientLines,
            coverPhotoId = (Guid?)null,
            steps = new object[]
            {
                new { id = firstStep.Id, instruction = "Step one without photo.", photoId = (Guid?)null },
                new { id = secondStep.Id, instruction = "Step two retained.", photoId = secondStep.PhotoId },
                new { id = thirdStep.Id, instruction = "Step three.", photoId = (Guid?)null },
            },
        });
        Assert.Equal(HttpStatusCode.OK, removedResponse.StatusCode);
        var removed = (await removedResponse.Content.ReadFromJsonAsync<RecipeDto>())!;
        Assert.Null(removed.CoverPhotoId);
        Assert.Null(removed.CoverPhotoUrl);
        Assert.Null(removed.Steps[0].PhotoId);
        Assert.Equal(secondStep.PhotoId, removed.Steps[1].PhotoId);
        Assert.Null(removed.Steps[2].PhotoId);
        Assert.Equal(1, await CountPhotosAsync(api));
        await AssertPhotoNotFoundAsync(client, firstCoverUrl);
        await AssertPhotoNotFoundAsync(client, firstStepPhotoUrl);
        AssertWebpImage(await GetPhotoBytesAsync(client, secondStepPhotoUrl), 200, 300);

        var replacedResponse = await PutRecipeWithMediaAsync(
            client,
            created.Id,
            new
            {
                title = "Media soup",
                ingredients = ingredientLines,
                coverPhotoId = (Guid?)null,
                steps = new object[]
                {
                    new { id = firstStep.Id, instruction = "Step one with new photo." },
                    new { id = thirdStep.Id, instruction = "Step three with photo." },
                },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (CreateImageBytes(640, 480, SKEncodedImageFormat.Png), "image/png", "cover.png"),
                ["stepPhoto_0"] = (CreateImageBytes(400, 300, SKEncodedImageFormat.Jpeg), "image/jpeg", "step0.jpg"),
                ["stepPhoto_1"] = (CreateImageBytes(360, 240, SKEncodedImageFormat.Webp), "image/webp", "step1.webp"),
            });
        Assert.Equal(HttpStatusCode.OK, replacedResponse.StatusCode);
        var replaced = (await replacedResponse.Content.ReadFromJsonAsync<RecipeDto>())!;
        Assert.Equal(2, replaced.Steps.Length);
        Assert.Equal(firstStep.Id, replaced.Steps[0].Id);
        Assert.Equal(thirdStep.Id, replaced.Steps[1].Id);
        Assert.NotNull(replaced.CoverPhotoId);
        Assert.NotEqual(created.CoverPhotoId, replaced.CoverPhotoId);
        Assert.NotNull(replaced.Steps[0].PhotoId);
        Assert.NotEqual(firstStep.PhotoId, replaced.Steps[0].PhotoId);
        Assert.NotNull(replaced.Steps[1].PhotoId);
        Assert.Equal(3, await CountPhotosAsync(api));
        await AssertPhotoIdsAbsentAsync(api, created.CoverPhotoId, firstStep.PhotoId, secondStep.PhotoId);
        await AssertPhotoNotFoundAsync(client, secondStepPhotoUrl);
        AssertWebpImage(await GetPhotoBytesAsync(client, replaced.CoverPhotoUrl!), 640, 480);
        AssertWebpImage(await GetPhotoBytesAsync(client, replaced.Steps[0].PhotoUrl!), 400, 300);
        AssertWebpImage(await GetPhotoBytesAsync(client, replaced.Steps[1].PhotoUrl!), 360, 240);

        var addedStepResponse = await PutRecipeWithMediaAsync(
            client,
            created.Id,
            new
            {
                title = "Media soup",
                ingredients = ingredientLines,
                coverPhotoId = replaced.CoverPhotoId,
                steps = new object[]
                {
                    new
                    {
                        id = firstStep.Id,
                        instruction = "Step one with new photo.",
                        photoId = replaced.Steps[0].PhotoId,
                    },
                    new
                    {
                        id = thirdStep.Id,
                        instruction = "Step three with photo.",
                        photoId = replaced.Steps[1].PhotoId,
                    },
                    new { instruction = "Step four with photo." },
                },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["stepPhoto_2"] = (CreateImageBytes(500, 500, SKEncodedImageFormat.Png), "image/png", "step2.png"),
            });
        Assert.Equal(HttpStatusCode.OK, addedStepResponse.StatusCode);
        var addedStep = (await addedStepResponse.Content.ReadFromJsonAsync<RecipeDto>())!;
        Assert.Equal(3, addedStep.Steps.Length);
        Assert.Equal(replaced.CoverPhotoId, addedStep.CoverPhotoId);
        Assert.Equal(replaced.Steps[0].PhotoId, addedStep.Steps[0].PhotoId);
        Assert.Equal(replaced.Steps[1].PhotoId, addedStep.Steps[1].PhotoId);
        Assert.NotNull(addedStep.Steps[2].PhotoId);
        Assert.NotEqual(firstStep.Id, addedStep.Steps[2].Id);
        Assert.Equal(4, await CountPhotosAsync(api));
        AssertWebpImage(await GetPhotoBytesAsync(client, addedStep.Steps[2].PhotoUrl!), 500, 500);
        var fourthStep = addedStep.Steps[2];

        var clearedResponse = await PutRecipeAsync(client, created.Id, new
        {
            title = "Media soup",
            ingredients = ingredientLines,
            coverPhotoId = (Guid?)null,
            steps = new object[]
            {
                new { id = firstStep.Id, instruction = "Step one.", photoId = (Guid?)null },
                new { id = thirdStep.Id, instruction = "Step three.", photoId = (Guid?)null },
                new { id = fourthStep.Id, instruction = "Step four.", photoId = (Guid?)null },
            },
        });
        Assert.Equal(HttpStatusCode.OK, clearedResponse.StatusCode);
        var cleared = (await clearedResponse.Content.ReadFromJsonAsync<RecipeDto>())!;
        Assert.Null(cleared.CoverPhotoId);
        Assert.All(cleared.Steps, step => Assert.Null(step.PhotoId));
        Assert.Equal(0, await CountPhotosAsync(api));
        await AssertPhotoNotFoundAsync(client, replaced.CoverPhotoUrl!);
        await AssertPhotoNotFoundAsync(client, replaced.Steps[0].PhotoUrl!);
        await AssertPhotoNotFoundAsync(client, replaced.Steps[1].PhotoUrl!);
        await AssertPhotoNotFoundAsync(client, addedStep.Steps[2].PhotoUrl!);

        var reuploadResponse = await PutRecipeWithMediaAsync(
            client,
            created.Id,
            new
            {
                title = "Media soup",
                ingredients = ingredientLines,
                coverPhotoId = (Guid?)null,
                steps = new object[]
                {
                    new { id = firstStep.Id, instruction = "Step one." },
                    new { id = thirdStep.Id, instruction = "Step three." },
                    new { id = fourthStep.Id, instruction = "Step four." },
                },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (CreateImageBytes(320, 200, SKEncodedImageFormat.Jpeg), "image/jpeg", "cover.jpg"),
                ["stepPhoto_0"] = (CreateImageBytes(320, 200, SKEncodedImageFormat.Png), "image/png", "step.png"),
            });
        Assert.Equal(HttpStatusCode.OK, reuploadResponse.StatusCode);
        var reuploaded = (await reuploadResponse.Content.ReadFromJsonAsync<RecipeDto>())!;
        Assert.Equal(2, await CountPhotosAsync(api));
        var currentCoverUrl = reuploaded.CoverPhotoUrl!;
        var currentStepPhotoUrl = reuploaded.Steps[0].PhotoUrl!;

        var failedUpdate = await PutRecipeWithMediaAsync(
            client,
            created.Id,
            new
            {
                title = "   ",
                ingredients = ingredientLines,
                steps = new object[] { new { id = firstStep.Id, instruction = "Step one." } },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (CreateImageBytes(320, 200, SKEncodedImageFormat.Png), "image/png", "new.png"),
            });
        await AssertValidationProblemAsync(failedUpdate, "title");
        Assert.Equal(2, await CountPhotosAsync(api));
        AssertWebpImage(await GetPhotoBytesAsync(client, currentCoverUrl), 320, 200);

        var delete = await client.DeleteAsync($"/api/recipes/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(0, await CountPhotosAsync(api));
        await AssertPhotoNotFoundAsync(client, currentCoverUrl);
        await AssertPhotoNotFoundAsync(client, currentStepPhotoUrl);
    }

    [Fact]
    public async Task Recipe_photo_ids_are_validated_per_recipe_and_step()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);
        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var ingredientLines = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } };

        var createWithIds = await PostRecipeWithMediaAsync(
            client,
            new
            {
                title = "Invalid ids",
                ingredients = ingredientLines,
                coverPhotoId = Guid.NewGuid(),
                steps = new object[] { new { instruction = "Cook.", photoId = Guid.NewGuid() } },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>());
        await AssertValidationProblemAsync(createWithIds, "coverPhotoId");
        await AssertValidationProblemAsync(createWithIds, "steps[0].photoId");

        var create = await PostRecipeWithMediaAsync(
            client,
            new
            {
                title = "Valid media recipe",
                ingredients = ingredientLines,
                steps = new object[] { new { instruction = "Cook." } },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["coverPhoto"] = (CreateImageBytes(100, 80, SKEncodedImageFormat.Png), "image/png", "cover.png"),
            });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = (await create.Content.ReadFromJsonAsync<RecipeDto>())!;

        var wrongCoverId = await PutRecipeAsync(client, created.Id, new
        {
            title = "Valid media recipe",
            ingredients = ingredientLines,
            coverPhotoId = Guid.NewGuid(),
            steps = new object[] { new { id = created.Steps[0].Id, instruction = "Cook." } },
        });
        await AssertValidationProblemAsync(wrongCoverId, "coverPhotoId");

        var wrongStepPhotoId = await PutRecipeAsync(client, created.Id, new
        {
            title = "Valid media recipe",
            ingredients = ingredientLines,
            coverPhotoId = created.CoverPhotoId,
            steps = new object[]
            {
                new { id = created.Steps[0].Id, instruction = "Cook.", photoId = Guid.NewGuid() },
            },
        });
        await AssertValidationProblemAsync(wrongStepPhotoId, "steps[0].photoId");

        var outOfRangeStepPhoto = await PostRecipeWithMediaAsync(
            client,
            new
            {
                title = "Out of range",
                ingredients = ingredientLines,
                steps = new object[] { new { instruction = "Cook." } },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["stepPhoto_3"] = (CreateImageBytes(100, 80, SKEncodedImageFormat.Png), "image/png", "step.png"),
            });
        await AssertValidationProblemAsync(outOfRangeStepPhoto, "steps");

        var unknownPart = await PostRecipeWithMediaAsync(
            client,
            new
            {
                title = "Unknown part",
                ingredients = ingredientLines,
                steps = new object[] { new { instruction = "Cook." } },
            },
            new Dictionary<string, (byte[] Bytes, string ContentType, string FileName)>
            {
                ["otherPhoto"] = (CreateImageBytes(100, 80, SKEncodedImageFormat.Png), "image/png", "step.png"),
            });
        await AssertValidationProblemAsync(unknownPart, "otherPhoto");
    }

    [Fact]
    public async Task Recipe_omits_unset_optional_values()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var create = await PostRecipeAsync(client, new
        {
            title = "Plain tomato",
            ingredients = new object[]
            {
                new { ingredientId = tomatoId, quantity = "1.5", unit = "piece" },
            },
            steps = new object[] { new { instruction = "Eat." } },
        });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var json = await create.Content.ReadAsStringAsync();
        using (var document = JsonDocument.Parse(json))
        {
            var root = document.RootElement;
            foreach (var optional in new[]
                     {
                         "rating", "prepTimeMinutes", "cookTimeMinutes", "servings", "notes",
                     })
            {
                Assert.False(root.TryGetProperty(optional, out _), $"Expected {optional} to be omitted.");
            }

            Assert.Equal(JsonValueKind.Array, root.GetProperty("tags").ValueKind);
            Assert.Empty(root.GetProperty("tags").EnumerateArray().ToArray());
            var ingredient = root.GetProperty("ingredients")[0];
            Assert.False(ingredient.TryGetProperty("note", out _));
            Assert.Equal("1.500000", ingredient.GetProperty("quantity").GetString());
            Assert.Equal("piece", ingredient.GetProperty("unit").GetString());
            var step = root.GetProperty("steps")[0];
            Assert.True(step.GetProperty("id").GetGuid() != Guid.Empty);
            Assert.Equal(1, step.GetProperty("position").GetInt32());
        }
    }

    [Fact]
    public async Task Recipe_requests_validate_input_and_report_problem_details()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var archivedBasilId = await CreateIngredientAsync(client, "Basil", archived: true);

        var validIngredient = new { ingredientId = tomatoId, quantity = "500", unit = "g" };
        var validStep = new { instruction = "Cook." };

        var invalidCases = new (object Recipe, string Field)[]
        {
            (new { title = (string?)null, ingredients = new[] { validIngredient }, steps = new[] { validStep } }, "title"),
            (new { title = "   ", ingredients = new[] { validIngredient }, steps = new[] { validStep } }, "title"),
            (new
            {
                title = new string('x', 201),
                ingredients = new[] { validIngredient },
                steps = new[] { validStep },
            }, "title"),
            (new { title = "Soup", rating = 0, ingredients = new[] { validIngredient }, steps = new[] { validStep } }, "rating"),
            (new { title = "Soup", rating = 6, ingredients = new[] { validIngredient }, steps = new[] { validStep } }, "rating"),
            (new
            {
                title = "Soup", prepTimeMinutes = 0, ingredients = new[] { validIngredient }, steps = new[] { validStep },
            }, "prepTimeMinutes"),
            (new
            {
                title = "Soup", cookTimeMinutes = -5, ingredients = new[] { validIngredient }, steps = new[] { validStep },
            }, "cookTimeMinutes"),
            (new { title = "Soup", servings = 0, ingredients = new[] { validIngredient }, steps = new[] { validStep } }, "servings"),
            (new { title = "Soup", ingredients = Array.Empty<object>(), steps = new[] { validStep } }, "ingredients"),
            (new { title = "Soup", steps = new[] { validStep } }, "ingredients"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = (Guid?)null, quantity = "1", unit = "g" } },
                steps = new[] { validStep },
            }, "ingredients[0].ingredientId"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { sectionBreak = true } },
                steps = new[] { validStep },
            }, "ingredients"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { sectionBreak = true, ingredientId = tomatoId } },
                steps = new[] { validStep },
            }, "ingredients[0]"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = Guid.Empty, quantity = "1", unit = "g" } },
                steps = new[] { validStep },
            }, "ingredients[0].ingredientId"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = Guid.NewGuid(), quantity = "1", unit = "g" } },
                steps = new[] { validStep },
            }, "ingredients[0].ingredientId"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = archivedBasilId, quantity = "1", unit = "g" } },
                steps = new[] { validStep },
            }, "ingredients[0].ingredientId"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "0", unit = "g" } },
                steps = new[] { validStep },
            }, "ingredients[0].quantity"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "-1", unit = "g" } },
                steps = new[] { validStep },
            }, "ingredients[0].quantity"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "1.2345678", unit = "g" } },
                steps = new[] { validStep },
            }, "ingredients[0].quantity"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "abc", unit = "g" } },
                steps = new[] { validStep },
            }, "ingredients[0].quantity"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "999999999999", unit = "kg" } },
                steps = new[] { validStep },
            }, "ingredients[0].quantity"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "1", unit = "oz" } },
                steps = new[] { validStep },
            }, "ingredients[0].unit"),
            (new
            {
                title = "Soup",
                ingredients = new object[] { new { ingredientId = tomatoId, quantity = "1", unit = (string?)null } },
                steps = new[] { validStep },
            }, "ingredients[0].unit"),
            (new { title = "Soup", ingredients = new[] { validIngredient }, steps = Array.Empty<object>() }, "steps"),
            (new { title = "Soup", ingredients = new[] { validIngredient } }, "steps"),
            (new
            {
                title = "Soup",
                ingredients = new[] { validIngredient },
                steps = new object[] { new { instruction = "   " } },
            }, "steps[0].instruction"),
            (new
            {
                title = "Soup",
                tagIds = new[] { Guid.NewGuid() },
                ingredients = new[] { validIngredient },
                steps = new[] { validStep },
            }, "tagIds"),
            (new
            {
                title = "Soup",
                ingredients = new[] { validIngredient },
                steps = new object[] { new { id = Guid.NewGuid(), instruction = "Cook." } },
            }, "steps[0].id"),
        };

        foreach (var (recipe, field) in invalidCases)
        {
            var response = await PostRecipeAsync(client, recipe);
            await AssertValidationProblemAsync(response, field);
        }

        Assert.Empty((await client.GetFromJsonAsync<RecipeDto[]>("/api/recipes"))!);

        var invalidJson = await client.PostAsync(
            "/api/recipes",
            new MultipartFormDataContent
            {
                { new StringContent("{not json", Encoding.UTF8, "application/json"), "recipe" },
            });
        await AssertValidationProblemAsync(invalidJson, "recipe");

        var missingPart = await client.PostAsync(
            "/api/recipes",
            new MultipartFormDataContent { { new StringContent("Soup"), "title" } });
        await AssertValidationProblemAsync(missingPart, "recipe");

        var notMultipart = await client.PostAsync(
            "/api/recipes",
            new StringContent("{\"title\":\"Soup\"}", Encoding.UTF8, "application/json"));
        await AssertValidationProblemAsync(notMultipart, "recipe");

        var missingId = Guid.NewGuid();
        var missingGet = await client.GetAsync($"/api/recipes/{missingId}");
        await AssertNotFoundAsync(missingGet, missingId);

        var missingPut = await client.PutAsJsonAsync($"/api/recipes/{missingId}", new
        {
            title = "Soup",
            ingredients = new[] { validIngredient },
            steps = new[] { validStep },
        });
        await AssertNotFoundAsync(missingPut, missingId);

        var missingDelete = await client.DeleteAsync($"/api/recipes/{missingId}");
        await AssertNotFoundAsync(missingDelete, missingId);

        await using var apiWithCreate = await TestApi.CreateAsync(sqlServer);
        using var clientWithCreate = apiWithCreate.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(clientWithCreate)).StatusCode);
        var otherTomatoId = await CreateIngredientAsync(clientWithCreate, "Tomato");
        var createValid = await PostRecipeAsync(clientWithCreate, new
        {
            title = "Valid",
            ingredients = new object[] { new { ingredientId = otherTomatoId, quantity = "1", unit = "g" } },
            steps = new object[] { new { instruction = "Cook." } },
        });
        var createdRecipe = await createValid.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(createdRecipe);

        var invalidPut = await clientWithCreate.PutAsJsonAsync($"/api/recipes/{createdRecipe.Id}", new
        {
            title = "",
            ingredients = Array.Empty<object>(),
            steps = Array.Empty<object>(),
        });
        await AssertValidationProblemAsync(invalidPut, "title");
        await AssertValidationProblemAsync(invalidPut, "ingredients");
        await AssertValidationProblemAsync(invalidPut, "steps");

        var malformedPut = await clientWithCreate.PutAsync(
            $"/api/recipes/{createdRecipe.Id}",
            new StringContent("{not json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformedPut.StatusCode);
        Assert.Equal("application/problem+json", malformedPut.Content.Headers.ContentType?.MediaType);

        var afterFailedUpdates = await clientWithCreate.GetFromJsonAsync<RecipeDto[]>("/api/recipes");
        var unchanged = Assert.Single(afterFailedUpdates!);
        Assert.Equal("Valid", unchanged.Title);
    }

    [Fact]
    public async Task Recipe_updates_require_known_unique_step_ids()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);
        var tomatoId = await CreateIngredientAsync(client, "Tomato");

        var create = await PostRecipeAsync(client, new
        {
            title = "Soup",
            ingredients = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } },
            steps = new object[]
            {
                new { instruction = "First." },
                new { instruction = "Second." },
            },
        });
        var created = await create.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(created);

        var unknownStepId = Guid.NewGuid();
        var unknownStep = await PutRecipeAsync(client, created.Id, new
        {
            title = "Soup",
            ingredients = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } },
            steps = new object[] { new { id = unknownStepId, instruction = "First." } },
        });
        await AssertValidationProblemAsync(unknownStep, "steps[0].id");

        var duplicateStep = await PutRecipeAsync(client, created.Id, new
        {
            title = "Soup",
            ingredients = new object[] { new { ingredientId = tomatoId, quantity = "500", unit = "g" } },
            steps = new object[]
            {
                new { id = created.Steps[0].Id, instruction = "First." },
                new { id = created.Steps[0].Id, instruction = "Again." },
            },
        });
        await AssertValidationProblemAsync(duplicateStep, "steps[1].id");

        var unchanged = await client.GetFromJsonAsync<RecipeDto>($"/api/recipes/{created.Id}");
        Assert.NotNull(unchanged);
        Assert.Equal(2, unchanged.Steps.Length);
        Assert.Equal(created.Steps[0].Id, unchanged.Steps[0].Id);
        Assert.Equal(created.Steps[1].Id, unchanged.Steps[1].Id);
    }

    [Fact]
    public async Task Recipe_updates_allow_existing_archived_ingredient_lines_but_not_new_ones()
    {
        await using var api = await TestApi.CreateAsync(sqlServer);
        using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await TestApi.LoginAsync(client)).StatusCode);

        var tomatoId = await CreateIngredientAsync(client, "Tomato");
        var basilId = await CreateIngredientAsync(client, "Basil");
        var oreganoId = await CreateIngredientAsync(client, "Oregano");

        var create = await PostRecipeAsync(client, new
        {
            title = "Soup",
            ingredients = new object[]
            {
                new { ingredientId = tomatoId, quantity = "500", unit = "g" },
                new { ingredientId = basilId, quantity = "2", unit = "piece" },
            },
            steps = new object[] { new { instruction = "Cook." } },
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(created);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/ingredients/{basilId}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/ingredients/{oreganoId}/archive", null)).StatusCode);

        var newRecipeWithArchived = await PostRecipeAsync(client, new
        {
            title = "New soup",
            ingredients = new object[] { new { ingredientId = basilId, quantity = "2", unit = "piece" } },
            steps = new object[] { new { instruction = "Cook." } },
        });
        await AssertValidationProblemAsync(newRecipeWithArchived, "ingredients[0].ingredientId");

        var addingArchivedLine = await PutRecipeAsync(client, created.Id, new
        {
            title = "Soup",
            ingredients = new object[]
            {
                new { ingredientId = tomatoId, quantity = "500", unit = "g" },
                new { ingredientId = basilId, quantity = "2", unit = "piece" },
                new { ingredientId = oreganoId, quantity = "1", unit = "tsp" },
            },
            steps = new object[] { new { instruction = "Cook." } },
        });
        await AssertValidationProblemAsync(addingArchivedLine, "ingredients[2].ingredientId");

        var keepingArchivedLine = await PutRecipeAsync(client, created.Id, new
        {
            title = "Better soup",
            ingredients = new object[]
            {
                new { ingredientId = tomatoId, quantity = "600", unit = "g" },
                new { ingredientId = basilId, quantity = "3", unit = "piece" },
            },
            steps = new object[] { new { instruction = "Cook better." } },
        });
        Assert.Equal(HttpStatusCode.OK, keepingArchivedLine.StatusCode);
        var updated = await keepingArchivedLine.Content.ReadFromJsonAsync<RecipeDto>();
        Assert.NotNull(updated);
        Assert.Equal("Better soup", updated.Title);
        Assert.Equal(2, updated.Ingredients.Length);
        Assert.Contains(updated.Ingredients, line => line.IngredientId == basilId && line.IngredientName == "Basil");

        var removingArchivedLine = await PutRecipeAsync(client, created.Id, new
        {
            title = "Better soup",
            ingredients = new object[] { new { ingredientId = tomatoId, quantity = "600", unit = "g" } },
            steps = new object[] { new { instruction = "Cook better." } },
        });
        Assert.Equal(HttpStatusCode.OK, removingArchivedLine.StatusCode);

        var reAddingArchivedLine = await PutRecipeAsync(client, created.Id, new
        {
            title = "Better soup",
            ingredients = new object[]
            {
                new { ingredientId = tomatoId, quantity = "600", unit = "g" },
                new { ingredientId = basilId, quantity = "3", unit = "piece" },
            },
            steps = new object[] { new { instruction = "Cook better." } },
        });
        await AssertValidationProblemAsync(reAddingArchivedLine, "ingredients[1].ingredientId");
    }

    private static async Task<HttpResponseMessage> PostRecipeAsync(HttpClient client, object recipe)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(JsonSerializer.Serialize(recipe), Encoding.UTF8, "application/json"), "recipe" },
        };
        return await client.PostAsync("/api/recipes", content);
    }

    private static async Task<HttpResponseMessage> PostRecipeWithMediaAsync(
        HttpClient client,
        object recipe,
        IReadOnlyDictionary<string, (byte[] Bytes, string ContentType, string FileName)> files)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(JsonSerializer.Serialize(recipe), Encoding.UTF8, "application/json"), "recipe" },
        };
        AddFiles(content, files);
        return await client.PostAsync("/api/recipes", content);
    }

    private static Task<HttpResponseMessage> PutRecipeWithMediaAsync(
        HttpClient client,
        Guid id,
        object recipe,
        IReadOnlyDictionary<string, (byte[] Bytes, string ContentType, string FileName)>? files = null)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(JsonSerializer.Serialize(recipe), Encoding.UTF8, "application/json"), "recipe" },
        };
        if (files is not null)
        {
            AddFiles(content, files);
        }

        return client.PutAsync($"/api/recipes/{id}", content);
    }

    private static void AddFiles(
        MultipartFormDataContent content,
        IReadOnlyDictionary<string, (byte[] Bytes, string ContentType, string FileName)> files)
    {
        foreach (var (name, file) in files)
        {
            var fileContent = new ByteArrayContent(file.Bytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
            content.Add(fileContent, name, file.FileName);
        }
    }

    private const string ExifFixtureJpegBase64 =
        "/9j/4AAQSkZJRgABAQEAYABgAAD/4QDCRXhpZgAASUkqAAgAAAADAA8BAgASAAAAMgAAAA4BAgAQAAAARAAAACWIBAABAAAAVAAAAAAAAABQYW50cmlvVGVzdENhbWVyYQBTZWNyZXQgbWV0YWRhdGEABAABAAIAAgAAAE4AAAACAAUAAwAAAIoAAAADAAIAAgAAAEUAAAAEAAUAAwAAAKIAAAAAAAAAOwAAAAEAAAATAAAAAQAAAAAAAAABAAAAEgAAAAEAAAADAAAAAQAAAAAAAAABAAAA/8AAEQgAMABAAwEiAAIRAQMRAf/EAaIAAAEFAQEBAQEBAAAAAAAAAAABAgMEBQYHCAkKCxAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6AQADAQEBAQEBAQEBAAAAAAAAAQIDBAUGBwgJCgsRAAIBAgQEAwQHBQQEAAECdwABAgMRBAUhMQYSQVEHYXETIjKBCBRCkaGxwQkjM1LwFWJy0QoWJDThJfEXGBkaJicoKSo1Njc4OTpDREVGR0hJSlNUVVZXWFlaY2RlZmdoaWpzdHV2d3h5eoKDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uLj5OXm5+jp6vLz9PX29/j5+v/bAIQACAYGBwYFCAcHBwkJCAoMFA0MCwsMGRITDxQdGh8eHRocHCAkLicgIiwjHBwoNyksMDE0NDQfJzk9ODI8LjM0MgEJCQkMCwwYDQ0YMiEcITIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIy/9oADAMBAAIRAxEAPwD5/ooooAKKKKACiiigAooooAKKKKACiiigAooooAKKKKACiiigAooooAKKKKACiiigD//Z";

    private static byte[] CreateImageBytes(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor((byte)(width % 251), (byte)(height % 241), 120));
            using var paint = new SKPaint { Color = new SKColor(40, 90, (byte)((width + height) % 251)) };
            canvas.DrawRect(0, 0, width / 3f, height / 2f, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    private static async Task<byte[]> GetPhotoBytesAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadAsByteArrayAsync();
    }

    private static async Task AssertPhotoNotFoundAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private static async Task AssertProblemWithFieldAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedField)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)expectedStatus, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(expectedField, problem.RootElement.GetProperty("field").GetString());
    }

    private static async Task<int> CountPhotosAsync(TestApi api)
    {
        using var scope = api.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.RecipePhotos.CountAsync();
    }

    private static async Task AssertPhotoIdsAbsentAsync(TestApi api, params Guid?[] photoIds)
    {
        using var scope = api.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ids = photoIds.Where(id => id is not null).Select(id => id!.Value).ToList();
        Assert.Empty(await db.RecipePhotos.Where(photo => ids.Contains(photo.Id)).ToListAsync());
    }

    private static void AssertWebpImage(byte[] bytes, int expectedWidth, int expectedHeight)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(bytes));
        Assert.NotNull(codec);
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        Assert.Equal(expectedWidth, codec.Info.Width);
        Assert.Equal(expectedHeight, codec.Info.Height);

        Assert.Equal("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal("WEBP", Encoding.ASCII.GetString(bytes, 8, 4));
        var offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var fourCc = Encoding.ASCII.GetString(bytes, offset, 4);
            Assert.DoesNotContain(fourCc, new[] { "EXIF", "XMP ", "ICCP" });
            var size = BitConverter.ToInt32(bytes, offset + 4);
            offset += 8 + size + (size % 2);
        }
    }

    private static Task<HttpResponseMessage> PutRecipeAsync(HttpClient client, Guid id, object recipe) =>
        client.PutAsJsonAsync($"/api/recipes/{id}", recipe);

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

    private static async Task<Guid> CreateTagAsync(HttpClient client, string name)
    {
        var create = await client.PostAsJsonAsync("/api/tags", new { name });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var tag = await create.Content.ReadFromJsonAsync<TagDto>();
        Assert.NotNull(tag);
        return tag.Id;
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

    private static void AssertMatches(RecipeDto expected, RecipeDto? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Rating, actual.Rating);
        Assert.Equal(expected.PrepTimeMinutes, actual.PrepTimeMinutes);
        Assert.Equal(expected.CookTimeMinutes, actual.CookTimeMinutes);
        Assert.Equal(expected.Servings, actual.Servings);
        Assert.Equal(expected.Notes, actual.Notes);
        Assert.Equal(expected.CoverPhotoId, actual.CoverPhotoId);
        Assert.Equal(expected.CoverPhotoUrl, actual.CoverPhotoUrl);
        Assert.Equal(expected.CreatedAt, actual.CreatedAt);
        Assert.Equal(expected.UpdatedAt, actual.UpdatedAt);
        Assert.Equal(expected.Tags, actual.Tags);
        Assert.Equal(expected.Ingredients, actual.Ingredients);
        Assert.Equal(expected.Steps, actual.Steps);
    }

    private sealed record IngredientDto(Guid Id, string Name, bool Archived);

    private sealed record TagDto(Guid Id, string Name);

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
