# BC-RPS: สรุปโปรเจกต์ คู่มือเปิดใช้งาน และเตรียมสัมภาษณ์

**ชื่อเต็ม:** Barcode-Based Regional Parcel Sorting System\
**Tech Stack:** C# (`.NET 10 WinForms`), `System.IO.Ports` (UART Serial `115200 bps`), `MySqlConnector`, ESP32 (C++/Arduino, `ESP32Servo`, `HardwareSerial` UART2 `9600 bps`), MySQL 8.0 (`bc_rps_db`), Node.js + Express + Socket.io

---

## 1. ข้อความสำหรับใส่ในเรซูเม่

### ภาษาอังกฤษ (EN)

**BC-RPS: Barcode-Based Regional Parcel Sorting System** | *C# (.NET 10 WinForms), ESP32 (C++), UART Serial, MySQL, Node.js*

* Upgraded a 4-chute conveyor sorting prototype from Wi-Fi HTTP to a **PC-based C# HMI** over **USB Serial (`115200 bps`)** with a custom text protocol (`CMD:*`, `SCAN:*`, `LOG:*`, `ERR:*`) and thread-safe UI logging (`BeginInvoke`).
* Integrated **MySQL (`bc_rps_db`)** for real-time barcode routing, sorting traceability, and a live Node.js/Socket.io monitoring dashboard; achieved **100% accuracy** across 10 test runs (9/9 valid sorts, 1/1 `UNKNOWN` routed to Reject `Gate 5`).
* Added industrial safety features including **mid-sweep Emergency Stop (`CMD:ESTOP`)** and an `8s` IR-sensor jam watchdog (`ERR:IR_BLOCKED`).

### ภาษาไทย (TH)

**ระบบคัดแยกพัสดุตามภูมิภาคด้วยบาร์โค้ดอัตโนมัติ (BC-RPS)** | *C# (.NET 10 WinForms), ESP32, UART Serial, MySQL, Node.js*

* พัฒนาหน้าจอควบคุม **C# Desktop HMI** เชื่อมต่อกับ **ESP32** ผ่าน **USB Serial (`115200 bps`)** แทนการส่ง Wi-Fi HTTP เดิม พร้อมออกแบบโปรโตคอลรับ-ส่งคำสั่ง (`CMD:*`, `SCAN:*`, `LOG:*`, `ERR:*`) และอัปเดตหน้าจอแบบไม่ค้างด้วย `BeginInvoke`
* เชื่อมต่อฐานข้อมูล **MySQL (`bc_rps_db`)** และ **Web Dashboard (Node.js/Socket.io)** เพื่อบันทึกและติดตามผลแบบเรียลไทม์ คัดแยกพัสดุถูกต้อง **9/9 ครั้ง (100%)** และคัดแยกบาร์โค้ดที่ไม่รู้จักไปช่อง Reject (`Gate 5`) ได้ **1/1 ครั้ง (100%)**
* เพิ่มระบบความปลอดภัย **E-STOP** ที่ตัดการทำงานได้แม้อยู่ระหว่างหมุน Servo และตัวตรวจจับเซนเซอร์ค้างเกิน 8 วินาที (`ERR:IR_BLOCKED`)

---

## 2. สรุปวิธีเปิดใช้งานจริง (Launch Cheat Sheet)

### เตรียมก่อนรัน

1. ตรวจสอบว่า **MySQL80** เปิดทำงานอยู่ (`127.0.0.1:3306`, ฐานข้อมูล `bc_rps_db`)
2. เสียบสาย USB ของ **ESP32** (ที่อัปโหลด `CODE/CODE.ino` แล้ว)
3. **ปิดแท็บ Serial Monitor ใน Arduino IDE** ก่อนเสมอ เพื่อไม่ให้แย่งพอร์ต `COM4`

### หน้าต่าง PowerShell ที่ 1 — เปิด Web Dashboard

```powershell
cd C:\Users\Rinrada\Desktop\my-api
node server.js
```

เปิดเบราว์เซอร์ไปที่ **`http://127.0.0.1:3000`**

### หน้าต่าง PowerShell ที่ 2 — เปิด C# Desktop HMI

```powershell
dotnet run --project C:\Users\Rinrada\Desktop\BC_RPS\BC_RPS.csproj
```

1. ตรวจสอบป้าย **`● MySQL: Connected`** (สีเขียว)
2. กดปุ่ม **`Refresh`** → เลือก **`COM4`** (Baud Rate **`115200`**) → กด **`Connect Serial`**
3. **กดปุ่ม `START` (สีเขียว)** ก่อนเริ่มยิงสแกนบาร์โค้ด

### บาร์โค้ดสำหรับทดสอบ

| บาร์โค้ด | ประตูเป้าหมาย | ภูมิภาค / สถานะ |
| --- | --- | --- |
| `TH-N-995` | Gate 1 | North (`Sorted`) |
| `TH-C-201` | Gate 2 | Central (`Sorted`) |
| `TH-NE-705` | Gate 3 | Northeast (`Sorted`) |
| `TH-S-442` | Gate 4 | South (`Sorted`) |
| รหัสอื่น ๆ / `UNKNOWN` | Gate 5 | Reject (`Rejected`) |

### วิธีปิดโปรแกรม

* ปิดหน้าต่าง **C# HMI (`BC_RPS`)**
* กด **`Ctrl + C`** ในหน้าต่าง PowerShell ของ `node server.js`

---

## 3. สคริปต์นำเสนอตอนสัมภาษณ์ (45–60 วินาที)

> *"โปรเจกต์ **BC-RPS** เป็นระบบคัดแยกพัสดุตามภูมิภาค 4 ช่องทางครับ เดิมใช้ **ESP32** ส่งข้อมูลผ่าน **Wi-Fi HTTP** แต่เจอปัญหาเรื่อง Wi-Fi หลุดแล้วข้อมูลตกหล่น จึงปรับสถาปัตยกรรมใหม่ให้เหมือนงานโรงงานจริง คือให้ **ESP32 (C++)** ทำหน้าที่คุมฮาร์ดแวร์อย่าง IR Sensor, รีเลย์สายพาน และ Servo แบบ Real-time แล้วสื่อสารผ่าน **USB Serial (`115200 bps`)** ด้วยโปรโตคอลที่ออกแบบเอง (`CMD:*`, `SCAN:*`, `LOG:*`, `ERR:*`) กับหน้าจอ **C# Desktop HMI** เพื่อตัดสินใจเลือกประตู บันทึกประวัติลง **MySQL (`bc_rps_db`)** และส่งต่อขึ้น **Web Dashboard (Node.js/Socket.io)** แบบเรียลไทม์ครับ"*

---

## 4. ข้อมูลทางเทคนิคและปัญหาที่แก้จริง (เตรียมตอบคำถาม)

* **การแยกชั้น C++ และ C#:** C++ บน ESP32 เหมาะกับงานคุมฮาร์ดแวร์และจับจังหวะ Servo ส่วน C# บน PC เหมาะกับหน้าจอ HMI, จัดการฐานข้อมูล และไม่ทำให้ระบบค้างด้วย `DataReceived` + `BeginInvoke`
* **Serial Protocol ที่ออกแบบ:**
  * `C# → ESP32`: `CMD:START`, `CMD:STOP`, `CMD:ESTOP`, `CMD:GATE,<1-4>`, `CMD:REJECT`
  * `ESP32 → C#`: `SYS:READY`, `SCAN:<barcode>`, `LOG:<barcode>,<gate>,<status>`, `ERR:IR_BLOCKED`, `ERR:ESTOP_TRIGGERED`
* **ปัญหาหน้างานที่แก้ได้:**
  1. **Wi-Fi ไม่เสถียร** → ย้ายมาใช้ USB Serial ผ่าน C# HMI แทน
  2. **แรงดันไฟตก (Brownout)** → วิเคราะห์สาเหตุจากการทำงานพร้อมกันของ DC Motor/Servo/ESP32 และเสนอแยกภาคจ่ายไฟ
  3. **IR Sensor ค้างจากแสงรบกวน** → เพิ่ม Watchdog จับ `LOW` ต่อเนื่องเกิน `8 วินาที` ส่ง **`ERR:IR_BLOCKED`** ครั้งเดียวต่อเหตุการณ์
  4. **E-STOP ตอบสนองช้า** → เพิ่มการเช็ก `Serial.available()` สำหรับ `CMD:ESTOP` ภายในลูปหมุน Servo (`0° → 60°`)
  5. **ฐานข้อมูลไม่ตรงกัน** → ปรับชื่อคอลัมน์ใน `machine_status` (`state` แทน `status`) และกำหนดช่อง Reject เป็น **`Gate 5`** ตรงกันทั้งระบบ