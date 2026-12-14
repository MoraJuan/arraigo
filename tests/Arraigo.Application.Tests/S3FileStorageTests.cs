using Amazon.S3;
using Amazon.S3.Model;

using Arraigo.Infrastructure.Storage;

using FluentAssertions;

namespace Arraigo.Application.Tests;

public class S3FileStorageTests
{
    [Fact]
    public void Requires_bucket_name()
    {
        var act = () => new S3FileStorage(new AmazonS3Client("k", "s", Amazon.RegionEndpoint.USEast1), new S3StorageOptions());
        act.Should().Throw<InvalidOperationException>().WithMessage("*Bucket*");
    }

    [Fact]
    public void Normalizes_keys_and_applies_prefix()
    {
        using var client = new AmazonS3Client("k", "s", Amazon.RegionEndpoint.USEast1);
        var storage = new S3FileStorage(client, new S3StorageOptions { Bucket = "arraigo-docs", Prefix = "/prod/files/" });

        storage.ObjectKey(@"abc\doc.pdf").Should().Be("prod/files/abc/doc.pdf");
        storage.ObjectKey("/abc/doc.pdf").Should().Be("prod/files/abc/doc.pdf");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("../secret.pdf")]
    [InlineData("supplier/../other/doc.pdf")]
    public void Rejects_traversal_and_empty_keys(string key)
    {
        using var client = new AmazonS3Client("k", "s", Amazon.RegionEndpoint.USEast1);
        var storage = new S3FileStorage(client, new S3StorageOptions { Bucket = "arraigo-docs" });

        var act = () => storage.ObjectKey(key);
        act.Should().Throw<InvalidOperationException>();
    }
}
