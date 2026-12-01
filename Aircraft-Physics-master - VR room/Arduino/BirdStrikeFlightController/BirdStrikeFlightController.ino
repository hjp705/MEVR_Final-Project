// Bird Strike — Arduino UNO + two HW-504, Mode 2. Independent firmware.
const uint8_t LEFT_X = A0;
const uint8_t LEFT_Y = A1;
const uint8_t RIGHT_X = A2;
const uint8_t RIGHT_Y = A3;
const uint8_t LEFT_SWITCH = 2;
const uint8_t RIGHT_SWITCH = 3;
const unsigned long SEND_INTERVAL_MS = 20;
unsigned long lastSent = 0;

void setup() {
  pinMode(LEFT_SWITCH, INPUT_PULLUP);
  pinMode(RIGHT_SWITCH, INPUT_PULLUP);
  Serial.begin(115200);
}

void loop() {
  const unsigned long now = millis();
  if (now - lastSent < SEND_INTERVAL_MS) return;
  lastSent = now;
  const int lx = analogRead(LEFT_X);
  const int ly = analogRead(LEFT_Y);
  const int rx = analogRead(RIGHT_X);
  const int ry = analogRead(RIGHT_Y);
  Serial.print("RC:");
  Serial.print(lx); Serial.print(',');
  Serial.print(ly); Serial.print(',');
  Serial.print(rx); Serial.print(',');
  Serial.print(ry); Serial.print(',');
  Serial.print(digitalRead(LEFT_SWITCH) == LOW ? 1 : 0); Serial.print(',');
  Serial.println(digitalRead(RIGHT_SWITCH) == LOW ? 1 : 0);
}
