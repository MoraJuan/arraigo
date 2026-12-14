using Amazon.S3;
using Amazon.S3.Model;

using Arraigo.Application;

namespace Arraigo.Infrastructure.Storage;

public sealed class S3StorageOptions
{
    public string Bucket { get; set; } = "";
    public string Region { get; set; } = "us-east-1";
    public string? ServiceUrl { get; set; }
    public string? AccessKey { get; set; }
    public string? SecretKey { get; set; }
    public bool ForcePathStyle { get; set; } = true;
    public string? Prefix { get; set; }
}

/// <summary>
/// S3-compatible object storage (AWS S3, Cloudflare R2, MinIO).
/// Selected via <c>Storage:Provider=S3</c> (ADR-002).
/// </summary>
public sealed class S3FileStorage : IFileStorage
{
    private readonly IAmazonS3 _s3;
    private readonly string _bucket;
    private readonly string _prefix;

    public S3FileStorage(IAmazonS3 s3, S3StorageOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Bucket))
        {
            throw new InvalidOperationException("Falta Storage:S3:Bucket para usar almacenamiento S3.");
        }

        _s3 = s3;
        _bucket = options.Bucket.Trim();
        _prefix = string.IsNullOrWhiteSpace(options.Prefix) ? "" : options.Prefix.Trim().Trim('/') + "/";
    }

    public async Task SaveAsync(string key, Stream content, CancellationToken ct)
    {
        var request = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = ObjectKey(key),
            InputStream = content,
            AutoCloseStream = false,
            DisablePayloadSigning = true,
        };
        await _s3.PutObjectAsync(request, ct);
    }

    public async Task<Stream> OpenReadAsync(string key, CancellationToken ct)
    {
        var response = await _s3.GetObjectAsync(new GetObjectRequest
        {
            BucketName = _bucket,
            Key = ObjectKey(key),
        }, ct);

        return new S3ResponseStream(response);
    }

    public Task DeleteAsync(string key, CancellationToken ct) =>
        _s3.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = _bucket,
            Key = ObjectKey(key),
        }, ct);

    public string ObjectKey(string key)
    {
        var normalized = key.Replace('\\', '/').TrimStart('/');
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Split('/').Any(s => s is "." or ".."))
        {
            throw new InvalidOperationException("Clave de archivo inválida.");
        }

        return _prefix + normalized;
    }

    private sealed class S3ResponseStream(GetObjectResponse response) : Stream
    {
        private readonly Stream _inner = response.ResponseStream;

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => _inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => _inner.Length;
        public override long Position { get => _inner.Position; set => _inner.Position = value; }
        public override void Flush() => _inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _inner.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
        public override void SetLength(long value) => _inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
                response.Dispose();
            }

            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await _inner.DisposeAsync();
            response.Dispose();
            await base.DisposeAsync();
        }
    }
}
