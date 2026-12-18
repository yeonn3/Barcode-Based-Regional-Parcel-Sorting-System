#include <ESP32Servo.h>
#include <HardwareSerial.h>

// =============================================
// ตั้งค่าส่วนที่ 1: Servo & Scanner
// =============================================
Servo servo1, servo2, servo3, servo4;
HardwareSerial ScannerSerial(2); // UART2 (RX = 16, TX = 17)

unsigned long servoStartTime[5] = {0, 0, 0, 0, 0};
bool isServoOpen[5] = {false, false, false, false, false};
const unsigned long SERVO_HOLD_TIME = 5000; // เปิดค้าง 5 วินาที

// =============================================
// ตั้งค่าส่วนที่ 2: Sensor & Relay (สเต็ปสายพาน)
// =============================================
const int SENSOR_PIN = 18;
const int RELAY_PIN = 19;

int relayStep = 0;
unsigned long stepStartTime = 0;

// ตรวจจับ IR Sensor ค้าง (Jam / แสงรบกวน)
unsigned long irLowStartTime = 0;
bool irBlockedReported = false;
const unsigned long IR_BLOCKED_LIMIT = 8000; // ค้างเกิน 8 วินาทีแจ้ง ERR

// =============================================
// สถานะระบบสำหรับคุยกับ C# HMI ผ่าน USB Serial
// =============================================
bool isMachineRunning = false;
String lastScannedBarcode = "UNKNOWN";

void setup() {
  Serial.begin(115200);
  Serial.setTimeout(50);

  // Setup Scanner (UART2)
  ScannerSerial.begin(9600, SERIAL_8N1, 16, 17);
  ScannerSerial.setTimeout(50);

  // Setup Servo
  ESP32PWM::allocateTimer(0);
  ESP32PWM::allocateTimer(1);
  ESP32PWM::allocateTimer(2);
  ESP32PWM::allocateTimer(3);

  servo1.setPeriodHertz(50);
  servo2.setPeriodHertz(50);
  servo3.setPeriodHertz(50);
  servo4.setPeriodHertz(50);

  servo1.attach(12, 500, 2400);
  servo2.attach(13, 500, 2400);
  servo3.attach(14, 500, 2400);
  servo4.attach(27, 500, 2400);

  closeAllServosImmediate();

  // Setup Sensor & Relay
  pinMode(SENSOR_PIN, INPUT_PULLUP);
  pinMode(RELAY_PIN, OUTPUT);
  digitalWrite(RELAY_PIN, LOW);

  delay(300);
  Serial.println("SYS:READY");
}

void loop() {
  // 1) รับคำสั่งจากโปรแกรม C# HMI ตลอดเวลา
  handleSerialCommands();

  // 2) ทำงานเฉพาะเมื่ออยู่ในสถานะ RUNNING
  if (isMachineRunning) {
    // อ่านบาร์โค้ดจาก MH-ET LIVE Scanner
    if (ScannerSerial.available()) {
      String barcodeData = ScannerSerial.readStringUntil('\n');
      barcodeData.trim();

      if (barcodeData.length() > 0) {
        lastScannedBarcode = barcodeData;
        Serial.print("SCAN:");
        Serial.println(barcodeData); // C# จะรับไปเช็กตาราง parcels แล้วตอบ CMD:GATE,x หรือ CMD:REJECT
      }
    }

    // ตรวจจับ IR Sensor และคุมรีเลย์แบบสเต็ป
    int sensorValue = digitalRead(SENSOR_PIN);

    if (sensorValue == LOW) {
      if (relayStep == 0) {
        startRelaySequence();
      }

      // เช็กว่าเซนเซอร์ค้างเกิน 8 วินาทีหรือไม่
      if (irLowStartTime == 0) {
        irLowStartTime = millis();
      } else if (!irBlockedReported && (millis() - irLowStartTime >= IR_BLOCKED_LIMIT)) {
        Serial.println("ERR:IR_BLOCKED");
        irBlockedReported = true;
      }
    } else {
      irLowStartTime = 0;
      irBlockedReported = false;
    }

    updateRelaySequence();
  }

  // 3) จัดการเวลาปิด Servo กลับ 0 องศา
  updateServos();

  delay(10);
}

// =============================================
// รับและตีความคำสั่งจาก C# (USB Serial)
// =============================================
void handleSerialCommands() {
  while (Serial.available()) {
    String cmd = Serial.readStringUntil('\n');
    cmd.trim();
    if (cmd.length() == 0) continue;

    if (cmd == "CMD:START") {
      isMachineRunning = true;
      Serial.println("LOG:SYSTEM,0,RUNNING");
    }
    else if (cmd == "CMD:STOP") {
      isMachineRunning = false;
      relayStep = 0;
      digitalWrite(RELAY_PIN, LOW);
      Serial.println("LOG:SYSTEM,0,STOPPED");
    }
    else if (cmd == "CMD:ESTOP") {
      triggerEmergencyStop();
    }
    else if (cmd.startsWith("CMD:GATE,")) {
      int gate = cmd.substring(9).toInt();
      if (gate >= 1 && gate <= 4) {
        openServoSmooth(gate);
        Serial.print("LOG:");
        Serial.print(lastScannedBarcode);
        Serial.print(",");
        Serial.print(gate);
        Serial.println(",Sorted");
      } else {
        Serial.print("ERR:INVALID_GATE_");
        Serial.println(gate);
      }
    }
    else if (cmd == "CMD:REJECT") {
      // Gate 5 = Reject (ตรงกับฐานข้อมูล bc_rps_db)
      Serial.print("LOG:");
      Serial.print(lastScannedBarcode);
      Serial.println(",5,Rejected");
    }
  }
}

void triggerEmergencyStop() {
  isMachineRunning = false;
  relayStep = 0;
  digitalWrite(RELAY_PIN, LOW);
  closeAllServosImmediate();
  Serial.println("ERR:ESTOP_TRIGGERED");
}

Servo* getServoByGate(int gate) {
  if (gate == 1) return &servo1;
  if (gate == 2) return &servo2;
  if (gate == 3) return &servo3;
  if (gate == 4) return &servo4;
  return nullptr;
}

void closeAllServosImmediate() {
  servo1.write(0);
  servo2.write(0);
  servo3.write(0);
  servo4.write(0);
  for (int i = 1; i <= 4; i++) {
    isServoOpen[i] = false;
  }
}

// =============================================
// เปิด Servo แบบนุ่มนวล (0 -> 60 องศา) พร้อมรองรับ E-STOP กลางทาง
// =============================================
void openServoSmooth(int gate) {
  Servo* targetServo = getServoByGate(gate);
  if (targetServo == nullptr) return;

  for (int pos = 0; pos <= 60; pos += 1) {
    if (Serial.available()) {
      String urgent = Serial.readStringUntil('\n');
      urgent.trim();
      if (urgent == "CMD:ESTOP") {
        triggerEmergencyStop();
        return;
      }
    }
    targetServo->write(pos);
    delay(20);
  }

  servoStartTime[gate] = millis();
  isServoOpen[gate] = true;
}

// =============================================
// ครบ 5 วินาที ค่อยๆ ปิด Servo (60 -> 0 องศา)
// =============================================
void updateServos() {
  for (int i = 1; i <= 4; i++) {
    if (isServoOpen[i] && (millis() - servoStartTime[i] >= SERVO_HOLD_TIME)) {
      Servo* targetServo = getServoByGate(i);
      if (targetServo != nullptr) {
        for (int pos = 60; pos >= 0; pos -= 1) {
          targetServo->write(pos);
          delay(20);
        }
      }
      isServoOpen[i] = false;
    }
  }
}

// =============================================
// จัดการ Relay แบบสเต็ป (1s OFF -> 1s ON -> 3s OFF -> 5s ON)
// =============================================
void startRelaySequence() {
  if (relayStep == 0) {
    relayStep = 1;
    stepStartTime = millis();
    digitalWrite(RELAY_PIN, LOW);
  }
}

void updateRelaySequence() {
  if (relayStep == 1 && (millis() - stepStartTime >= 1000)) {
    relayStep = 2;
    stepStartTime = millis();
    digitalWrite(RELAY_PIN, HIGH);
  }
  else if (relayStep == 2 && (millis() - stepStartTime >= 1000)) {
    relayStep = 3;
    stepStartTime = millis();
    digitalWrite(RELAY_PIN, LOW);
  }
  else if (relayStep == 3 && (millis() - stepStartTime >= 3000)) {
    relayStep = 4;
    stepStartTime = millis();
    digitalWrite(RELAY_PIN, HIGH);
  }
  else if (relayStep == 4 && (millis() - stepStartTime >= 5000)) {
    relayStep = 0;
    digitalWrite(RELAY_PIN, LOW);
  }
}
