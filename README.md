<div align="center">

# ⌨️ Keyboard Manager

**Нативное Windows-приложение для тестирования клавиатуры и переназначения клавиш без изменения реестра — с ультралёгким фоновым NativeAOT-движком**  
**Native Windows application for keyboard testing and low-level key remapping without modifying the Registry — powered by an ultra-light NativeAOT background engine**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4?logo=windows&logoColor=white)](https://github.com/kulykp47/keyboard_manager/releases/latest)
[![.NET](https://img.shields.io/badge/.NET-10.0%20NativeAOT%20%2B%20WPF-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![UI](https://img.shields.io/badge/UI-WPF--UI%20Fluent%20%2F%20Mica-00A4EF)](https://github.com/lepoco/wpfui)
[![Release](https://img.shields.io/github/v/release/kulykp47/keyboard_manager?color=2ea043&label=Release)](https://github.com/kulykp47/keyboard_manager/releases/latest)

[🇷🇺 Русский](#-русский) • [🇬🇧 English](#-english) • [⬇️ Скачать / Download](https://github.com/kulykp47/keyboard_manager/releases/latest)

</div>

---

## 🇷🇺 Русский

**Keyboard Manager** разделён на **два независимых процесса**, чтобы в фоновом режиме потреблять минимум оперативной памяти (**~5–15 МБ ОЗУ**, а закрытый интерфейс настроек занимает **0 МБ**):

1. **`BackgroundEngine.exe`** *(C# .NET 10, `PublishAot=true`, без WPF и WinForms)* — нативный фоновый процесс, добавляемый в автозапуск Windows. Содержит только:
   - низкоуровневый хук **`WH_KEYBOARD_LL`** + **`SendInput`** (Win32 API / P/Invoke, без изменения реестра);
   - скрытое окно и цикл сообщений Win32;
   - иконку в системном трее через **`Shell_NotifyIconW`** (контекстное меню: **«Открыть настройки»**, **«Пауза»**, **«Выход»** + автовосстановление при перезапуске Проводника);
   - чтение `config.json` через **System.Text.Json Source Generator** (100% NativeAOT) и **`FileSystemWatcher`** для мгновенного применения сохранённых правил;
   - сервер **Named Pipe** для временной паузы из окна тестирования.
2. **`SettingsUI.exe`** *(WPF .NET 10 + WPF-UI Fluent / Mica)* — современное окно настроек и тестера клавиатуры в стиле Windows 11. Запускается из меню трея или вручную; при закрытии окна полностью завершает свой процесс (**0 МБ в фоне**), пока `BackgroundEngine.exe` продолжает работать.

### ⬇️ Скачать готовый релиз

Скачайте архив на странице **[Releases](https://github.com/kulykp47/keyboard_manager/releases/latest)** и распакуйте оба файла (`BackgroundEngine.exe` + `SettingsUI.exe`) в одну папку:
- **`KeyboardManager-win-x64-standalone.zip`** — автономный комплект (NativeAOT `BackgroundEngine.exe` + self-contained `SettingsUI.exe`, не требует .NET 10).
- **`KeyboardManager-win-x64.zip`** — компактный комплект (NativeAOT `BackgroundEngine.exe` + `SettingsUI.exe`, требует [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).

### ✨ Возможности

#### 1. Вкладка «Проверка» (Тестер клавиатуры)
- Полноразмерная 104-клавишная виртуальная клавиатура с отображением русской и английской раскладок.
- Переключатель **«Пауза ремапов при проверке»** — автоматически ставит `BackgroundEngine.exe` на временную паузу через Named Pipe, чтобы проверять чистые физические клавиши без срабатывания переназначений (при уходе со вкладки или закрытии окна переназначения мгновенно возобновляются).
- Индикация состояния клавиш: **нейтральная** (не проверена), **синяя** (удерживается), **зелёная** (работает).
- Телеметрия в реальном времени (последняя клавиша, VK-код, скан-код, счётчик проверенных клавиш) и кнопка **«Сбросить»**.

#### 2. Вкладка «Переназначение»
- Список правил в формате **`Клавишу [выпадающий список] поменять на [выпадающий список]`** с индивидуальным переключателем активности и удалением.
- Безопасный обмен клавиш местами (например, `Tab ↔ Left Shift`) без зацикливания и «залипания» модификаторов.
- Пункты выпадающего списка:
  - **Выключить** — полное подавление клавиши.
  - **Команда** — мини-окно выбора действия: смена языка ввода, **новая кнопка (`F13`–`F24`)** для биндов в играх/Discord/OBS, управление окнами (свернуть, развернуть/восстановить, закрыть, поверх всех окон), буфер обмена (копировать, вставить, вырезать, выделить всё, отменить, повторить), мультимедиа и системные команды.
  - **Выбрать клавишу** — окно «Нажмите на нужную клавишу» с кнопками «Принять» (активируется после нажатия) и «Выйти»; выбор обновляется на последнюю нажатую клавишу.
  - **Выбрать клавишу мышью** — виртуальная клавиатура для выбора клавиши кликом мыши.

#### 3. Вкладка «Настройки»
- **Тема приложения**: Система (по умолчанию) / Светлая / Тёмная.
- **Язык приложения**: Система (по умолчанию) / Русский / English (мгновенное переключение без перезапуска).
- **Автозапуск с Windows**: добавляет ярлык `BackgroundEngine.exe` в пользовательскую папку автозагрузки (`%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup`) без записи в реестр Windows.
- **Глобальное отключение**: тумблер в настройках, пункт «Пауза» в трее и аварийная комбинация **`Ctrl + Alt + F12`** (без удаления списка правил).
- **Экспорт и импорт конфигурации (JSON)** и **Сброс настроек**.

### 🛠️ Сборка из исходников (Windows)

Требуется **Windows 10 / 11**, **.NET 10 SDK** и компоненты C++ Build Tools (для `PublishAot=true`):

```powershell
# Сборка решения и запуск тестов
dotnet build KeyboardManager.sln -c Release
dotnet test KeyboardManager.sln -c Release

# Публикация NativeAOT BackgroundEngine.exe (~5-15 МБ ОЗУ в фоне)
dotnet publish src/BackgroundEngine/BackgroundEngine.csproj -c Release -r win-x64 -o dist

# Публикация SettingsUI.exe рядом с BackgroundEngine.exe
dotnet publish src/SettingsUI/SettingsUI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist
```

---

## 🇬🇧 English

**Keyboard Manager** is split into **two independent processes** to keep background memory usage ultra-low (**~5–15 MB RAM**, and **0 MB** for the UI when closed):

1. **`BackgroundEngine.exe`** *(C# .NET 10, `PublishAot=true`, zero WPF/WinForms)* — lightweight native background service registered for Windows autostart. Contains only:
   - Low-level **`WH_KEYBOARD_LL`** hook + **`SendInput`** (Win32 API / P/Invoke, without touching the Registry);
   - Hidden Win32 window and message loop;
   - System tray icon via **`Shell_NotifyIconW`** (context menu: **Open Settings**, **Pause**, **Exit** + automatic recovery on `TaskbarCreated`);
   - `config.json` loading via **System.Text.Json Source Generator** (100% NativeAOT-compatible) and **`FileSystemWatcher`** for instant hot-reload;
   - **Named Pipe** IPC server for temporary pause leases during hardware key testing.
2. **`SettingsUI.exe`** *(WPF .NET 10 + WPF-UI Fluent / Mica)* — modern Windows 11 configuration UI and keyboard tester. Launched from the tray menu or manually; closing the window terminates the UI process completely (**0 MB in background**) while `BackgroundEngine.exe` keeps running.

### ⬇️ Download

Download a bundle from **[Releases](https://github.com/kulykp47/keyboard_manager/releases/latest)** and extract both executables (`BackgroundEngine.exe` + `SettingsUI.exe`) into the same folder:
- **`KeyboardManager-win-x64-standalone.zip`** — self-contained bundle (NativeAOT `BackgroundEngine.exe` + standalone `SettingsUI.exe`, no .NET runtime required).
- **`KeyboardManager-win-x64.zip`** — compact bundle (NativeAOT `BackgroundEngine.exe` + portable `SettingsUI.exe`, requires [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).

### ✨ Features

- **Tester Tab**: 104-key interactive virtual keyboard with Idle / Held (blue) / Working (green) states, live key telemetry, Reset button, and a **Pause remaps while testing** toggle using Named Pipe IPC to temporarily suspend `BackgroundEngine` while testing physical keys.
- **Remapping Tab**: Rule list (`Key [dropdown] remap to [dropdown]`) supporting Disable, 21 built-in Commands (Switch Input Language, holdable virtual keys `F13`–`F24`, Window actions, Clipboard shortcuts, Media/System actions), live Key Capture dialog, and Mouse Virtual Keyboard Picker.
- **Settings Tab**: System / Light / Dark theme, System / Russian / English instant language switching, Registry-free Windows Startup shortcut for `BackgroundEngine.exe`, Global Disable toggle + `Ctrl + Alt + F12` emergency hotkey, JSON Export/Import, and Reset to defaults.

### 🏗️ Solution Structure

```text
├── src/
│   ├── KeyboardManager.Core/   # AOT-compatible key catalog, 104-key layout, RemapEngine, JSON source gen & IPC protocol
│   ├── BackgroundEngine/       # NativeAOT WinExe: WH_KEYBOARD_LL, SendInput, Shell_NotifyIconW tray, FileSystemWatcher & Pipe IPC
│   └── SettingsUI/             # WPF (.NET 10 + WPF-UI) settings app & keyboard tester (exits completely on close)
├── tests/
│   └── KeyboardManager.Tests/  # xUnit tests for RemapEngine, IPC protocol, layout, config, localization & WPF-UI icons
└── .github/workflows/          # Windows x64 CI build & Release workflow
```

### 🛠️ Build from Source (Windows)

Requirements: **Windows 10 / 11**, **.NET 10 SDK**, and Visual Studio C++ Build Tools (for NativeAOT).

```powershell
# Build solution and run tests
dotnet build KeyboardManager.sln -c Release
dotnet test KeyboardManager.sln -c Release

# Publish NativeAOT BackgroundEngine.exe
dotnet publish src/BackgroundEngine/BackgroundEngine.csproj -c Release -r win-x64 -o dist

# Publish standalone SettingsUI.exe alongside BackgroundEngine.exe
dotnet publish src/SettingsUI/SettingsUI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist
```
