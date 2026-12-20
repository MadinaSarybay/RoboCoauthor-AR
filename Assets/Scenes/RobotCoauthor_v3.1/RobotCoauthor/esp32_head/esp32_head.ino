// Голова-персонаж на ESP32-S3: заготовка.
// Принимает от Python-моста UDP-пакеты (порт 4210) вида
//   {"look":"sheet","emotion":"happy","say":"say_hello","lang":"kz"}
// и поворачивает голову сервоприводами. Глаза-дисплеи и звук добавляются позже.
// Библиотека: ESP32Servo (Arduino IDE → Library Manager).
// В bridge/config.json: "head": {"enabled": true, "esp32_ip": "<IP из Serial Monitor>", "esp32_port": 4210}

#include <WiFi.h>
#include <WiFiUdp.h>
#include <ESP32Servo.h>

const char* WIFI_SSID = "RobotLab";      // ваша Wi-Fi сеть (та же, что у ноутбука и планшета)
const char* WIFI_PASS = "password";
const int   UDP_PORT  = 4210;
const int   PAN_PIN   = 4;   // поворот влево-вправо
const int   TILT_PIN  = 5;   // наклон вверх-вниз

WiFiUDP udp;
Servo pan, tilt;
char buf[256];

// Углы взгляда (подберите под свою конструкцию)
void lookAt(const String& target) {
  int p = 90, t = 90;                                   // "child": прямо на ребёнка
  if (target == "sheet") { p = 90;  t = 130; }          // вниз на лист
  else if (target == "sun")   { p = 70;  t = 125; }
  else if (target == "house") { p = 110; t = 125; }
  else if (target == "pen")   { p = 90;  t = 135; }
  pan.write(p); tilt.write(t);
}

String field(const String& json, const char* key) {
  String k = String("\"") + key + "\":\"";
  int i = json.indexOf(k);
  if (i < 0) return "";
  i += k.length();
  int j = json.indexOf('"', i);
  return j > i ? json.substring(i, j) : "";
}

void setup() {
  Serial.begin(115200);
  pan.attach(PAN_PIN); tilt.attach(TILT_PIN);
  lookAt("child");
  WiFi.begin(WIFI_SSID, WIFI_PASS);
  while (WiFi.status() != WL_CONNECTED) { delay(300); Serial.print("."); }
  Serial.print("\nIP головы: "); Serial.println(WiFi.localIP());
  udp.begin(UDP_PORT);
}

void loop() {
  int n = udp.parsePacket();
  if (n > 0) {
    int len = udp.read(buf, sizeof(buf) - 1);
    buf[len] = 0;
    String msg(buf);
    Serial.println(msg);
    lookAt(field(msg, "look"));
    // TODO: field(msg, "emotion") → картинка глаз на дисплеях; field(msg, "say") + "lang" → звук с SD/DFPlayer
  }
}
