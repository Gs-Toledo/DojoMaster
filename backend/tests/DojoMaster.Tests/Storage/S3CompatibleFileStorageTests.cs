using System.Net;
using System.Text;
using DojoMaster.Infrastructure.Storage;
using Microsoft.Extensions.Options;
using Xunit;

namespace DojoMaster.Tests.Storage;

public sealed class S3CompatibleFileStorageTests
{
    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, byte[]> _store = new();
        public List<HttpRequestMessage> Requests { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var key = request.RequestUri!.AbsolutePath;

            if (request.Method == HttpMethod.Put)
            {
                var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
                _store[key] = bytes;
                return new HttpResponseMessage(HttpStatusCode.OK);
            }

            if (request.Method == HttpMethod.Get)
            {
                if (_store.TryGetValue(key, out var bytes))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(bytes)
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            if (request.Method == HttpMethod.Delete)
            {
                _store.Remove(key);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
        }
    }

    private static S3CompatibleFileStorage CreateStorage(RecordingHandler handler)
    {
        var opts = Options.Create(new S3StorageOptions
        {
            Endpoint = "https://acc123.r2.cloudflarestorage.com",
            BucketName = "dojomaster-prod",
            Region = "auto",
            AccessKeyId = "TESTKEY123",
            SecretAccessKey = "TESTSECRET456",
            ForcePathStyle = true,
            DefaultPresignedTtlSeconds = 900
        });

        return new S3CompatibleFileStorage(new HttpClient(handler), opts);
    }

    [Fact]
    public async Task SaveReadDelete_RoundTrip_SignsWithSigV4AndHandles404()
    {
        var handler = new RecordingHandler();
        var storage = CreateStorage(handler);

        var base64 = "data:image/png;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes("fake-png-bytes"));
        var key = await storage.SaveBase64Async("medical/certificates", "cert", base64, "image/png");

        Assert.StartsWith("medical/certificates/cert-", key);
        Assert.EndsWith(".png", key);

        var putReq = handler.Requests[0];
        Assert.True(putReq.Headers.Contains("Authorization"));
        Assert.Contains("AWS4-HMAC-SHA256", putReq.Headers.GetValues("Authorization").First());
        Assert.True(putReq.Headers.Contains("x-amz-date"));

        var loaded = await storage.ReadBytesAsync(key);
        Assert.NotNull(loaded);
        Assert.Equal("fake-png-bytes", Encoding.UTF8.GetString(loaded!));

        await storage.DeleteAsync(key);
        var afterDelete = await storage.ReadBytesAsync(key);
        Assert.Null(afterDelete);
    }

    [Fact]
    public void GetPresignedUrl_ContainsSigV4ParametersAndClampsMaxTtlAndBlocksPathTraversal()
    {
        var handler = new RecordingHandler();
        var storage = CreateStorage(handler);

        var url = storage.GetPresignedUrl("certificates/doc.pdf", TimeSpan.FromDays(30));
        Assert.Contains("X-Amz-Algorithm=AWS4-HMAC-SHA256", url);
        Assert.Contains("X-Amz-Expires=604800", url); // Clamped to 7 days
        Assert.Contains("X-Amz-Signature=", url);

        Assert.Throws<InvalidOperationException>(() =>
            storage.GetPresignedUrl("../secrets/env.txt"));
    }
}
