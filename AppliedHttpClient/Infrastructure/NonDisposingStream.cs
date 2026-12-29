using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace AppliedHttpClient.Infastructure
{
  /// <summary>
  /// Обёртка над потоком, которая не освобождает внутренний поток при Dispose.
  /// Нужна для повторных попыток: StreamContent.Dispose() освобождает поток,
  /// а перематываемый поток должен пережить первую отправку.
  /// </summary>
  internal sealed class NonDisposingStream : Stream
  {
    private readonly Stream inner;

    public NonDisposingStream(Stream inner)
    {
      this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length;

    public override long Position
    {
      get => inner.Position;
      set => inner.Position = value;
    }

    public override void Flush() => inner.Flush();
    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
      inner.ReadAsync(buffer, offset, count, cancellationToken);

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
      inner.WriteAsync(buffer, offset, count, cancellationToken);

    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

    public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) =>
      inner.CopyToAsync(destination, bufferSize, cancellationToken);

    protected override void Dispose(bool disposing)
    {
      // Намеренно НЕ освобождаем inner: поток принадлежит вызывающей стороне.
    }
  }
}