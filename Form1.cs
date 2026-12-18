using BC_RPS.Models;
using BC_RPS.Services;

namespace BC_RPS;

public partial class Form1 : Form
{
    private const int MaxVisibleLogItems = 500;

    private static readonly int[] SupportedBaudRates = [9600, 19200, 38400, 57600, 115200, 230400];

    private AppSettings _settings;
    private DatabaseService _databaseService;
    private readonly SerialService _serialService;
    private readonly List<LogEntryView> _logHistory = [];

    private bool _dbConnected;
    private int _scanCount;
    private int _txLoggedCount;
    private int _rxLoggedCount;

    public Form1()
    {
        InitializeComponent();

        _settings = AppSettings.Load();
        _databaseService = new DatabaseService(_settings.Database);
        _serialService = new SerialService();

        InitializeControlsAndEvents();
    }

    private void InitializeControlsAndEvents()
    {
        // Populate Baud Rates (default 115200)
        cmbBaudRate.Items.Clear();
        foreach (var baud in SupportedBaudRates)
        {
            cmbBaudRate.Items.Add(baud);
        }

        var defaultBaud = _settings.Serial.DefaultBaudRate > 0 ? _settings.Serial.DefaultBaudRate : 115200;
        if (!cmbBaudRate.Items.Contains(defaultBaud))
        {
            cmbBaudRate.Items.Add(defaultBaud);
        }
        cmbBaudRate.SelectedItem = defaultBaud;

        // Populate Log Filter matching bc_rps_db enums
        cmbLogFilter.Items.AddRange(["All", "SCAN", "LOG", "ERR", "CMD", "TX", "RX", "SYS"]);
        cmbLogFilter.SelectedIndex = 0;

        lblDbEndpoint.Text = _databaseService.EndpointSummary;
        UpdateMachineStateUi("DISCONNECTED");
        RefreshComPorts();

        // Wire UI events (states strictly match bc_rps_db: RUNNING / IDLE / E-STOP / DISCONNECTED)
        btnRefreshPorts.Click += (_, _) => RefreshComPorts();
        btnConnect.Click += async (_, _) => await ToggleSerialConnectionAsync();
        btnStart.Click += async (_, _) => await SendMachineCommandAsync("CMD:START", "RUNNING");
        btnStop.Click += async (_, _) => await SendMachineCommandAsync("CMD:STOP", "IDLE");
        btnEStop.Click += async (_, _) => await SendMachineCommandAsync("CMD:ESTOP", "E-STOP");
        btnTestDb.Click += async (_, _) => await ConnectDatabaseAsync(reloadConfig: true);
        btnDismissError.Click += async (_, _) => await DismissAndAcknowledgeErrorAsync();
        btnClearLog.Click += (_, _) => ClearLogs();
        cmbLogFilter.SelectedIndexChanged += (_, _) => RebuildLogListView();
        lvLogs.Resize += (_, _) => AdjustMessageColumnWidth();

        clockTimer.Tick += (_, _) => lblClock.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        clockTimer.Start();

        // Wire Serial background events -> marshal via BeginInvoke so UI never freezes
        _serialService.PacketReceived += OnSerialPacketReceived;
        _serialService.SerialErrorOccurred += OnSerialErrorOccurred;

        Shown += async (_, _) =>
        {
            AdjustMessageColumnWidth();
            await ConnectDatabaseAsync(reloadConfig: false);
        };
    }

    private int SelectedBaudRate => cmbBaudRate.SelectedItem is int b ? b : 115200;

    private void RefreshComPorts()
    {
        var previous = cmbComPort.SelectedItem as string;
        var ports = SerialService.GetAvailablePorts();

        cmbComPort.Items.Clear();
        if (ports.Length == 0)
        {
            cmbComPort.Items.Add("No COM Port");
            cmbComPort.SelectedIndex = 0;
            btnConnect.Enabled = _serialService.IsConnected;
            return;
        }

        cmbComPort.Items.AddRange(ports);
        if (previous is not null && ports.Contains(previous))
        {
            cmbComPort.SelectedItem = previous;
        }
        else
        {
            cmbComPort.SelectedIndex = 0;
        }

        btnConnect.Enabled = true;
    }

    private async Task ToggleSerialConnectionAsync()
    {
        if (_serialService.IsConnected)
        {
            var prevPort = _serialService.CurrentPortName;
            var prevBaud = _serialService.CurrentBaudRate;
            _serialService.Disconnect();
            UpdateSerialConnectionUi(connected: false);
            UpdateMachineStateUi("DISCONNECTED");

            var sysPacket = SerialPacket.CreateSystemEvent(
                EventType.LOG,
                LogSeverity.WARNING,
                $"Disconnected from {prevPort ?? "serial port"}",
                $"DISCONNECT:{prevPort}");
            var entry = AddPacketToMonitor(sysPacket, _dbConnected ? "Saving..." : "-");

            if (_dbConnected)
            {
                await PersistPacketAndStatusAsync(
                    sysPacket,
                    entry,
                    updateState: "DISCONNECTED",
                    comPort: null,
                    baudRate: prevBaud);
            }
            return;
        }

        var selectedPort = cmbComPort.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(selectedPort) || selectedPort == "No COM Port")
        {
            ShowErrorBanner("No COM port detected. Connect hardware and click Refresh.");
            return;
        }

        var baudRate = SelectedBaudRate;

        try
        {
            _serialService.Connect(selectedPort, baudRate);
            UpdateSerialConnectionUi(connected: true, selectedPort, baudRate);
            UpdateMachineStateUi("IDLE");
            pnlErrorBanner.Visible = false;

            var sysPacket = SerialPacket.CreateSystemEvent(
                EventType.LOG,
                LogSeverity.INFO,
                $"Connected to {selectedPort} @ {baudRate} bps",
                $"CONNECT:{selectedPort}@{baudRate}");
            var entry = AddPacketToMonitor(sysPacket, _dbConnected ? "Saving..." : "-");

            if (_dbConnected)
            {
                await PersistPacketAndStatusAsync(
                    sysPacket,
                    entry,
                    updateState: "IDLE",
                    comPort: selectedPort,
                    baudRate: baudRate);
            }
        }
        catch (Exception ex)
        {
            UpdateSerialConnectionUi(connected: false);
            UpdateMachineStateUi("DISCONNECTED");
            ShowErrorBanner($"Failed to open {selectedPort}: {ex.Message}");
        }
    }

    private void UpdateSerialConnectionUi(bool connected, string? portName = null, int baudRate = 115200)
    {
        cmbComPort.Enabled = !connected;
        cmbBaudRate.Enabled = !connected;
        btnRefreshPorts.Enabled = !connected;

        if (connected)
        {
            btnConnect.Text = "Disconnect Serial";
            btnConnect.NormalColor = ColorTranslator.FromHtml("#FDA6A4");
            btnConnect.HoverColor = ColorTranslator.FromHtml("#FC8E8B");
            btnConnect.PressedColor = ColorTranslator.FromHtml("#F87571");
            btnConnect.ForeColor = ColorTranslator.FromHtml("#7F1D1D");

            pnlSerialBadge.BackColor = ColorTranslator.FromHtml("#DDF9EB");
            pnlSerialBadge.BorderColor = ColorTranslator.FromHtml("#A8EFCD");
            lblSerialBadge.ForeColor = ColorTranslator.FromHtml("#0F5132");
            lblSerialBadge.Text = $"● {portName} ({baudRate})";
        }
        else
        {
            btnConnect.Text = "Connect Serial";
            btnConnect.NormalColor = ColorTranslator.FromHtml("#C7DDFC");
            btnConnect.HoverColor = ColorTranslator.FromHtml("#B1D0FA");
            btnConnect.PressedColor = ColorTranslator.FromHtml("#9BC2F8");
            btnConnect.ForeColor = ColorTranslator.FromHtml("#1E3A5F");

            pnlSerialBadge.BackColor = ColorTranslator.FromHtml("#F1F3F9");
            pnlSerialBadge.BorderColor = ColorTranslator.FromHtml("#E4E7F0");
            lblSerialBadge.ForeColor = ColorTranslator.FromHtml("#64748B");
            lblSerialBadge.Text = "● Serial: Disconnected";
        }
    }

    private async Task ConnectDatabaseAsync(bool reloadConfig)
    {
        btnTestDb.Enabled = false;
        lblDbBadge.Text = "● MySQL: Connecting...";

        try
        {
            if (reloadConfig)
            {
                _settings = AppSettings.Load();
                _databaseService = new DatabaseService(_settings.Database);
                lblDbEndpoint.Text = _databaseService.EndpointSummary;
            }

            var (success, message) = await _databaseService.InitializeAsync(SelectedBaudRate);
            _dbConnected = success;
            UpdateDbBadgeUi(success);

            if (success)
            {
                AppendLocalSystemLog($"MySQL ready: {message}");
            }
            else
            {
                AppendLocalSystemLog($"MySQL offline: {message}", isError: true);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                btnTestDb.Enabled = true;
            }
        }
    }

    private void UpdateDbBadgeUi(bool connected)
    {
        if (connected)
        {
            pnlDbBadge.BackColor = ColorTranslator.FromHtml("#DDF9EB");
            pnlDbBadge.BorderColor = ColorTranslator.FromHtml("#A8EFCD");
            lblDbBadge.ForeColor = ColorTranslator.FromHtml("#0F5132");
            lblDbBadge.Text = "● MySQL: Connected";
        }
        else
        {
            pnlDbBadge.BackColor = ColorTranslator.FromHtml("#FFF0F0");
            pnlDbBadge.BorderColor = ColorTranslator.FromHtml("#FDA6A4");
            lblDbBadge.ForeColor = ColorTranslator.FromHtml("#7F1D1D");
            lblDbBadge.Text = "● MySQL: Offline";
        }
    }

    private async Task SendMachineCommandAsync(string commandLine, string targetState)
    {
        if (!_serialService.IsConnected)
        {
            ShowErrorBanner($"Cannot send {commandLine}: Serial port is not connected.");
            return;
        }

        SerialPacket txPacket;
        try
        {
            txPacket = _serialService.SendCommand(commandLine);
        }
        catch (Exception ex)
        {
            ShowErrorBanner($"Failed to transmit {commandLine}: {ex.Message}");
            return;
        }

        UpdateMachineStateUi(targetState);
        var entry = AddPacketToMonitor(txPacket, "Saving...");

        // Persist TX log to machine_logs and update machine_status asynchronously
        await PersistPacketAndStatusAsync(
            txPacket,
            entry,
            updateState: targetState,
            comPort: _serialService.CurrentPortName,
            baudRate: _serialService.CurrentBaudRate,
            command: commandLine);
    }

    private async Task DismissAndAcknowledgeErrorAsync()
    {
        pnlErrorBanner.Visible = false;

        if (!_dbConnected)
        {
            return;
        }

        try
        {
            await _databaseService.AcknowledgeUnackedErrorsAsync();
        }
        catch
        {
            // Non-fatal if DB became unreachable while dismissing alert
        }
    }

    private void OnSerialPacketReceived(object? sender, SerialPacket packet)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            // Non-blocking marshaling from SerialPort thread to WinForms UI thread
            BeginInvoke(new Action(() => HandleIncomingPacketOnUi(packet)));
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void OnSerialErrorOccurred(object? sender, string errorMessage)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        try
        {
            BeginInvoke(new Action(() =>
            {
                ShowErrorBanner(errorMessage);
                var sysErr = SerialPacket.CreateSystemEvent(EventType.ERR, LogSeverity.CRITICAL, errorMessage);
                var entry = AddPacketToMonitor(sysErr, _dbConnected ? "Saving..." : "-");
                if (_dbConnected)
                {
                    _ = PersistPacketAndStatusAsync(sysErr, entry);
                }
            }));
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void HandleIncomingPacketOnUi(SerialPacket packet)
    {
        string? scannedBarcode = null;

        switch (packet.EventType)
        {
            case EventType.SCAN:
                _scanCount++;
                scannedBarcode = packet.Payload;
                lblLastScanValue.Text = string.IsNullOrWhiteSpace(scannedBarcode) ? "(empty)" : scannedBarcode;
                lblScanMeta.Text = $"Total Scans: {_scanCount}   |   Last: {packet.Timestamp:HH:mm:ss.fff}";
                lblScanRouting.Text = "Sorting: Looking up parcel...";
                lblScanRouting.ForeColor = ColorTranslator.FromHtml("#64748B");
                pnlScanDisplay.BackColor = ColorTranslator.FromHtml("#EDFCF4");
                pnlScanDisplay.BorderColor = ColorTranslator.FromHtml("#A8EFCD");
                break;

            case EventType.ERR:
                ShowErrorBanner($"ERR: {packet.Message}");
                break;

            case EventType.LOG:
            case EventType.CMD:
                break;
        }

        var entry = AddPacketToMonitor(packet, "Saving...");
        _ = PersistPacketAndStatusAsync(packet, entry, scannedBarcode: scannedBarcode);
    }

    private async Task PersistPacketAndStatusAsync(
        SerialPacket packet,
        LogEntryView entry,
        string? updateState = null,
        string? comPort = null,
        int? baudRate = null,
        string? command = null,
        string? scannedBarcode = null)
    {
        try
        {
            await _databaseService.InsertLogAsync(packet);

            if (updateState is not null)
            {
                await _databaseService.UpdateMachineStatusAsync(
                    state: updateState,
                    comPort: comPort,
                    baudRate: baudRate ?? SelectedBaudRate,
                    remoteControlEnabled: true,
                    lastCommand: command);
            }

            ScanSortingResult? sortingResult = null;
            if (!string.IsNullOrWhiteSpace(scannedBarcode))
            {
                sortingResult = await _databaseService.ProcessScanAndRecordSortingAsync(
                    scannedBarcode,
                    packet.Timestamp);
            }

            if (IsDisposed)
            {
                return;
            }

            if (!_dbConnected)
            {
                _dbConnected = true;
                UpdateDbBadgeUi(true);
            }

            if (packet.Direction == PacketDirection.TX)
            {
                _txLoggedCount++;
            }
            else if (packet.Direction == PacketDirection.RX)
            {
                _rxLoggedCount++;
            }

            lblDbStats.Text = $"TX Logged: {_txLoggedCount}   |   RX Logged: {_rxLoggedCount}";
            UpdateLogEntryDbState(entry, "Saved");

            if (sortingResult is not null)
            {
                UpdateScanRoutingUi(sortingResult);
            }
        }
        catch (Exception ex)
        {
            if (IsDisposed)
            {
                return;
            }

            _dbConnected = false;
            UpdateDbBadgeUi(false);
            UpdateLogEntryDbState(entry, "Failed");
            ShowErrorBanner($"MySQL Error: {ex.Message}");
        }
    }

    private void UpdateScanRoutingUi(ScanSortingResult result)
    {
        if (result.ParcelFound && result.Parcel is not null)
        {
            lblScanRouting.Text = $"Sorted • Gate: {result.Parcel.TargetGateText} ({result.Parcel.Region})";
            lblScanRouting.ForeColor = ColorTranslator.FromHtml("#0F5132");
            pnlScanDisplay.BackColor = ColorTranslator.FromHtml("#EDFCF4");
            pnlScanDisplay.BorderColor = ColorTranslator.FromHtml("#A8EFCD");
        }
        else
        {
            lblScanRouting.Text = result.SortingLogSaved
                ? "Rejected • Parcel not found"
                : "Rejected • Log skipped";
            lblScanRouting.ForeColor = ColorTranslator.FromHtml("#664D03");
            pnlScanDisplay.BackColor = ColorTranslator.FromHtml("#FFF7DB");
            pnlScanDisplay.BorderColor = ColorTranslator.FromHtml("#FDE389");
        }
    }

    private void UpdateMachineStateUi(string state)
    {
        lblMachineStateValue.Text = state;

        switch (state)
        {
            case "RUNNING":
                pnlMachineState.BackColor = ColorTranslator.FromHtml("#DDF9EB");
                pnlMachineState.BorderColor = ColorTranslator.FromHtml("#A8EFCD");
                lblMachineStateValue.ForeColor = ColorTranslator.FromHtml("#0F5132");
                break;

            case "IDLE":
                pnlMachineState.BackColor = ColorTranslator.FromHtml("#FFF7DB");
                pnlMachineState.BorderColor = ColorTranslator.FromHtml("#FDE389");
                lblMachineStateValue.ForeColor = ColorTranslator.FromHtml("#664D03");
                break;

            case "E-STOP":
                pnlMachineState.BackColor = ColorTranslator.FromHtml("#FFF0F0");
                pnlMachineState.BorderColor = ColorTranslator.FromHtml("#FDA6A4");
                lblMachineStateValue.ForeColor = ColorTranslator.FromHtml("#7F1D1D");
                break;

            default: // DISCONNECTED
                pnlMachineState.BackColor = ColorTranslator.FromHtml("#F5F6FA");
                pnlMachineState.BorderColor = ColorTranslator.FromHtml("#E4E7F0");
                lblMachineStateValue.ForeColor = ColorTranslator.FromHtml("#64748B");
                break;
        }
    }

    private void ShowErrorBanner(string message)
    {
        lblErrorText.Text = message;
        pnlErrorBanner.Visible = true;
    }

    private LogEntryView AddPacketToMonitor(SerialPacket packet, string dbState)
    {
        var entry = new LogEntryView(
            packet.Timestamp.ToString("HH:mm:ss.fff"),
            packet.Direction.ToString(),
            packet.EventType.ToString(),
            packet.Severity.ToString(),
            packet.RawLine,
            dbState);

        _logHistory.Add(entry);
        if (_logHistory.Count > MaxVisibleLogItems)
        {
            _logHistory.RemoveAt(0);
        }

        if (MatchesCurrentFilter(entry))
        {
            var item = CreateListViewItem(entry);
            entry.ListItem = item;
            lvLogs.Items.Add(item);

            while (lvLogs.Items.Count > MaxVisibleLogItems)
            {
                lvLogs.Items.RemoveAt(0);
            }

            item.EnsureVisible();
        }

        return entry;
    }

    private void AppendLocalSystemLog(string message, bool isError = false)
    {
        var entry = new LogEntryView(
            DateTime.Now.ToString("HH:mm:ss.fff"),
            "SYS",
            isError ? "ERR" : "LOG",
            isError ? "CRITICAL" : "INFO",
            message,
            "-");

        _logHistory.Add(entry);
        if (_logHistory.Count > MaxVisibleLogItems)
        {
            _logHistory.RemoveAt(0);
        }

        if (MatchesCurrentFilter(entry))
        {
            var item = CreateListViewItem(entry);
            entry.ListItem = item;
            lvLogs.Items.Add(item);
            item.EnsureVisible();
        }
    }

    private void UpdateLogEntryDbState(LogEntryView entry, string dbState)
    {
        entry.DbState = dbState;
        if (entry.ListItem is { ListView: not null } item)
        {
            item.SubItems[5].Text = dbState;
        }
    }

    private bool MatchesCurrentFilter(LogEntryView entry)
    {
        var filter = cmbLogFilter.SelectedItem as string ?? "All";
        return filter switch
        {
            "All" => true,
            "TX" => entry.Direction == "TX",
            "RX" => entry.Direction == "RX",
            "SYS" => entry.Direction == "SYS",
            _ => string.Equals(entry.EventType, filter, StringComparison.OrdinalIgnoreCase)
        };
    }

    private void RebuildLogListView()
    {
        lvLogs.BeginUpdate();
        try
        {
            lvLogs.Items.Clear();
            foreach (var entry in _logHistory)
            {
                entry.ListItem = null;
                if (!MatchesCurrentFilter(entry))
                {
                    continue;
                }

                var item = CreateListViewItem(entry);
                entry.ListItem = item;
                lvLogs.Items.Add(item);
            }

            if (lvLogs.Items.Count > 0)
            {
                lvLogs.Items[^1].EnsureVisible();
            }
        }
        finally
        {
            lvLogs.EndUpdate();
        }
    }

    private static ListViewItem CreateListViewItem(LogEntryView entry)
    {
        var item = new ListViewItem(entry.Time);
        item.SubItems.Add(entry.Direction);
        item.SubItems.Add(entry.EventType);
        item.SubItems.Add(entry.Severity);
        item.SubItems.Add(entry.Message);
        item.SubItems.Add(entry.DbState);

        if (entry.EventType == "ERR" || entry.Severity == "CRITICAL")
        {
            item.BackColor = ColorTranslator.FromHtml("#FFF0F0");
            item.ForeColor = ColorTranslator.FromHtml("#991B1B");
        }
        else if (entry.EventType == "SCAN")
        {
            item.BackColor = ColorTranslator.FromHtml("#EDFCF4");
            item.ForeColor = ColorTranslator.FromHtml("#0F5132");
        }
        else if (entry.Direction == "TX")
        {
            item.BackColor = ColorTranslator.FromHtml("#EEF5FF");
            item.ForeColor = ColorTranslator.FromHtml("#1E3A8A");
        }
        else
        {
            item.BackColor = Color.White;
            item.ForeColor = ColorTranslator.FromHtml("#1E293B");
        }

        return item;
    }

    private void ClearLogs()
    {
        _logHistory.Clear();
        lvLogs.Items.Clear();
    }

    private void AdjustMessageColumnWidth()
    {
        if (lvLogs.Columns.Count < 6)
        {
            return;
        }

        var fixedWidth = lvLogs.Columns[0].Width
            + lvLogs.Columns[1].Width
            + lvLogs.Columns[2].Width
            + lvLogs.Columns[3].Width
            + lvLogs.Columns[5].Width
            + SystemInformation.VerticalScrollBarWidth
            + 8;

        lvLogs.Columns[4].Width = Math.Max(200, lvLogs.ClientSize.Width - fixedWidth);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        clockTimer.Stop();
        _serialService.PacketReceived -= OnSerialPacketReceived;
        _serialService.SerialErrorOccurred -= OnSerialErrorOccurred;
        _serialService.Dispose();
        base.OnFormClosing(e);
    }

    private sealed class LogEntryView(
        string time,
        string direction,
        string eventType,
        string severity,
        string message,
        string dbState)
    {
        public string Time { get; } = time;
        public string Direction { get; } = direction;
        public string EventType { get; } = eventType;
        public string Severity { get; } = severity;
        public string Message { get; } = message;
        public string DbState { get; set; } = dbState;
        public ListViewItem? ListItem { get; set; }
    }
}
