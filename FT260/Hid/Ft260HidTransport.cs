using HidSharp;

namespace FT260;

internal sealed class Ft260HidTransport : IDisposable
{
    private readonly HidDevice _device;
    private readonly string _openFailedMessage;
    private readonly string _notOpenMessage;
    private HidStream? _stream;
    private int _timeoutMs = 1000;

    public Ft260HidTransport(HidDevice device, string openFailedMessage, string notOpenMessage)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _openFailedMessage = openFailedMessage;
        _notOpenMessage = notOpenMessage;
    }

    public object Sync { get; } = new();

    public bool IsOpen
    {
        get
        {
            lock (Sync)
                return _stream != null;
        }
    }

    public int TimeoutMs
    {
        get
        {
            lock (Sync)
                return _timeoutMs;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);

            lock (Sync)
            {
                _timeoutMs = value;
                if (_stream != null)
                {
                    _stream.ReadTimeout = value;
                    _stream.WriteTimeout = value;
                }
            }
        }
    }

    public HidStream Stream
    {
        get
        {
            EnsureOpen();
            return _stream!;
        }
    }

    public void Open()
    {
        lock (Sync)
        {
            if (_stream != null)
                return;

            var configuration = new OpenConfiguration();
            configuration.SetOption(OpenOption.Exclusive, true);

            if (!_device.TryOpen(configuration, out _stream))
                throw new InvalidOperationException(_openFailedMessage);

            _stream.ReadTimeout = _timeoutMs;
            _stream.WriteTimeout = _timeoutMs;
        }
    }

    public void Close()
    {
        lock (Sync)
        {
            _stream?.Dispose();
            _stream = null;
        }
    }

    public void EnsureOpen()
    {
        if (_stream == null)
            throw new InvalidOperationException(_notOpenMessage);
    }

    public void SetFeature(ReadOnlySpan<byte> report)
    {
        EnsureOpen();

        int length = _device.GetMaxFeatureReportLength();
        if (report.Length > length)
            throw new ArgumentOutOfRangeException(nameof(report));

        byte[] buffer = new byte[length];
        report.CopyTo(buffer);
        _stream!.SetFeature(buffer);
    }

    public void GetFeature(byte[] report)
    {
        ArgumentNullException.ThrowIfNull(report);
        EnsureOpen();

        int length = _device.GetMaxFeatureReportLength();
        if (report.Length > length)
            throw new ArgumentOutOfRangeException(nameof(report));

        byte[] buffer = new byte[length];
        report.CopyTo(buffer, 0);
        _stream!.GetFeature(buffer);
        buffer.AsSpan(0, report.Length).CopyTo(report);
    }

    public void Dispose() => Close();
}
