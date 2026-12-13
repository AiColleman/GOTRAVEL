using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using DMGoTravel.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Infrastructure.Integrations;

/// <summary>
/// Adaptador de almacenamiento multimedia sobre Amazon S3 privado (ADR-020).
/// Implementa el puerto IMediaStorage sin exponer el bucket al público.
/// </summary>
public sealed class S3MediaStorage : IMediaStorage
{
    private readonly IAmazonS3 _s3Client;
    private readonly string _bucketName;
    private readonly string _keyPrefix;

    public S3MediaStorage(IAmazonS3 s3Client, IOptions<S3MediaOptions> options)
    {
        ArgumentNullException.ThrowIfNull(s3Client);
        ArgumentNullException.ThrowIfNull(options);

        var cfg = options.Value;
        if (string.IsNullOrWhiteSpace(cfg.BucketName))
        {
            throw new InvalidOperationException(
                "S3Media:BucketName es obligatorio cuando Media:Provider es S3.");
        }

        _s3Client = s3Client;
        _bucketName = cfg.BucketName.Trim();
        _keyPrefix = NormalizePrefix(cfg.KeyPrefix);
    }

    public async Task SaveAsync(
        string objectKey,
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        var fullKey = BuildFullKey(objectKey);
        var effectiveContentType = string.IsNullOrWhiteSpace(contentType)
            ? "application/octet-stream"
            : contentType;

        using var stream = new MemoryStream(content, writable: false);
        var request = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = fullKey,
            InputStream = stream,
            ContentType = effectiveContentType,
            AutoCloseStream = false
        };

        await _s3Client.PutObjectAsync(request, cancellationToken);
    }

    public async Task<StoredMediaObject?> ReadAsync(
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        var fullKey = BuildFullKey(objectKey);

        try
        {
            using var response = await _s3Client.GetObjectAsync(
                new GetObjectRequest
                {
                    BucketName = _bucketName,
                    Key = fullKey
                },
                cancellationToken);

            await using var memory = new MemoryStream();
            await response.ResponseStream.CopyToAsync(memory, cancellationToken);

            var contentType = string.IsNullOrWhiteSpace(response.Headers.ContentType)
                ? InferContentType(objectKey)
                : response.Headers.ContentType;

            return new StoredMediaObject(objectKey, memory.ToArray(), contentType);
        }
        catch (AmazonS3Exception ex) when (
            ex.StatusCode == HttpStatusCode.NotFound ||
            string.Equals(ex.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ex.ErrorCode, "NotFound", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }

    public async Task DeleteAsync(string objectKey, CancellationToken cancellationToken = default)
    {
        var fullKey = BuildFullKey(objectKey);

        await _s3Client.DeleteObjectAsync(
            new DeleteObjectRequest
            {
                BucketName = _bucketName,
                Key = fullKey
            },
            cancellationToken);
    }

    private string BuildFullKey(string objectKey)
    {
        if (string.IsNullOrWhiteSpace(objectKey))
        {
            throw new InvalidOperationException("Clave de objeto multimedia inválida.");
        }

        var normalized = objectKey.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.Contains("..", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Clave de objeto multimedia inválida.");
        }

        return string.IsNullOrEmpty(_keyPrefix)
            ? normalized
            : $"{_keyPrefix}{normalized}";
    }

    private static string NormalizePrefix(string? prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix))
        {
            return string.Empty;
        }

        var trimmed = prefix.Replace('\\', '/').Trim('/');
        return string.IsNullOrEmpty(trimmed) ? string.Empty : $"{trimmed}/";
    }

    private static string InferContentType(string key) =>
        Path.GetExtension(key).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
}
