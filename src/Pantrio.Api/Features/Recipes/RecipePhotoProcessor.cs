using Microsoft.AspNetCore.Http.HttpResults;
using SkiaSharp;

namespace Pantrio.Api.Features.Recipes;

internal static class RecipePhotoProcessor
{
    public const long MaxUploadBytes = 10L * 1024 * 1024;
    private const int MaxDimension = 1600;
    private const int WebpQuality = 80;

    private static readonly Dictionary<string, SKEncodedImageFormat> SupportedContentTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = SKEncodedImageFormat.Jpeg,
            ["image/png"] = SKEncodedImageFormat.Png,
            ["image/webp"] = SKEncodedImageFormat.Webp,
        };

    public static async Task<RecipePhotoProcessResult> ProcessAsync(
        string fieldName,
        IFormFile file,
        Guid photoId,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        if (file.Length > MaxUploadBytes)
        {
            return RecipePhotoProcessResult.Failed(
                fieldName,
                StatusCodes.Status413PayloadTooLarge,
                "Photo exceeds the 10 MB upload limit.");
        }

        var declaredContentType = file.ContentType?.Split(';')[0].Trim().ToLowerInvariant() ?? string.Empty;
        if (!SupportedContentTypes.TryGetValue(declaredContentType, out var declaredFormat) || file.Length == 0)
        {
            return Unsupported(fieldName);
        }

        try
        {
            using var buffer = new MemoryStream();
            await using (var fileStream = file.OpenReadStream())
            {
                await fileStream.CopyToAsync(buffer, cancellationToken);
            }

            buffer.Position = 0;
            using var codec = SKCodec.Create(buffer);
            if (codec is null || codec.EncodedFormat != declaredFormat)
            {
                return Unsupported(fieldName);
            }

            var origin = codec.EncodedOrigin;
            using var decoded = SKBitmap.Decode(codec);
            if (decoded is null)
            {
                return Unsupported(fieldName);
            }

            using var oriented = ApplyOrientation(decoded, origin);
            SKBitmap? resized = null;
            try
            {
                var output = oriented;
                if (Math.Max(oriented.Width, oriented.Height) > MaxDimension)
                {
                    resized = ResizeToFit(oriented);
                    if (resized is null)
                    {
                        return Unsupported(fieldName);
                    }

                    output = resized;
                }

                using var image = SKImage.FromBitmap(output);
                using var data = image.Encode(SKEncodedImageFormat.Webp, WebpQuality);
                if (data is null)
                {
                    return Unsupported(fieldName);
                }

                var bytes = data.ToArray();
                return RecipePhotoProcessResult.Success(new RecipePhoto
                {
                    Id = photoId,
                    ContentType = "image/webp",
                    Width = output.Width,
                    Height = output.Height,
                    SizeBytes = bytes.Length,
                    Data = bytes,
                    CreatedAt = createdAt,
                });
            }
            finally
            {
                resized?.Dispose();
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            return Unsupported(fieldName);
        }
    }

    private static RecipePhotoProcessResult Unsupported(string fieldName) =>
        RecipePhotoProcessResult.Failed(
            fieldName,
            StatusCodes.Status415UnsupportedMediaType,
            "Photo must be a JPEG, PNG, or WebP image.");

    private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        var swapDimensions = origin is SKEncodedOrigin.LeftTop
            or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom
            or SKEncodedOrigin.LeftBottom;
        var width = swapDimensions ? source.Height : source.Width;
        var height = swapDimensions ? source.Width : source.Height;
        var result = new SKBitmap(new SKImageInfo(width, height, source.ColorType, source.AlphaType));
        using var canvas = new SKCanvas(result);

        switch (origin)
        {
            case SKEncodedOrigin.TopLeft:
                break;
            case SKEncodedOrigin.TopRight:
                canvas.Translate(source.Width, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.Translate(source.Width, source.Height);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, source.Height);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.SetMatrix(new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1));
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(source.Height, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.SetMatrix(new SKMatrix(0, -1, source.Height, -1, 0, source.Width, 0, 0, 1));
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, source.Width);
                canvas.RotateDegrees(270);
                break;
            default:
                break;
        }

        canvas.DrawBitmap(source, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), null);
        return result;
    }

    private static SKBitmap? ResizeToFit(SKBitmap source)
    {
        var scale = MaxDimension / (double)Math.Max(source.Width, source.Height);
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        if (source.Width >= source.Height)
        {
            width = MaxDimension;
        }
        else
        {
            height = MaxDimension;
        }

        var info = new SKImageInfo(width, height, source.ColorType, source.AlphaType);
        return source.Resize(info, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
    }
}

internal sealed record RecipePhotoProcessResult(
    RecipePhoto? Photo,
    string? FieldName,
    int? ErrorStatusCode,
    string? ErrorDetail)
{
    public bool Succeeded => Photo is not null;

    public static RecipePhotoProcessResult Success(RecipePhoto photo) => new(photo, null, null, null);

    public static RecipePhotoProcessResult Failed(string fieldName, int statusCode, string detail) =>
        new(null, fieldName, statusCode, detail);

    public ProblemHttpResult ToProblem() => TypedResults.Problem(
        statusCode: ErrorStatusCode,
        title: ErrorStatusCode == StatusCodes.Status413PayloadTooLarge
            ? "Payload Too Large"
            : "Unsupported Media Type",
        detail: ErrorDetail,
        extensions: new Dictionary<string, object?> { ["field"] = FieldName });
}
