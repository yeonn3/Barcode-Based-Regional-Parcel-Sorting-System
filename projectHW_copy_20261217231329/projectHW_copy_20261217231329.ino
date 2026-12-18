#include <WiFi.h>
#include <HTTPClient.h>
#include <ArduinoJson.h> 
#include <ESP32Servo.h>
#include <HardwareSerial.h>

// =============================================
// ตั้งค่า WiFi และ Server
// =============================================
const char* ssid = "N";           
const char* password = "0937764085";   
const char* serverUrl = "http://10.96.143.126:3000/api/check-parcel"; 

// =============================================
// ตั้งค่าส่วนที่ 1: Servo & Scanner
// =============================================
Servo servo1, servo2, servo3, servo4;
HardwareSerial ScannerSerial(2); // ใช้ UART2 (ขา 16 เป็น RX, ขา 17 เป็น TX)

unsigned long servoStartTime[5] = {0, 0, 0, 0, 0}; 
bool isServoOpen[5] = {false, false, false, false, false};
const unsigned long SERVO_HOLD_TIME = 5000; // เวลาเปิดค้างไว้ 5 วินาที

// =============================================
// ตั้งค่าส่วนที่ 2: Sensor & Relay (ระบบสเต็ปสายพาน)
// =============================================
const int SENSOR_PIN = 18; 
const int RELAY_PIN = 19;

int relayStep = 0;              
unsigned long stepStartTime = 0; 

void setup() {
  Serial.begin(115200);
  delay(1000);
  
  // ---------------------------------------------
  // เชื่อมต่อ WiFi
  // ---------------------------------------------
  WiFi.begin(ssid, password);
  Serial.print("Connecting to WiFi");
  while (WiFi.status() != WL_CONNECTED) {
    delay(500);
    Serial.print(".");
  }
  Serial.println("\n[✓] WiFi Connected!");
  Serial.print("IP Address: ");
  Serial.println(WiFi.localIP());

  // ---------------------------------------------
  // Setup สแกนเนอร์และเซอร์โว
  // ---------------------------------------------
  ScannerSerial.begin(9600, SERIAL_8N1, 16, 17);
  ScannerSerial.setTimeout(50); 
  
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
  
  // ปิดเซอร์โวทุกตัวไว้ที่ 0 องศา
  servo1.write(0);
  servo2.write(0);
  servo3.write(0);
  servo4.write(0);
  
  // ---------------------------------------------
  // Setup เซนเซอร์และรีเลย์
  // ---------------------------------------------
  pinMode(SENSOR_PIN, INPUT_PULLUP);
  pinMode(RELAY_PIN, OUTPUT);
  digitalWrite(RELAY_PIN, LOW); 

  Serial.println("System Ready - Direct Send to DB (No Filter) & Smooth Servo (60°) Active...");
}

void loop() {
  // =============================================
  // การทำงานส่วนที่ 1: ตรวจจับบาร์โค้ดแล้วส่งตรงไปเช็ค DB ทันที
  // =============================================
  if (ScannerSerial.available()) {
    String barcodeData = ScannerSerial.readStringUntil('\n'); 
    barcodeData.trim(); // ตัดช่องว่างส่วนเกินออก
    
    if (barcodeData.length() > 0) {
      Serial.print("\n[Barcode Scanned]: ");
      Serial.println(barcodeData);
      
      // ส่งข้อมูลดิบทั้งหมดไปเช็คที่ Database ผ่าน HTTP POST ทันที
      if (WiFi.status() == WL_CONNECTED) {
        HTTPClient http;
        http.begin(serverUrl);
        http.addHeader("Content-Type", "application/json"); 

        String jsonPayload = "{\"barcode\":\"" + barcodeData + "\"}";
        
        int httpResponseCode = http.POST(jsonPayload); 
        
        if (httpResponseCode > 0) {
          String response = http.getString();
          
          DynamicJsonDocument doc(1024);
          DeserializationError error = deserializeJson(doc, response);
          
          if (!error) {
            int gate = doc["gate"]; 
            Serial.print("Server Assigned Gate: ");
            Serial.println(gate);
            
            // ถ้ารหัสอยู่ในฐานข้อมูลและได้เลข Gate ระหว่าง 1-4 ให้เปิดเซอร์โวช่องนั้น
            if (gate >= 1 && gate <= 4) {
              openServoSmooth(gate);
            } else if (gate == 0) {
              Serial.println("[Reject] Barcode not found in Database. (Logged as error on dashboard)");
            } else {
              Serial.println("Unknown Gate received.");
            }
          } else {
            Serial.println(">>> [ERROR] Parse JSON ไม่ผ่าน!");
          }
        } else {
          Serial.print("Error sending POST Request. Code: ");
          Serial.println(httpResponseCode);
        }
        http.end(); 
      } else {
        Serial.println("Error: WiFi Disconnected!");
      }
    }
  }

  // =============================================
  // การทำงานส่วนที่ 2: เซนเซอร์คุมรีเลย์แบบ "สเต็ป"
  // =============================================
  int sensorValue = digitalRead(SENSOR_PIN);
  
  if (sensorValue == LOW && relayStep == 0) {
    startRelaySequence();
  }

  updateRelaySequence();
  updateServos();

  delay(10); 
}

// =============================================
// ฟังก์ชันเปิด Servo แบบค่อยๆ ขยับไปที่ 60 องศาอย่างช้าๆ
// =============================================
void openServoSmooth(int gate) {
  Serial.print(">>> กำลังค่อยๆ เปิด Servo ช่องที่ "); Serial.println(gate);
  
  Servo* targetServo = nullptr;
  if (gate == 1) targetServo = &servo1;
  else if (gate == 2) targetServo = &servo2;
  else if (gate == 3) targetServo = &servo3;
  else if (gate == 4) targetServo = &servo4;

  if (targetServo != nullptr) {
    // วนลูปจาก 0 ไป 60 องศา ทีละ 1 องศา
    for (int pos = 0; pos <= 60; pos += 1) {
      targetServo->write(pos);
      delay(20); // ปรับความเร็วได้ (เลขมาก = ยิ่งหมุนช้าและนุ่มนวลขึ้น)
    }
  }
  
  servoStartTime[gate] = millis();
  isServoOpen[gate] = true;
}

// =============================================
// ฟังก์ชันจัดการ Servo (ครบ 5 วิ ค่อยๆ ปิดกลับ 0 องศา)
// =============================================
void updateServos() {
  for (int i = 1; i <= 4; i++) {
    if (isServoOpen[i]) {
      if (millis() - servoStartTime[i] >= SERVO_HOLD_TIME) {
        Serial.print(">>> ครบ 5 วิ -> ปิด Servo ช่องที่ "); Serial.println(i);
        
        Servo* targetServo = nullptr;
        if (i == 1) targetServo = &servo1;
        else if (i == 2) targetServo = &servo2;
        else if (i == 3) targetServo = &servo3;
        else if (i == 4) targetServo = &servo4;

        if (targetServo != nullptr) {
          // วนลูปจาก 60 กลับไป 0 องศาอย่างนุ่มนวล
          for (int pos = 60; pos >= 0; pos -= 1) {
            targetServo->write(pos);
            delay(20);
          }
        }
        
        isServoOpen[i] = false; 
      }
    }
  }
}

// =============================================
// ฟังก์ชันจัดการ Relay แบบสเต็ป
// =============================================
void startRelaySequence() {
  if (relayStep == 0) { 
    relayStep = 1;
    stepStartTime = millis();
    Serial.println(">>> ตรวจพบวัตถุ! สเต็ป 1: หน่วงเวลา 1 วินาที (OFF)");
    digitalWrite(RELAY_PIN, LOW); 
  }
}

void updateRelaySequence() {
  if (relayStep == 1) {
    if (millis() - stepStartTime >= 1000) {
      relayStep = 2;              
      stepStartTime = millis();   
      Serial.println(">>> สเต็ป 2: รีเลย์เริ่มทำงาน (ON) 1 วินาที");
      digitalWrite(RELAY_PIN, HIGH); 
    }
  }
  else if (relayStep == 2) {
    if (millis() - stepStartTime >= 1000) {
      relayStep = 3;              
      stepStartTime = millis();
      Serial.println(">>> สเต็ป 3: รีเลย์หยุด (OFF) 3 วินาที");
      digitalWrite(RELAY_PIN, LOW); 
    }
  }
  else if (relayStep == 3) {
    if (millis() - stepStartTime >= 3000) {
      relayStep = 4;              
      stepStartTime = millis();
      Serial.println(">>> สเต็ป 4: รีเลย์ทำงานต่อ (ON) 5 วินาที");
      digitalWrite(RELAY_PIN, HIGH); 
    }
  }
  else if (relayStep == 4) {
    if (millis() - stepStartTime >= 5000) {
      relayStep = 0;              
      Serial.println(">>> จบการทำงานสเต็ปสายพาน -> รอวัตถุชิ้นใหม่");
      digitalWrite(RELAY_PIN, LOW); 
    }
  }
}