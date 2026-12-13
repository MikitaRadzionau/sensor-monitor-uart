#include "DHT.h"

#define DHTPIN 2        // Пин D2
#define DHTTYPE DHT22   // Указываем, что у нас DHT22

DHT dht(DHTPIN, DHTTYPE);

void setup() {
  Serial.begin(9600);   // Скорость COM-порта: 9600, 8 бит, без чётности, 1 стоп-бит
  dht.begin();
}

void loop() {
  delay(2000);          // Пауза не меньше времени преобразования DHT22

  float t = dht.readTemperature();
  float h = dht.readHumidity();

  // Проверка на ошибки чтения
  if (isnan(t) || isnan(h)) {
    Serial.println("ERROR");
  } else {
    // Формат строки: "Температура,Влажность"
    Serial.print(t, 2);
    Serial.print(',');
    Serial.println(h, 2);
  }
}
