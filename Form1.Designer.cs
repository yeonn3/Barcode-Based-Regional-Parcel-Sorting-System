#nullable enable
using BC_RPS.Controls;

namespace BC_RPS;

partial class Form1
{
    private System.ComponentModel.IContainer? components = null;

    // Header
    private RoundedPanel pnlHeader = null!;
    private Label lblTitle = null!;
    private Label lblSubtitle = null!;
    private Label lblClock = null!;
    private RoundedPanel pnlSerialBadge = null!;
    private Label lblSerialBadge = null!;
    private RoundedPanel pnlDbBadge = null!;
    private Label lblDbBadge = null!;

    // Main layout
    private TableLayoutPanel tblMain = null!;
    private TableLayoutPanel tblLeft = null!;
    private TableLayoutPanel tblRight = null!;

    // Left Card 1: Serial Connection
    private RoundedPanel cardSerial = null!;
    private Label lblSerialTitle = null!;
    private Label lblComPort = null!;
    private ComboBox cmbComPort = null!;
    private RoundedButton btnRefreshPorts = null!;
    private Label lblBaudRate = null!;
    private ComboBox cmbBaudRate = null!;
    private RoundedButton btnConnect = null!;

    // Left Card 2: Machine Control
    private RoundedPanel cardControl = null!;
    private Label lblControlTitle = null!;
    private RoundedPanel pnlMachineState = null!;
    private Label lblMachineStateCaption = null!;
    private Label lblMachineStateValue = null!;
    private RoundedButton btnStart = null!;
    private RoundedButton btnStop = null!;
    private RoundedButton btnEStop = null!;

    // Left Card 3: MySQL Database
    private RoundedPanel cardDatabase = null!;
    private Label lblDbTitle = null!;
    private Label lblDbEndpoint = null!;
    private Label lblDbStats = null!;
    private RoundedButton btnTestDb = null!;

    // Right Card 1: Latest Scan
    private RoundedPanel cardScan = null!;
    private Label lblScanTitle = null!;
    private Label lblScanMeta = null!;
    private RoundedPanel pnlScanDisplay = null!;
    private Label lblLastScanValue = null!;
    private Label lblScanRouting = null!;

    // Error Alert Banner
    private RoundedPanel pnlErrorBanner = null!;
    private Label lblErrorText = null!;
    private RoundedButton btnDismissError = null!;

    // Right Card 2: Live TX/RX Monitor
    private RoundedPanel cardMonitor = null!;
    private Label lblMonitorTitle = null!;
    private ComboBox cmbLogFilter = null!;
    private RoundedButton btnClearLog = null!;
    private DoubleBufferedListView lvLogs = null!;

    private System.Windows.Forms.Timer clockTimer = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();

        // Pastel palette
        var bgPage = ColorTranslator.FromHtml("#F5F6FA");
        var bgCard = ColorTranslator.FromHtml("#FFFFFF");
        var borderSoft = ColorTranslator.FromHtml("#E4E7F0");
        var textPrimary = ColorTranslator.FromHtml("#1E293B");
        var textMuted = ColorTranslator.FromHtml("#64748B");

        var startBg = ColorTranslator.FromHtml("#A8EFCD");
        var startHover = ColorTranslator.FromHtml("#91E8BF");
        var startPress = ColorTranslator.FromHtml("#7CE0B0");
        var startText = ColorTranslator.FromHtml("#0F5132");

        var stopBg = ColorTranslator.FromHtml("#FDE389");
        var stopHover = ColorTranslator.FromHtml("#FCD968");
        var stopPress = ColorTranslator.FromHtml("#F7CD48");
        var stopText = ColorTranslator.FromHtml("#664D03");

        var estopBg = ColorTranslator.FromHtml("#FDA6A4");
        var estopHover = ColorTranslator.FromHtml("#FC8E8B");
        var estopPress = ColorTranslator.FromHtml("#F87571");
        var estopText = ColorTranslator.FromHtml("#7F1D1D");

        var neutralBtnBg = ColorTranslator.FromHtml("#EDF0F8");
        var neutralBtnHover = ColorTranslator.FromHtml("#E0E6F5");
        var neutralBtnPress = ColorTranslator.FromHtml("#D1DAF0");

        SuspendLayout();

        // Form properties (expanded slightly so header text and badges never clip)
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = bgPage;
        ClientSize = new Size(1260, 780);
        MinimumSize = new Size(1060, 700);
        Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        ForeColor = textPrimary;
        Padding = new Padding(18);
        StartPosition = FormStartPosition.CenterScreen;
        Text = "BC_RPS — Pastel HMI Control Panel";

        // Clock Timer
        clockTimer = new System.Windows.Forms.Timer(components)
        {
            Interval = 1000
        };

        // ========================
        // ROOT LAYOUT (Header + Content)
        // ========================
        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = bgPage,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // ========================
        // HEADER CARD
        // ========================
        pnlHeader = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = bgCard,
            BorderColor = borderSoft,
            CornerRadius = 14,
            Margin = new Padding(0, 0, 0, 14),
            Padding = new Padding(20, 10, 20, 10)
        };

        var headerGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = bgCard,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var titleStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = bgCard,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        titleStack.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
        titleStack.RowStyles.Add(new RowStyle(SizeType.Percent, 44));

        lblTitle = new Label
        {
            Text = "BC_RPS HMI",
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            ForeColor = textPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true,
            Margin = new Padding(0)
        };
        lblSubtitle = new Label
        {
            Text = "Serial Machine Controller & MySQL Telemetry Monitor",
            Font = new Font("Segoe UI", 9F, FontStyle.Regular),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            Margin = new Padding(1, 2, 0, 0)
        };
        titleStack.Controls.Add(lblTitle, 0, 0);
        titleStack.Controls.Add(lblSubtitle, 0, 1);

        pnlSerialBadge = new RoundedPanel
        {
            Size = new Size(228, 40),
            MinimumSize = new Size(228, 40),
            CornerRadius = 20,
            BackColor = ColorTranslator.FromHtml("#F1F3F9"),
            BorderColor = borderSoft,
            Padding = new Padding(14, 0, 14, 0),
            Margin = new Padding(12, 0, 0, 0),
            Anchor = AnchorStyles.None
        };
        lblSerialBadge = new Label
        {
            Dock = DockStyle.Fill,
            Text = "● Serial: Disconnected",
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = textMuted,
            TextAlign = ContentAlignment.MiddleCenter
        };
        pnlSerialBadge.Controls.Add(lblSerialBadge);

        pnlDbBadge = new RoundedPanel
        {
            Size = new Size(196, 40),
            MinimumSize = new Size(196, 40),
            CornerRadius = 20,
            BackColor = ColorTranslator.FromHtml("#F1F3F9"),
            BorderColor = borderSoft,
            Padding = new Padding(14, 0, 14, 0),
            Margin = new Padding(10, 0, 0, 0),
            Anchor = AnchorStyles.None
        };
        lblDbBadge = new Label
        {
            Dock = DockStyle.Fill,
            Text = "● MySQL: Checking...",
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = textMuted,
            TextAlign = ContentAlignment.MiddleCenter
        };
        pnlDbBadge.Controls.Add(lblDbBadge);

        lblClock = new Label
        {
            AutoSize = false,
            Size = new Size(184, 40),
            Margin = new Padding(12, 0, 0, 0),
            Anchor = AnchorStyles.None,
            Font = new Font("Consolas", 10.5F, FontStyle.Bold),
            ForeColor = textMuted,
            TextAlign = ContentAlignment.MiddleRight,
            Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        headerGrid.Controls.Add(titleStack, 0, 0);
        headerGrid.Controls.Add(pnlSerialBadge, 1, 0);
        headerGrid.Controls.Add(pnlDbBadge, 2, 0);
        headerGrid.Controls.Add(lblClock, 3, 0);
        pnlHeader.Controls.Add(headerGrid);

        // ========================
        // MAIN 2-COLUMN SPLIT
        // ========================
        tblMain = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = bgPage,
            Margin = new Padding(0)
        };
        tblMain.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380));
        tblMain.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // ========================
        // LEFT COLUMN (3 Cards)
        // ========================
        tblLeft = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = bgPage,
            Margin = new Padding(0, 0, 14, 0)
        };
        tblLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 214));
        tblLeft.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tblLeft.RowStyles.Add(new RowStyle(SizeType.Absolute, 156));

        // --- Card 1: Serial Connection ---
        cardSerial = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = bgCard,
            BorderColor = borderSoft,
            CornerRadius = 14,
            Margin = new Padding(0, 0, 0, 14),
            Padding = new Padding(16)
        };

        var serialLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = bgCard
        };
        serialLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        serialLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        serialLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        serialLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        serialLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        serialLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        lblSerialTitle = new Label
        {
            Text = "SERIAL CONNECTION",
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        serialLayout.SetColumnSpan(lblSerialTitle, 2);

        var comPanel = new Panel { Dock = DockStyle.Fill, BackColor = bgCard };
        lblComPort = new Label
        {
            Text = "COM Port",
            Font = new Font("Segoe UI", 8.2F),
            ForeColor = textMuted,
            AutoSize = true,
            Location = new Point(0, 0)
        };
        cmbComPort = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(0, 20),
            Width = 216,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        comPanel.Controls.Add(lblComPort);
        comPanel.Controls.Add(cmbComPort);

        btnRefreshPorts = new RoundedButton
        {
            Text = "Refresh",
            Dock = DockStyle.Fill,
            Margin = new Padding(8, 19, 0, 4),
            CornerRadius = 10,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            ForeColor = textPrimary,
            NormalColor = neutralBtnBg,
            HoverColor = neutralBtnHover,
            PressedColor = neutralBtnPress
        };

        var baudPanel = new Panel { Dock = DockStyle.Fill, BackColor = bgCard };
        lblBaudRate = new Label
        {
            Text = "Baud Rate",
            Font = new Font("Segoe UI", 8.2F),
            ForeColor = textMuted,
            AutoSize = true,
            Location = new Point(0, 0)
        };
        cmbBaudRate = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(0, 20),
            Width = 328,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        baudPanel.Controls.Add(lblBaudRate);
        baudPanel.Controls.Add(cmbBaudRate);
        serialLayout.SetColumnSpan(baudPanel, 2);

        btnConnect = new RoundedButton
        {
            Text = "Connect Serial",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 0),
            CornerRadius = 10,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = ColorTranslator.FromHtml("#1E3A5F"),
            NormalColor = ColorTranslator.FromHtml("#C7DDFC"),
            HoverColor = ColorTranslator.FromHtml("#B1D0FA"),
            PressedColor = ColorTranslator.FromHtml("#9BC2F8")
        };
        serialLayout.SetColumnSpan(btnConnect, 2);

        serialLayout.Controls.Add(lblSerialTitle, 0, 0);
        serialLayout.Controls.Add(comPanel, 0, 1);
        serialLayout.Controls.Add(btnRefreshPorts, 1, 1);
        serialLayout.Controls.Add(baudPanel, 0, 2);
        serialLayout.Controls.Add(btnConnect, 0, 3);
        cardSerial.Controls.Add(serialLayout);

        // --- Card 2: Machine Control ---
        cardControl = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = bgCard,
            BorderColor = borderSoft,
            CornerRadius = 14,
            Margin = new Padding(0, 0, 0, 14),
            Padding = new Padding(16)
        };

        var ctrlLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = bgCard
        };
        ctrlLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        ctrlLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        ctrlLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
        ctrlLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
        ctrlLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.34F));

        lblControlTitle = new Label
        {
            Text = "MACHINE CONTROL",
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        pnlMachineState = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            BackColor = ColorTranslator.FromHtml("#F5F6FA"),
            BorderColor = borderSoft,
            Margin = new Padding(0, 4, 0, 10),
            Padding = new Padding(12, 4, 12, 4)
        };
        var stateStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        stateStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        stateStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        lblMachineStateCaption = new Label
        {
            Text = "Current State",
            Font = new Font("Segoe UI", 8.8F),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        lblMachineStateValue = new Label
        {
            Text = "DISCONNECTED",
            Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight
        };
        stateStack.Controls.Add(lblMachineStateCaption, 0, 0);
        stateStack.Controls.Add(lblMachineStateValue, 1, 0);
        pnlMachineState.Controls.Add(stateStack);

        btnStart = new RoundedButton
        {
            Text = "START   (CMD:START)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 6),
            CornerRadius = 12,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = startText,
            NormalColor = startBg,
            HoverColor = startHover,
            PressedColor = startPress,
            BorderColor = ColorTranslator.FromHtml("#82DFB4")
        };

        btnStop = new RoundedButton
        {
            Text = "STOP   (CMD:STOP)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 6),
            CornerRadius = 12,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = stopText,
            NormalColor = stopBg,
            HoverColor = stopHover,
            PressedColor = stopPress,
            BorderColor = ColorTranslator.FromHtml("#F2CE5B")
        };

        btnEStop = new RoundedButton
        {
            Text = "E-STOP   (CMD:ESTOP)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 0),
            CornerRadius = 12,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = estopText,
            NormalColor = estopBg,
            HoverColor = estopHover,
            PressedColor = estopPress,
            BorderColor = ColorTranslator.FromHtml("#F2827F")
        };

        ctrlLayout.Controls.Add(lblControlTitle, 0, 0);
        ctrlLayout.Controls.Add(pnlMachineState, 0, 1);
        ctrlLayout.Controls.Add(btnStart, 0, 2);
        ctrlLayout.Controls.Add(btnStop, 0, 3);
        ctrlLayout.Controls.Add(btnEStop, 0, 4);
        cardControl.Controls.Add(ctrlLayout);

        // --- Card 3: MySQL Database ---
        cardDatabase = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = bgCard,
            BorderColor = borderSoft,
            CornerRadius = 14,
            Margin = new Padding(0),
            Padding = new Padding(16)
        };

        var dbLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = bgCard
        };
        dbLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        dbLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        dbLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        dbLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        lblDbTitle = new Label
        {
            Text = "MYSQL DATABASE",
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        lblDbEndpoint = new Label
        {
            Text = "127.0.0.1:3306 / bc_rps_db",
            Font = new Font("Consolas", 9.2F),
            ForeColor = textPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        lblDbStats = new Label
        {
            Text = "TX Logged: 0   |   RX Logged: 0",
            Font = new Font("Segoe UI", 8.8F),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        btnTestDb = new RoundedButton
        {
            Text = "Reconnect / Test MySQL",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 0),
            CornerRadius = 10,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = textPrimary,
            NormalColor = neutralBtnBg,
            HoverColor = neutralBtnHover,
            PressedColor = neutralBtnPress
        };

        dbLayout.Controls.Add(lblDbTitle, 0, 0);
        dbLayout.Controls.Add(lblDbEndpoint, 0, 1);
        dbLayout.Controls.Add(lblDbStats, 0, 2);
        dbLayout.Controls.Add(btnTestDb, 0, 3);
        cardDatabase.Controls.Add(dbLayout);

        tblLeft.Controls.Add(cardSerial, 0, 0);
        tblLeft.Controls.Add(cardControl, 0, 1);
        tblLeft.Controls.Add(cardDatabase, 0, 2);

        // ========================
        // RIGHT COLUMN (Scan + Error Banner + Live Monitor)
        // ========================
        tblRight = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = bgPage,
            Margin = new Padding(0)
        };
        tblRight.RowStyles.Add(new RowStyle(SizeType.Absolute, 146));
        tblRight.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tblRight.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // --- Right Card 1: Latest Scan ---
        cardScan = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = bgCard,
            BorderColor = borderSoft,
            CornerRadius = 14,
            Margin = new Padding(0, 0, 0, 14),
            Padding = new Padding(18, 14, 18, 14)
        };

        var scanLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = bgCard
        };
        scanLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        scanLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        scanLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        scanLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        lblScanTitle = new Label
        {
            Text = "LATEST BARCODE SCAN  (SCAN:*)",
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        lblScanMeta = new Label
        {
            Text = "Total Scans: 0   |   Waiting for SCAN:*",
            Font = new Font("Segoe UI", 8.6F),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight
        };

        pnlScanDisplay = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            BackColor = ColorTranslator.FromHtml("#F5F6FA"),
            BorderColor = borderSoft,
            Margin = new Padding(0, 6, 0, 0),
            Padding = new Padding(14, 6, 14, 6)
        };
        var scanDisplayGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        scanDisplayGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        scanDisplayGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        lblLastScanValue = new Label
        {
            Dock = DockStyle.Fill,
            Text = "---",
            Font = new Font("Consolas", 19F, FontStyle.Bold),
            ForeColor = textPrimary,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        lblScanRouting = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Sorting: --",
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = textMuted,
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true
        };
        scanDisplayGrid.Controls.Add(lblLastScanValue, 0, 0);
        scanDisplayGrid.Controls.Add(lblScanRouting, 1, 0);
        pnlScanDisplay.Controls.Add(scanDisplayGrid);
        scanLayout.SetColumnSpan(pnlScanDisplay, 2);

        scanLayout.Controls.Add(lblScanTitle, 0, 0);
        scanLayout.Controls.Add(lblScanMeta, 1, 0);
        scanLayout.Controls.Add(pnlScanDisplay, 0, 1);
        cardScan.Controls.Add(scanLayout);

        // --- Error Alert Banner (Hidden by default) ---
        pnlErrorBanner = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Height = 48,
            Visible = false,
            BackColor = ColorTranslator.FromHtml("#FFF0F0"),
            BorderColor = estopBg,
            CornerRadius = 12,
            Margin = new Padding(0, 0, 0, 12),
            Padding = new Padding(14, 6, 10, 6)
        };
        var errLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        errLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        errLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        lblErrorText = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.2F, FontStyle.Bold),
            ForeColor = estopText,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "ERR: --"
        };
        btnDismissError = new RoundedButton
        {
            Text = "Ack / Hide",
            Dock = DockStyle.Fill,
            CornerRadius = 8,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = estopText,
            NormalColor = estopBg,
            HoverColor = estopHover,
            PressedColor = estopPress
        };
        errLayout.Controls.Add(lblErrorText, 0, 0);
        errLayout.Controls.Add(btnDismissError, 1, 0);
        pnlErrorBanner.Controls.Add(errLayout);

        // --- Right Card 2: Live TX/RX Monitor ---
        cardMonitor = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = bgCard,
            BorderColor = borderSoft,
            CornerRadius = 14,
            Margin = new Padding(0),
            Padding = new Padding(18, 14, 18, 16)
        };

        var monitorLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = bgCard
        };
        monitorLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        monitorLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var monitorHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = bgCard,
            Margin = new Padding(0, 0, 0, 8)
        };
        monitorHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        monitorHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
        monitorHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));

        lblMonitorTitle = new Label
        {
            Text = "LIVE SERIAL MONITOR  (TX / RX / SYS • CMD / SCAN / LOG / ERR)",
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            ForeColor = textMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        cmbLogFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9F),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 8, 0)
        };
        btnClearLog = new RoundedButton
        {
            Text = "Clear Log",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 1, 0, 2),
            CornerRadius = 9,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            ForeColor = textPrimary,
            NormalColor = neutralBtnBg,
            HoverColor = neutralBtnHover,
            PressedColor = neutralBtnPress
        };

        monitorHeader.Controls.Add(lblMonitorTitle, 0, 0);
        monitorHeader.Controls.Add(cmbLogFilter, 1, 0);
        monitorHeader.Controls.Add(btnClearLog, 2, 0);

        lvLogs = new DoubleBufferedListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = false,
            BorderStyle = BorderStyle.FixedSingle,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BackColor = bgCard,
            ForeColor = textPrimary,
            Font = new Font("Consolas", 9.2F)
        };
        lvLogs.Columns.Add("Time", 95);
        lvLogs.Columns.Add("Dir", 48);
        lvLogs.Columns.Add("Event", 62);
        lvLogs.Columns.Add("Severity", 82);
        lvLogs.Columns.Add("Message", 400);
        lvLogs.Columns.Add("DB", 72);

        monitorLayout.Controls.Add(monitorHeader, 0, 0);
        monitorLayout.Controls.Add(lvLogs, 0, 1);
        cardMonitor.Controls.Add(monitorLayout);

        tblRight.Controls.Add(cardScan, 0, 0);
        tblRight.Controls.Add(pnlErrorBanner, 0, 1);
        tblRight.Controls.Add(cardMonitor, 0, 2);

        tblMain.Controls.Add(tblLeft, 0, 0);
        tblMain.Controls.Add(tblRight, 1, 0);

        rootLayout.Controls.Add(pnlHeader, 0, 0);
        rootLayout.Controls.Add(tblMain, 0, 1);

        Controls.Add(rootLayout);
        ResumeLayout(false);
    }
}
