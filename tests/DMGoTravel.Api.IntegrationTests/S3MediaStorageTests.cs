using System.Collections.Concurrent;
using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using DMGoTravel.Infrastructure.Integrations;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace DMGoTravel.Api.IntegrationTests;

public sealed class S3MediaStorageTests
{
    [Fact(DisplayName = "BT-15-S01: S3MediaStorage guarda, lee con ContentType y elimina con prefijo configurado")]
    public async Task Save_Read_And_Delete_Roundtrip_Uses_Prefix_And_ContentType()
    {
        var fakeS3 = new InMemoryAmazonS3Client();
        var options = Options.Create(new S3MediaOptions
        {
            BucketName = "dmgotravel-test-media",
            Region = "sa-east-1",
            KeyPrefix = "media/"
        });
        var storage = new S3MediaStorage(fakeS3, options);
        var payload = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        await storage.SaveAsync("hotels/lima-suite.png", payload, "image/png", CancellationToken.None);

        fakeS3.Contains("dmgotravel-test-media", "media/hotels/lima-suite.png").Should().BeTrue();

        var loaded = await storage.ReadAsync("hotels/lima-suite.png", CancellationToken.None);
        loaded.Should().NotBeNull();
        loaded!.ObjectKey.Should().Be("hotels/lima-suite.png");
        loaded.ContentType.Should().Be("image/png");
        loaded.Content.Should().Equal(payload);

        await storage.DeleteAsync("hotels/lima-suite.png", CancellationToken.None);
        var afterDelete = await storage.ReadAsync("hotels/lima-suite.png", CancellationToken.None);
        afterDelete.Should().BeNull();
    }

    [Fact(DisplayName = "BT-15-S02: ReadAsync devuelve null cuando el objeto no existe en S3")]
    public async Task ReadAsync_Returns_Null_On_Missing_Object()
    {
        var fakeS3 = new InMemoryAmazonS3Client();
        var storage = new S3MediaStorage(fakeS3, Options.Create(new S3MediaOptions
        {
            BucketName = "dmgotravel-test-media",
            KeyPrefix = "media/"
        }));

        var result = await storage.ReadAsync("hotels/does-not-exist.jpg", CancellationToken.None);

        result.Should().BeNull();
    }

    [Fact(DisplayName = "BT-15-S03: DeleteAsync es idempotente cuando el objeto no existe")]
    public async Task DeleteAsync_Is_Idempotent_On_Missing_Object()
    {
        var fakeS3 = new InMemoryAmazonS3Client();
        var storage = new S3MediaStorage(fakeS3, Options.Create(new S3MediaOptions
        {
            BucketName = "dmgotravel-test-media",
            KeyPrefix = "media/"
        }));

        var act = () => storage.DeleteAsync("hotels/missing.webp", CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    [Theory(DisplayName = "BT-15-S04: Claves inválidas con path traversal o prefijo absoluto son rechazadas")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/absolute/path.png")]
    [InlineData("../escape.png")]
    [InlineData("hotels/../../secret.txt")]
    public async Task Invalid_Object_Keys_Throw_InvalidOperationException(string invalidKey)
    {
        var fakeS3 = new InMemoryAmazonS3Client();
        var storage = new S3MediaStorage(fakeS3, Options.Create(new S3MediaOptions
        {
            BucketName = "dmgotravel-test-media",
            KeyPrefix = "media/"
        }));

        var saveAct = () => storage.SaveAsync(invalidKey, new byte[] { 1, 2, 3 }, "image/png", CancellationToken.None);
        var readAct = () => storage.ReadAsync(invalidKey, CancellationToken.None);
        var deleteAct = () => storage.DeleteAsync(invalidKey, CancellationToken.None);

        await saveAct.Should().ThrowAsync<InvalidOperationException>();
        await readAct.Should().ThrowAsync<InvalidOperationException>();
        await deleteAct.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "BT-15-S05: Constructor rechaza BucketName vacío")]
    public void Constructor_Throws_When_BucketName_Is_Missing()
    {
        var fakeS3 = new InMemoryAmazonS3Client();

        var act = () => new S3MediaStorage(fakeS3, Options.Create(new S3MediaOptions
        {
            BucketName = "  "
        }));

        act.Should().Throw<InvalidOperationException>();
    }

    private sealed class InMemoryAmazonS3Client : AmazonS3Client
    {
        private readonly ConcurrentDictionary<string, (byte[] Bytes, string ContentType)> _objects = new();

        public InMemoryAmazonS3Client()
            : base(new AnonymousAWSCredentials(), RegionEndpoint.SAEast1)
        {
        }

        public bool Contains(string bucket, string key) => _objects.ContainsKey($"{bucket}/{key}");

        public override async Task<PutObjectResponse> PutObjectAsync(
            PutObjectRequest request,
            CancellationToken cancellationToken = default)
        {
            using var ms = new MemoryStream();
            await request.InputStream.CopyToAsync(ms, cancellationToken);
            _objects[$"{request.BucketName}/{request.Key}"] = (ms.ToArray(), request.ContentType);

            return new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK };
        }

        public override Task<GetObjectResponse> GetObjectAsync(
            GetObjectRequest request,
            CancellationToken cancellationToken = default)
        {
            if (!_objects.TryGetValue($"{request.BucketName}/{request.Key}", out var stored))
            {
                throw new AmazonS3Exception("The specified key does not exist.")
                {
                    ErrorCode = "NoSuchKey",
                    StatusCode = HttpStatusCode.NotFound
                };
            }

            var response = new GetObjectResponse
            {
                BucketName = request.BucketName,
                Key = request.Key,
                HttpStatusCode = HttpStatusCode.OK,
                ResponseStream = new MemoryStream(stored.Bytes, writable: false)
            };
            response.Headers.ContentType = stored.ContentType;
            return Task.FromResult(response);
        }

        public override Task<DeleteObjectResponse> DeleteObjectAsync(
            DeleteObjectRequest request,
            CancellationToken cancellationToken = default)
        {
            _objects.TryRemove($"{request.BucketName}/{request.Key}", out _);
            return Task.FromResult(new DeleteObjectResponse { HttpStatusCode = HttpStatusCode.NoContent });
        }
    }
}
