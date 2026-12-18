# BC-RPS: Barcode-Based Regional Parcel Sorting System

A hybrid hardware-software **parcel sorting and machine control prototype** upgraded from a standalone Wi-Fi/ESP32 setup to a **factory-style PC-Based HMI architecture** using **C# (.NET 10 WinForms)** over **USB Serial (UART)**, **MySQL 8.0**, and a **real-time Web Monitoring Dashboard**.

> **Portfolio Highlight:** Demonstrates end-to-end integration across embedded C/C++ firmware (ESP32), a custom newline-delimited Serial protocol, thread-safe C# HMI control (`BeginInvoke`), relational traceability logging in MySQL, and real-time remote web monitoring.

---

## System Architecture

```mermaid
flowchart LR
    A["Barcode Scanner\n(MH-ET LIVE, UART2 9600)"] --> B["ESP32 Controller\n(C++ / Arduino)"]
    C["IR Sensor (GPIO 18)"] --> B
    B --> D["DC Motor via 5V Relay\n(GPIO 19)"]
    B --> E["4x Servo Chutes\n(GPIO 12, 13, 14, 27)"]
    B <-->|"USB Serial\n115200 bps"| F["BC_RPS Desktop HMI\n(C# .NET 10 WinForms)"]
    F <-->|"MySqlConnector\nPort 3306"| G[("MySQL 8.0\nbc_rps_db")]
    G <-->|"mysql2 + Socket.io"| H["Web Dashboard\n(Node.js + Express)"]
```

* **ESP32 (Low-Level Real-Time Controller):** Handles the IR sensor, conveyor relay step sequence, barcode reading (`UART2`), smooth servo actuation (`0° → 60°`, `5s` hold), and `8s` IR-jam detection.
* **C# Desktop HMI (`BC_RPS`):** Sole owner of the COM port. Sends machine commands, queries `parcels` to decide the target gate, logs telemetry/alarms to MySQL, and displays live `TX/RX` protocol traffic without freezing the UI.
* **Web Dashboard (`my-api`):** Remote monitoring dashboard featuring a pastel UI theme, KPI cards (`Total`, `Sorted`, `Rejected`, `Accuracy Rate`, `Throughput/min`), gate distribution chart (`Gate 1–4`, `Reject = Gate 5`), Live Serial Monitor, Alarm Log, and Parcel Traceability Log.

---

## Tech Stack

| Layer | Technologies |
| --- | --- |
| **Embedded Firmware** | ESP32 (38-pin / ESP32 Dev Module), C/C++, Arduino IDE, `ESP32Servo`, `HardwareSerial` |
| **PC-Based HMI** | C# (`.NET 10`, Windows Forms), `System.IO.Ports`, `MySqlConnector` |
| **Database** | MySQL 8.0 (`bc_rps_db`), InnoDB, MySQL Workbench |
| **Web Backend & Dashboard** | Node.js, Express, Socket.io, `mysql2`, `dotenv`, HTML/CSS/JS |

---

## Hardware Pinout & Components

| Component | ESP32 Pin / Spec | Role |
| --- | --- | --- |
| MH-ET LIVE Barcode Scanner | `RX = GPIO 16`, `TX = GPIO 17` (`UART2`, `9600 bps`) | Reads parcel barcode labels |
| IR Sensor | `GPIO 18` (`INPUT_PULLUP`, active `LOW`) | Detects parcel arrival & stuck/jam condition |
| 5V Relay + DC Motor | `GPIO 19` (`OUTPUT`) | Drives conveyor step sequence (`1s OFF → 1s ON → 3s OFF → 5s ON`) |
| Servo 1 (Gate 1 — North) | `GPIO 12` | Smooth `0° → 60°` diverter arm (`5s` hold) |
| Servo 2 (Gate 2 — Central) | `GPIO 13` | Smooth `0° → 60°` diverter arm (`5s` hold) |
| Servo 3 (Gate 3 — Northeast) | `GPIO 14` | Smooth `0° → 60°` diverter arm (`5s` hold) |
| Servo 4 (Gate 4 — South) | `GPIO 27` | Smooth `0° → 60°` diverter arm (`5s` hold) |
| Power Regulation | `LM2596S` DC-DC, `L7805CV`, `1000µF` caps | Voltage regulation & power distribution |

---

## Custom Serial Protocol (`115200 bps`, `\n`-terminated)

### Commands: C# HMI → ESP32 (`TX`)

| Command | Action |
| --- | --- |
| `CMD:START` | Enables parcel scanning and conveyor relay sequence |
| `CMD:STOP` | Stops conveyor relay (`LOW`) and resets relay step to `0` |
| `CMD:ESTOP` | Emergency stop: stops conveyor immediately and closes all servos to `0°` (checked even mid-sweep) |
| `CMD:GATE,<1-4>` | Opens target servo chute smoothly (`0° → 60°`) and returns `LOG:...` |
| `CMD:REJECT` | Logs unrecognized parcel to Reject chute (`Gate 5`) |

### Messages: ESP32 → C# HMI (`RX`)

| Message | Meaning |
| --- | --- |
| `SYS:READY` | ESP32 booted and initialized successfully |
| `SCAN:<barcode>` | New barcode scanned on conveyor (triggers MySQL lookup in C#) |
| `LOG:<barcode>,<gate>,<status>` | Sorting completed (`Sorted` for Gates `1–4`, `Rejected` for Gate `5`) |
| `ERR:IR_BLOCKED` | IR sensor held `LOW` continuously for `> 8s` (jam or ambient light interference) |
| `ERR:ESTOP_TRIGGERED` | Confirms emergency stop executed |

---

## Database Schema (`bc_rps_db`)

| Table | Purpose | Key Columns |
| --- | --- | --- |
| `parcels` | Master barcode-to-gate mapping | `id`, `barcode_data` (UNIQUE), `target_gate` (`1–4`), `region` |
| `sorting_logs` | Parcel traceability history | `id`, `parcel_id` (nullable FK for `UNKNOWN`), `barcode_data`, `gate_assigned` (`1–5`), `status` (`Sorted`/`Rejected`), `created_at` |
| `machine_logs` | Serial `TX/RX` & alarm logs | `id`, `direction` (`TX`/`RX`/`SYS`), `event_type` (`CMD`/`SCAN`/`LOG`/`ERR`), `severity`, `payload`, `message`, `is_acked`, `acked_at`, `created_at` |
| `machine_status` | Live singleton state (`id = 1`) | `id`, `state` (`RUNNING`/`IDLE`/`E-STOP`/`DISCONNECTED`), `com_port`, `baud_rate`, `remote_control_enabled`, `last_command`, `last_sync_at` |

### Default Seed Barcodes

| Barcode | Target Gate | Region |
| --- | --- | --- |
| `TH-N-995` | Gate 1 | North |
| `TH-C-201` | Gate 2 | Central |
| `TH-NE-705` | Gate 3 | Northeast |
| `TH-S-442` | Gate 4 | South |
| Any unknown barcode | Gate 5 | Reject |

---

## Repository Structure

```text
BC-RPS/
├── BC_RPS/                  # C# .NET 10 WinForms HMI (SerialPort + MySqlConnector)
│   ├── BC_RPS.csproj
│   └── appsettings.json     # MySQL connection settings (127.0.0.1:3306 / bc_rps_db)
├── CODE/
│   └── CODE.ino             # ESP32 Arduino sketch (USB Serial protocol)
├── my-api/                  # Node.js backend & Pastel Web Dashboard
│   ├── db.js
│   ├── server.js
│   ├── index.html
│   └── .env
└── docs/                    # Screenshots & diagrams (add your captures here)
```

---

## Setup & How to Run

### 1. Initialize MySQL Database

1. Open **MySQL Workbench** (default `Local instance MySQL80`, Port `3306`).
2. Execute the schema script to create **`bc_rps_db`** with all 4 tables and seed records (`parcels` & `machine_status`).

### 2. Flash the ESP32 Firmware

1. Open `CODE/CODE.ino` in **Arduino IDE**.
2. Install board package **`esp32` by Espressif Systems** and library **`ESP32Servo`**.
3. Select **Board:** `ESP32 Dev Module` and the corresponding **COM Port** (e.g., `COM4`).
4. Click **Upload**, then **close the Arduino Serial Monitor** so it does not lock the COM port.

### 3. Configure & Run the C# Desktop HMI

1. Update the MySQL password in `BC_RPS/appsettings.json`:

   ```json
   "Host": "127.0.0.1",
   "Port": 3306,
   "Database": "bc_rps_db",
   "User": "root",
   "Password": "YOUR_MYSQL_PASSWORD"
   ```
2. Run in PowerShell:

   ```powershell
   dotnet run --project BC_RPS/BC_RPS.csproj
   ```
3. Confirm **`MySQL: Connected`**, click **Refresh** → select your ESP32 COM port (`115200 bps`) → click **Connect Serial** → click **START** before scanning parcels.

### 4. Run the Web Dashboard (Optional Concurrent View)

1. Configure `my-api/.env` (`DB_HOST=127.0.0.1`, `DB_PORT=3306`, `DB_USER=root`, `DB_PASSWORD=...`, `DB_NAME=bc_rps_db`).
2. Install dependencies & start the server:

   ```powershell
   cd my-api
   npm install
   node server.js
   ```
3. Open `http://127.0.0.1:3000` in your browser.

---

## Test Results

Across 10 controlled sorting prototype tests:

* **Valid barcodes (`TH-N-995`, `TH-C-201`, `TH-NE-705`, `TH-S-442`):** **9 / 9 sorted accurately (100%)**
* **Unrecognized barcode (`UNKNOWN`):** **1 / 1 routed to Reject (`Gate 5`) accurately (100%)**
* **Real-time logging:** Verified synchronization across ESP32 Serial, C# HMI, MySQL `bc_rps_db`, and Web Dashboard.

---

## Screenshots

> Add your captured screenshots inside `docs/` and update filenames if needed.

* **C# Desktop HMI (`BC_RPS`):** `docs/bcrps-hmi.png`
* **Pastel Web Dashboard:** `docs/bcrps-web-dashboard.png`
* **Hardware Prototype:** `docs/bcrps-prototype.jpg`

---

## Challenges & Engineering Improvements

* **Wi-Fi Dropouts → USB Serial Migration:** Originally sent HTTP POST directly from ESP32 over Wi-Fi, which caused occasional latency/drops on crowded networks. Migrated to a deterministic USB Serial protocol controlled by C# HMI.
* **Brownout & Power Stability:** Concurrent DC motor, servo, and ESP32 loads caused voltage dips. Recommended separating logic and actuator power rails with dedicated regulation.
* **IR Sensor Noise & Jam Detection:** Ambient light could trigger continuous `LOW` readings. Added an `8s` continuous-trigger watchdog that emits `ERR:IR_BLOCKED` once per jam event without flooding logs.
* **Responsive Emergency Stop:** Added `Serial.available()` checks inside the smooth servo sweep loop (`0° → 60°`) so `CMD:ESTOP` halts actuators immediately instead of waiting for the sweep to finish.
* **Schema Consistency:** Standardized Reject chute numbering to **`Gate 5`** across ESP32 firmware, C# HMI, MySQL constraints, and Web Dashboard charts.

---

## License

Academic & portfolio project built for educational and industrial automation internship demonstration.
