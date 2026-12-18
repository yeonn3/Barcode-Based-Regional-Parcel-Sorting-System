# BC-RPS: ระบบคัดแยกพัสดุตามภูมิภาคด้วยบาร์โค้ดอัตโนมัติ

*(Barcode-Based Regional Parcel Sorting System)*

โปรเจกต์ต้นแบบระบบคัดแยกพัสดุและควบคุมเครื่องจักรอัตโนมัติที่ต่อยอดจากระบบ Wi-Fi/ESP32 เดิม ให้เป็นสถาปัตยกรรมแบบ **PC-Based HMI มาตรฐานโรงงาน** โดยใช้ **C# (.NET 10 WinForms)** สื่อสารกับ **ESP32** ผ่าน **USB Serial (UART)** เชื่อมฐานข้อมูล **MySQL 8.0** และแสดงผลผ่าน **Web Monitoring Dashboard** แบบเรียลไทม์

> **จุดเด่นสำหรับพอร์ตโฟลิโอ/สมัครฝึกงาน:** แสดงทักษะครบวงจรตั้งแต่เฟิร์มแวร์ Embedded C/C++ (ESP32), การออกแบบโปรโตคอล Serial, การเขียนหน้าจอควบคุม C# HMI แบบไม่ค้าง (`BeginInvoke`), การเก็บประวัติย้อนกลับ (Traceability) บน MySQL และหน้าจอมอนิเตอร์ผ่านเว็บแบบเรียลไทม์

---

## สถาปัตยกรรมระบบ (System Architecture)

```mermaid
flowchart LR
    A["Barcode Scanner\n(MH-ET LIVE, UART2 9600)"] --> B["ESP32 Controller\n(C++ / Arduino)"]
    C["IR Sensor (GPIO 18)"] --> B
    B --> D["DC Motor ผ่าน Relay 5V\n(GPIO 19)"]
    B --> E["Servo 4 ช่องทาง\n(GPIO 12, 13, 14, 27)"]
    B <-->|"USB Serial\n115200 bps"| F["BC_RPS Desktop HMI\n(C# .NET 10 WinForms)"]
    F <-->|"MySqlConnector\nPort 3306"| G[("MySQL 8.0\nbc_rps_db")]
    G <-->|"mysql2 + Socket.io"| H["Web Dashboard\n(Node.js + Express)"]
```

* **ESP32 (ตัวควบคุมฮาร์ดแวร์ระดับล่าง):** อ่านค่าจาก IR Sensor, คุมสเต็ปรีเลย์สายพาน, อ่านรหัสบาร์โค้ดผ่าน `UART2`, หมุน Servo แบบนุ่มนวล (`0° → 60°`, ค้าง `5 วินาที`) และตรวจจับเซนเซอร์ค้างเกิน `8 วินาที`
* **C# Desktop HMI (`BC_RPS`):** เป็นโปรแกรมเดียวที่ถือสิทธิ์เปิด **COM Port** เพื่อส่งคำสั่งควบคุมเครื่อง, ค้นหาประตูเป้าหมายจากตาราง `parcels`, บันทึกผลและ Alarm ลง MySQL และแสดงทราฟฟิก `TX/RX` แบบสดโดยไม่ทำให้หน้าจอค้าง
* **Web Dashboard (`my-api`):** หน้าจอมอนิเตอร์ระยะไกลโทนสีพาสเทล แสดงการ์ด KPI (`Total`, `Sorted`, `Rejected`, `Accuracy Rate`, `Throughput/min`), กราฟแท่งรายประตู (`Gate 1–4` และ `Reject = Gate 5`), Live Serial Monitor, Alarm Log และตารางประวัติการคัดแยก

---

## เทคโนโลยีที่ใช้ (Tech Stack)

| ชั้นการทำงาน | เทคโนโลยี |
| --- | --- |
| **Embedded Firmware** | ESP32 (38-pin / ESP32 Dev Module), C/C++, Arduino IDE, `ESP32Servo`, `HardwareSerial` |
| **PC-Based HMI** | C# (`.NET 10`, Windows Forms), `System.IO.Ports`, `MySqlConnector` |
| **ฐานข้อมูล** | MySQL 8.0 (`bc_rps_db`), InnoDB, MySQL Workbench |
| **Web Backend & Dashboard** | Node.js, Express, Socket.io, `mysql2`, `dotenv`, HTML/CSS/JS |

---

## การต่อขา Pin และอุปกรณ์ฮาร์ดแวร์

| อุปกรณ์ | ขา Pin / สเปกบน ESP32 | หน้าที่ |
| --- | --- | --- |
| MH-ET LIVE Barcode Scanner | `RX = GPIO 16`, `TX = GPIO 17` (`UART2`, `9600 bps`) | อ่านรหัสบาร์โค้ดบนกล่องพัสดุ |
| IR Sensor | `GPIO 18` (`INPUT_PULLUP`, ทำงานที่ `LOW`) | ตรวจจับพัสดุและภาวะเซนเซอร์ค้าง/สิ่งกีดขวาง |
| Relay 5V + DC Motor | `GPIO 19` (`OUTPUT`) | คุมสเต็ปสายพาน (`1s OFF → 1s ON → 3s OFF → 5s ON`) |
| Servo 1 (Gate 1 — ภาคเหนือ) | `GPIO 12` | แขนปัดพัสดุหมุน `0° → 60°` (ค้าง `5 วินาที`) |
| Servo 2 (Gate 2 — ภาคกลาง) | `GPIO 13` | แขนปัดพัสดุหมุน `0° → 60°` (ค้าง `5 วินาที`) |
| Servo 3 (Gate 3 — ภาคอีสาน) | `GPIO 14` | แขนปัดพัสดุหมุน `0° → 60°` (ค้าง `5 วินาที`) |
| Servo 4 (Gate 4 — ภาคใต้) | `GPIO 27` | แขนปัดพัสดุหมุน `0° → 60°` (ค้าง `5 วินาที`) |
| วงจรจ่ายไฟ | `LM2596S` DC-DC, `L7805CV`, คาปาซิเตอร์ `1000µF` | แปลงแรงดันและรักษาเสถียรภาพภาคจ่ายไฟ |

---

## โปรโตคอลการสื่อสาร Serial (`115200 bps`, จบบรรทัดด้วย `\n`)

### คำสั่งจาก C# HMI → ESP32 (`TX`)

| คำสั่ง | การทำงาน |
| --- | --- |
| `CMD:START` | เปิดโหมดทำงานให้เครื่องเริ่มสแกนบาร์โค้ดและเดินสเต็ปสายพาน |
| `CMD:STOP` | หยุดสายพาน (`RELAY LOW`) และรีเซ็ตสเต็ปกลับเป็น `0` |
| `CMD:ESTOP` | หยุดฉุกเฉิน: ตัดสายพานและปิด Servo ทุกตัวกลับ `0°` ทันที (เช็กได้แม้ระหว่างกำลังหมุน) |
| `CMD:GATE,<1-4>` | หมุนเปิด Servo ประตูเป้าหมาย (`0° → 60°`) และตอบ `LOG:...` กลับ |
| `CMD:REJECT` | บันทึกพัสดุที่ไม่พบรหัสไปยังช่องคัดทิ้ง (`Gate 5`) |

### ข้อความจาก ESP32 → C# HMI (`RX`)

| ข้อความ | ความหมาย |
| --- | --- |
| `SYS:READY` | ESP32 บูตและพร้อมรับคำสั่งแล้ว |
| `SCAN:<barcode>` | สแกนเจอบาร์โค้ดใหม่ (ส่งให้ C# ไปเช็กใน MySQL) |
| `LOG:<barcode>,<gate>,<status>` | คัดแยกเสร็จสิ้น (`Sorted` สำหรับ `Gate 1–4`, `Rejected` สำหรับ `Gate 5`) |
| `ERR:IR_BLOCKED` | IR Sensor ถูกบังค้างเป็น `LOW` เกิน `8 วินาที` (กล่องติดหรือแสงรบกวน) |
| `ERR:ESTOP_TRIGGERED` | ยืนยันการหยุดฉุกเฉินเรียบร้อย |

---

## โครงสร้างฐานข้อมูล (`bc_rps_db`)

| ตาราง | หน้าที่ | คอลัมน์สำคัญ |
| --- | --- | --- |
| `parcels` | ข้อมูลหลักจับคู่รหัสบาร์โค้ดกับประตู | `id`, `barcode_data` (UNIQUE), `target_gate` (`1–4`), `region` |
| `sorting_logs` | ประวัติการคัดแยกพัสดุ (Traceability) | `id`, `parcel_id` (เป็น `NULL` ได้กรณี `UNKNOWN`), `barcode_data`, `gate_assigned` (`1–5`), `status` (`Sorted`/`Rejected`), `created_at` |
| `machine_logs` | บันทึก Serial `TX/RX` และ Alarm Log | `id`, `direction` (`TX`/`RX`/`SYS`), `event_type` (`CMD`/`SCAN`/`LOG`/`ERR`), `severity`, `payload`, `message`, `is_acked`, `acked_at`, `created_at` |
| `machine_status` | สถานะเครื่องจักรปัจจุบัน (แถวเดียว `id = 1`) | `id`, `state` (`RUNNING`/`IDLE`/`E-STOP`/`DISCONNECTED`), `com_port`, `baud_rate`, `remote_control_enabled`, `last_command`, `last_sync_at` |

### รหัสบาร์โค้ดตั้งต้น (Seed Data)

| รหัสบาร์โค้ด | ประตูเป้าหมาย | ภูมิภาค |
| --- | --- | --- |
| `TH-N-995` | Gate 1 | ภาคเหนือ (North) |
| `TH-C-201` | Gate 2 | ภาคกลาง (Central) |
| `TH-NE-705` | Gate 3 | ภาคอีสาน (Northeast) |
| `TH-S-442` | Gate 4 | ภาคใต้ (South) |
| รหัสอื่น ๆ / ไม่พบในฐานข้อมูล | Gate 5 | Reject |

---

## โครงสร้างโฟลเดอร์โปรเจกต์

```text
BC-RPS/
├── BC_RPS/                  # โปรแกรม C# .NET 10 WinForms HMI (SerialPort + MySqlConnector)
│   ├── BC_RPS.csproj
│   └── appsettings.json     # ค่าตั้งค่าเชื่อมต่อ MySQL (127.0.0.1:3306 / bc_rps_db)
├── CODE/
│   └── CODE.ino             # โค้ด ESP32 (Arduino IDE + USB Serial Protocol)
├── my-api/                  # Backend Node.js และหน้า Pastel Web Dashboard
│   ├── db.js
│   ├── server.js
│   ├── index.html
│   └── .env
└── docs/                    # เก็บภาพหน้าจอและแผนภาพระบบ
```

---

## วิธีติดตั้งและรันใช้งาน

### 1. สร้างฐานข้อมูล MySQL

1. เปิด **MySQL Workbench** (`Local instance MySQL80`, Port `3306`)
2. รันสคริปต์ SQL เพื่อสร้างฐานข้อมูล **`bc_rps_db`** พร้อมทั้ง 4 ตาราง และข้อมูลตั้งต้นใน `parcels` และ `machine_status`

### 2. อัปโหลดโค้ดลง ESP32

1. เปิดไฟล์ `CODE/CODE.ino` ใน **Arduino IDE**
2. ติดตั้งแพ็กเกจบอร์ด **`esp32` by Espressif Systems** และไลบรารี **`ESP32Servo`**
3. เลือก **Board:** `ESP32 Dev Module` และเลือก **COM Port** ที่เสียบอยู่ (เช่น `COM4`)
4. กด **Upload** แล้ว **ปิดแท็บ Serial Monitor ของ Arduino IDE** เพื่อไม่ให้แย่ง COM Port กับโปรแกรม C#

### 3. ตั้งค่าและรันโปรแกรม C# Desktop HMI

1. แก้รหัสผ่าน MySQL ในไฟล์ `BC_RPS/appsettings.json`:

   ```json
   "Host": "127.0.0.1",
   "Port": 3306,
   "Database": "bc_rps_db",
   "User": "root",
   "Password": "YOUR_MYSQL_PASSWORD"
   ```
2. รันใน PowerShell:

   ```powershell
   dotnet run --project BC_RPS/BC_RPS.csproj
   ```
3. เช็กป้าย **`MySQL: Connected`** → กด **Refresh** → เลือก COM Port (`115200 bps`) → กด **Connect Serial** → กด **START** ก่อนเริ่มสแกนพัสดุ

### 4. รัน Web Dashboard (เปิดคู่กันได้)

1. ตั้งค่าไฟล์ `my-api/.env` (`DB_HOST=127.0.0.1`, `DB_PORT=3306`, `DB_USER=root`, `DB_PASSWORD=...`, `DB_NAME=bc_rps_db`)
2. ติดตั้งแพ็กเกจและรันเซิร์ฟเวอร์:

   ```powershell
   cd my-api
   npm install
   node server.js
   ```
3. เปิดเบราว์เซอร์ที่ `http://127.0.0.1:3000`

---

## ผลการทดสอบ

จากการทดสอบคัดแยกพัสดุต้นแบบทั้งหมด 10 ครั้ง:

* **พัสดุที่มีบาร์โค้ดถูกต้อง (`TH-N-995`, `TH-C-201`, `TH-NE-705`, `TH-S-442`):** คัดแยกถูกต้อง **9 / 9 ครั้ง (100%)**
* **พัสดุที่อ่านไม่ได้/ไม่มีในระบบ (`UNKNOWN`):** ส่งเข้าช่อง Reject (`Gate 5`) ถูกต้อง **1 / 1 ครั้ง (100%)**
* **การซิงก์ข้อมูลแบบเรียลไทม์:** ตรวจสอบแล้วว่าข้อมูลไหลครบตั้งแต่ ESP32 → C# HMI → MySQL (`bc_rps_db`) → Web Dashboard

---

## ภาพหน้าจอ (Screenshots)

> นำภาพหน้าจอจริงมาวางในโฟลเดอร์ `docs/` แล้วอัปเดตชื่อไฟล์ตามต้องการ

* **หน้าจอ C# Desktop HMI (`BC_RPS`):** `docs/bcrps-hmi.png`
* **หน้าจอ Pastel Web Dashboard:** `docs/bcrps-web-dashboard.png`
* **โมเดลฮาร์ดแวร์ต้นแบบ:** `docs/bcrps-prototype.jpg`

---

## ปัญหาที่พบและการปรับปรุงเชิงวิศวกรรม

* **Wi-Fi หลุด/ข้อมูลตกหล่น → เปลี่ยนเป็น USB Serial:** เดิม ESP32 ยิง HTTP POST ผ่าน Wi-Fi ตรง ซึ่งเกิดความล่าช้าและข้อมูลหายเมื่อเครือข่ายหนาแน่น จึงปรับมาใช้โปรโตคอล USB Serial คุยกับ C# HMI ที่เสถียรกว่า
* **ปัญหาแรงดันไฟตก (Brownout):** การทำงานพร้อมกันของ DC Motor, Servo และ ESP32 ทำให้แรงดันไฟตก จึงแนะนำให้แยกแหล่งจ่ายไฟระหว่างภาคควบคุมและมอเตอร์
* **สัญญาณรบกวนของ IR Sensor:** แสงภายนอกอาจทำให้เซนเซอร์ค้างที่ `LOW` จึงเพิ่มตัวจับเวลา `8 วินาที` เพื่อส่ง **`ERR:IR_BLOCKED`** แจ้งเตือนครั้งเดียวต่อเหตุการณ์โดยไม่สแปม Log
* **การตอบสนองของปุ่ม Emergency Stop:** เพิ่มการตรวจ `Serial.available()` ภายในลูปหมุน Servo (`0° → 60°`) เพื่อให้ `CMD:ESTOP` หยุดเครื่องได้ทันทีไม่ต้องรอแขนปัดหมุนจบ
* **ปรับเลขประตู Reject ให้ตรงกันทั้งระบบ:** กำหนดให้ **`Gate 5`** เป็นช่อง Reject ตรงกันทั้งบน ESP32, C# HMI, ฐานข้อมูล MySQL และกราฟบน Web Dashboard

---

## ลิขสิทธิ์การใช้งาน (License)

โปรเจกต์เพื่อการศึกษาและการจัดทำพอร์ตโฟลิโอสำหรับสมัครฝึกงานด้านระบบอัตโนมัติในโรงงานอุตสาหกรรม