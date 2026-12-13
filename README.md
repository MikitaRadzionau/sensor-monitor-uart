# Актуальный исходный код проекта «Мониторинг DHT22 по UART»

Копия актуальных файлов проекта (оригиналы не изменялись). Источник: `..\SensorMonitor2\SensorMonitor2\`.

## Структура

```
newCode
├── Arduino
│   └── SensorMonitor
│       └── SensorMonitor.ino      скетч Arduino Nano: опрос DHT22, вывод "T,H" в Serial 9600 8N1
└── CSharp_WinForms
    ├── SensorMonitor2.sln         решение Visual Studio (путь к проекту исправлен под эту папку)
    ├── SensorMonitor2.csproj      проект .NET Framework 4.7.2, WinForms
    ├── Program.cs                 точка входа приложения
    ├── Form1.cs                   вся логика: COM-порт, парсинг, график, очистка, экспорт CSV
    ├── Form1.Designer.cs          описание элементов интерфейса
    ├── Form1.resx                 ресурсы формы
    ├── App.config                 конфигурация приложения
    └── Properties                 AssemblyInfo, ресурсы, настройки
```

## Сборка и запуск

### 1. Прошивка Arduino

1. Установить Arduino IDE.
2. Установить библиотеки: «DHT sensor library» (Adafruit) и «Adafruit Unified Sensor» (менеджер библиотек).
3. Открыть `Arduino\SensorMonitor\SensorMonitor.ino`, выбрать плату Arduino Nano и нужный COM-порт.
4. Загрузить скетч. Подключение DHT22: VCC → 5 В, GND → GND, DATA → D2.

### 2. Приложение C#/WinForms

1. Открыть `CSharp_WinForms\SensorMonitor2.sln` в Visual Studio 2022 (или `SensorMonitor2.csproj`).
2. Собрать решение (F6) и запустить (F5).
3. Выбрать COM-порт Arduino и нажать «Подключить».
4. «Очистить графики» — сброс буфера без разрыва соединения; «Экспорт данных» — сохранение CSV (`Date;Time;Temperature_C;Humidity_%`, `;`, UTF-8 BOM).
5. Наведение курсора на график показывает время и значения ближайшей точки (кроссхэйр).

Сборка из командной строки:

```
msbuild SensorMonitor2.sln /p:Configuration=Release "/p:Platform=Any CPU"
```

Требуется .NET Framework 4.7.2 (входит в Windows 10/11) и Visual Studio с рабочей нагрузкой «Разработка классических приложений .NET».
