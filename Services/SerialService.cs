using System.IO.Ports;
using System.Text;
using BC_RPS.Models;

namespace BC_RPS.Services;

public sealed class SerialService : IDisposable
{
    private readonly object _writeLock = new();
    private readonly object _bufferLock = new();
    private readonly StringBuilder _rxBuffer = new();
    private SerialPort? _serialPort;

    public event EventHandler<SerialPacket>? PacketReceived;
    public event EventHandler<string>? SerialErrorOccurred;

    public bool IsConnected => _serialPort is { IsOpen: true };
    public string? CurrentPortName => _serialPort?.PortName;
    public int CurrentBaudRate => _serialPort?.BaudRate ?? 115200;

    public static string[] GetAvailablePorts()
    {
        return SerialPort.GetPortNames()
            .OrderBy(p => p.Length)
            .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public void Connect(string portName, int baudRate = 115200)
    {
        Disconnect();

        var port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
        {
            Encoding = Encoding.UTF8,
            NewLine = "\n",
            ReadTimeout = 1000,
            WriteTimeout = 1000,
            DtrEnable = true,
            RtsEnable = true
        };

        port.DataReceived += OnDataReceived;
        port.ErrorReceived += OnErrorReceived;

        try
        {
            port.Open();
            _serialPort = port;
        }
        catch
        {
            port.DataReceived -= OnDataReceived;
            port.ErrorReceived -= OnErrorReceived;
            port.Dispose();
            throw;
        }
    }

    public void Disconnect()
    {
        var port = _serialPort;
        _serialPort = null;

        lock (_bufferLock)
        {
            _rxBuffer.Clear();
        }

        if (port is null)
        {
            return;
        }

        port.DataReceived -= OnDataReceived;
        port.ErrorReceived -= OnErrorReceived;

        try
        {
            if (port.IsOpen)
            {
                port.DiscardInBuffer();
                port.DiscardOutBuffer();
                port.Close();
            }
        }
        catch
        {
            // Ignore port teardown errors when hardware is already unplugged
        }
        finally
        {
            port.Dispose();
        }
    }

    public SerialPacket SendCommand(string commandLine)
    {
        var port = _serialPort;
        if (port is null || !port.IsOpen)
        {
            throw new InvalidOperationException("Serial port is not connected.");
        }

        var normalized = commandLine.Trim();
        lock (_writeLock)
        {
            port.WriteLine(normalized);
        }

        return SerialPacket.CreateOutgoingCommand(normalized);
    }

    private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        if (sender is not SerialPort port || !port.IsOpen)
        {
            return;
        }

        List<string> completedLines = [];

        try
        {
            var chunk = port.ReadExisting();
            if (string.IsNullOrEmpty(chunk))
            {
                return;
            }

            lock (_bufferLock)
            {
                _rxBuffer.Append(chunk);
                var text = _rxBuffer.ToString();
                var startIndex = 0;

                while (true)
                {
                    var newlineIndex = text.IndexOf('\n', startIndex);
                    if (newlineIndex < 0)
                    {
                        break;
                    }

                    var line = text[startIndex..newlineIndex].Trim('\r', ' ', '\t');
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        completedLines.Add(line);
                    }

                    startIndex = newlineIndex + 1;
                }

                if (startIndex > 0)
                {
                    _rxBuffer.Remove(0, startIndex);
                }

                // Prevent unbounded buffer growth if peer sends data without newlines
                if (_rxBuffer.Length > 4096)
                {
                    var fallbackLine = _rxBuffer.ToString().Trim();
                    _rxBuffer.Clear();
                    if (!string.IsNullOrWhiteSpace(fallbackLine))
                    {
                        completedLines.Add(fallbackLine);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            SerialErrorOccurred?.Invoke(this, $"Serial read error: {ex.Message}");
            return;
        }

        foreach (var line in completedLines)
        {
            var packet = SerialPacket.ParseIncoming(line);
            PacketReceived?.Invoke(this, packet);
        }
    }

    private void OnErrorReceived(object sender, SerialErrorReceivedEventArgs e)
    {
        SerialErrorOccurred?.Invoke(this, $"Serial hardware error: {e.EventType}");
    }

    public void Dispose()
    {
        Disconnect();
    }
}
