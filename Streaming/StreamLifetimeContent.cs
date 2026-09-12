using System.Net;
namespace DataPdAI.Gateway.Streaming;

/// <summary>Keeps routing capacity reserved until the response is disposed,
/// including disconnect and failure paths. Never buffers the SSE body.</summary>
public sealed class StreamLifetimeContent : HttpContent
{
    private readonly HttpContent _inner;
    private Action? _release;
    public StreamLifetimeContent(HttpContent inner, Action release)
    {
        _inner = inner; _release = release;
        foreach (var header in inner.Headers) Headers.TryAddWithoutValidation(header.Key, header.Value);
    }
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => _inner.CopyToAsync(stream);
    protected override Task<Stream> CreateContentReadStreamAsync() => _inner.ReadAsStreamAsync();
    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) => _inner.ReadAsStreamAsync(cancellationToken);
    protected override bool TryComputeLength(out long length)
    { length = _inner.Headers.ContentLength ?? 0; return _inner.Headers.ContentLength.HasValue; }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try { _inner.Dispose(); }
            finally { Interlocked.Exchange(ref _release, null)?.Invoke(); }
        }
        base.Dispose(disposing);
    }
}
