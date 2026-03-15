constexpr uint8_t PRESSURE_PIN = A0;
constexpr uint8_t RELAY_PIN = 8;
constexpr bool RELAY_ACTIVE_LOW = false;
constexpr uint32_t SAMPLE_INTERVAL_MS = 50;
constexpr uint32_t TELEMETRY_INTERVAL_MS = 100;
constexpr uint32_t HEARTBEAT_TIMEOUT_MS = 2000;
constexpr uint8_t MOVING_AVERAGE_SAMPLES = 4;

const char* FIRMWARE_VERSION = "1.0.0";

int sampleBuffer[MOVING_AVERAGE_SAMPLES] = { 0 };
uint8_t sampleIndex = 0;
uint8_t sampleCount = 0;
int averagedRawAdc = 0;
bool valveOpen = false;
uint32_t lastSampleMs = 0;
uint32_t lastTelemetryMs = 0;
uint32_t lastHeartbeatMs = 0;
char commandBuffer[64] = { 0 };
uint8_t commandLength = 0;

void setValveOpen(bool openValve)
{
  valveOpen = openValve;
  const bool relayEnergized = openValve;
  const uint8_t relayLevel = RELAY_ACTIVE_LOW
    ? (relayEnergized ? LOW : HIGH)
    : (relayEnergized ? HIGH : LOW);

  digitalWrite(RELAY_PIN, relayLevel);
}

bool isRelayEnergized()
{
  const int relayPinState = digitalRead(RELAY_PIN);
  return RELAY_ACTIVE_LOW ? relayPinState == LOW : relayPinState == HIGH;
}

float rawToVolts(int rawAdc)
{
  const int clampedRaw = constrain(rawAdc, 0, 1023);
  return clampedRaw * (5.0f / 1023.0f);
}

float voltsToBar(float volts)
{
  const float clampedVolts = constrain(volts, 0.0f, 5.0f);
  return clampedVolts * 2.0f;
}

void publishHello()
{
  Serial.print(F("HELLO,PressureValveController,"));
  Serial.print(FIRMWARE_VERSION);
  Serial.println(F(",UNO"));
}

void publishError(const __FlashStringHelper* message)
{
  Serial.print(F("ERR,"));
  Serial.println(message);
}

void publishTelemetry(uint32_t now)
{
  const float volts = rawToVolts(averagedRawAdc);
  const float pressureBar = voltsToBar(volts);

  Serial.print(F("TEL,"));
  Serial.print(now);
  Serial.print(',');
  Serial.print(averagedRawAdc);
  Serial.print(',');
  Serial.print(volts, 3);
  Serial.print(',');
  Serial.print(pressureBar, 3);
  Serial.print(',');
  Serial.print(valveOpen ? 1 : 0);
  Serial.print(',');
  Serial.println(isRelayEnergized() ? 1 : 0);
}

void updateMovingAverage()
{
  const int rawAdc = analogRead(PRESSURE_PIN);
  sampleBuffer[sampleIndex] = rawAdc;
  sampleIndex = (sampleIndex + 1) % MOVING_AVERAGE_SAMPLES;

  if (sampleCount < MOVING_AVERAGE_SAMPLES)
  {
    sampleCount++;
  }

  long sum = 0;
  for (uint8_t index = 0; index < sampleCount; index++)
  {
    sum += sampleBuffer[index];
  }

  averagedRawAdc = static_cast<int>(sum / sampleCount);
}

void acknowledgeValveState(const __FlashStringHelper* command)
{
  Serial.print(F("ACK,VALVE,"));
  Serial.println(command);
}

void handleCommand(const char* command, uint32_t now)
{
  if (strcmp(command, "IDENTIFY") == 0)
  {
    lastHeartbeatMs = now;
    publishHello();
    return;
  }

  if (strcmp(command, "PING") == 0)
  {
    lastHeartbeatMs = now;
    return;
  }

  if (strcmp(command, "VALVE,OPEN") == 0)
  {
    lastHeartbeatMs = now;
    setValveOpen(true);
    acknowledgeValveState(F("OPEN"));
    return;
  }

  if (strcmp(command, "VALVE,CLOSE") == 0)
  {
    lastHeartbeatMs = now;
    setValveOpen(false);
    acknowledgeValveState(F("CLOSE"));
    return;
  }

  if (strcmp(command, "VALVE,SAFE_OFF") == 0)
  {
    lastHeartbeatMs = now;
    setValveOpen(false);
    acknowledgeValveState(F("SAFE_OFF"));
    return;
  }

  publishError(F("UNKNOWN_COMMAND"));
}

void readSerial(uint32_t now)
{
  while (Serial.available() > 0)
  {
    const char incoming = static_cast<char>(Serial.read());

    if (incoming == '\r')
    {
      continue;
    }

    if (incoming == '\n')
    {
      commandBuffer[commandLength] = '\0';
      if (commandLength > 0)
      {
        handleCommand(commandBuffer, now);
      }

      commandLength = 0;
      continue;
    }

    if (commandLength >= sizeof(commandBuffer) - 1)
    {
      commandLength = 0;
      publishError(F("COMMAND_TOO_LONG"));
      continue;
    }

    commandBuffer[commandLength++] = incoming;
  }
}

void enforceHeartbeat(uint32_t now)
{
  if (valveOpen && static_cast<uint32_t>(now - lastHeartbeatMs) > HEARTBEAT_TIMEOUT_MS)
  {
    setValveOpen(false);
    acknowledgeValveState(F("SAFE_OFF"));
  }
}

void setup()
{
  pinMode(RELAY_PIN, OUTPUT);
  setValveOpen(false);
  analogReference(DEFAULT);

  Serial.begin(115200);
  while (!Serial && millis() < 1500)
  {
    delay(10);
  }

  lastHeartbeatMs = millis();
  publishHello();
}

void loop()
{
  const uint32_t now = millis();

  readSerial(now);

  if (static_cast<uint32_t>(now - lastSampleMs) >= SAMPLE_INTERVAL_MS)
  {
    lastSampleMs = now;
    updateMovingAverage();
  }

  if (static_cast<uint32_t>(now - lastTelemetryMs) >= TELEMETRY_INTERVAL_MS)
  {
    lastTelemetryMs = now;
    publishTelemetry(now);
  }

  enforceHeartbeat(now);
}
