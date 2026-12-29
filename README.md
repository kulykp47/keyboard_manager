<div align="center">

# ⌨️ Keyboard Manager

**Нативное Windows-приложение для тестирования клавиатуры и переназначения клавиш без изменения реестра**  
**Native Windows application for keyboard testing and low-level key remapping without modifying the Registry**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4?logo=windows&logoColor=white)](https://github.com/kulykp47/keyboard_manager/releases/latest)
[![.NET](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![UI](https://img.shields.io/badge/UI-WPF--UI%20Fluent%20%2F%20Mica-00A4EF)](https://github.com/lepoco/wpfui)
[![Release](https://img.shields.io/github/v/release/kulykp47/keyboard_manager?color=2ea043&label=Release)](https://github.com/kulykp47/keyboard_manager/releases/latest)

[🇷🇺 Русский](#-русский) • [🇬🇧 English](#-english) • [⬇️ Скачать / Download](https://github.com/kulykp47/keyboard_manager/releases/latest)

</div>

---

## 🇷🇺 Русский

**Keyboard Manager** — современная утилита для Windows 10/11 на **C# и WPF (.NET 10)** с интерфейсом **Fluent / Mica (WPF-UI)**. Перехват и переназначение клавиш работают через низкоуровневый системный хук **`WH_KEYBOARD_LL`** и **`SendInput`** (Win32 API / P/Invoke) — **без каких-либо изменений реестра Windows**.

### ⬇️ Скачать готовый `.exe`

Скачайте последнюю версию на странице **[Releases](https://github.com/kulykp47/keyboard_manager/releases/latest)**:
- **`KeyboardManager-win-x64-standalone.exe`** — автономный один файл (не требует установленного .NET 10).
- **`KeyboardManager-win-x64.exe`** — компактный один файл (требует установленный [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).

### ✨ Возможности

#### 1. Вкладка «Проверка» (Тестер клавиатуры)
- Полноразмерная 104-клавишная виртуальная клавиатура с отображением русской и английской раскладок.
- Мгновенная визуальная индикация состояния каждой клавиши:
  - **Нейтральная** — ещё не нажималась;
  - **Синяя** — удерживается в данный момент;
  - **Зелёная** — проверена и исправна.
- Точное различение `Left`/`Right` модификаторов (`Shift`, `Ctrl`, `Alt`, `Win`), `Enter` и `Num Enter`, а также цифрового блока при выключенном `Num Lock`.
- Панель телеметрии: последняя клавиша, VK-код, скан-код, счётчик проверенных клавиш и активное переназначение.
- Кнопка **«Сбросить»** для очистки результатов и повторного тестирования.

#### 2. Вкладка «Переназначение»
- Удобный список правил в формате **`Кнопку [выпадающий список] поменять на [выпадающий список]`** с переключателем активности и удалением каждого правила.
- Безопасный обмен клавиш местами (например, `Tab ↔ Left Shift`) без зацикливания и «залипания» модификаторов.
- Пункты выпадающего списка:
  - **Выключить** — полностью отключает нажатие клавиши.
  - **Команда** — мини-окно с выбором готового действия:
    - **Смена языка ввода** по одному нажатию;
    - **Новая кнопка (`F13`–`F24`)** — подавляет исходную клавишу (например, `Caps Lock`) и отправляет реальное удерживаемое нажатие `F13`–`F24` для биндов в играх, Discord и OBS;
    - **Управление окнами**: свернуть, развернуть/восстановить, закрыть, закрепить поверх всех окон;
    - **Буфер обмена и редактирование**: копировать (`Ctrl+C`), вставить (`Ctrl+V`), вырезать (`Ctrl+X`), выделить всё (`Ctrl+A`), отменить (`Ctrl+Z`), повторить (`Ctrl+Y`);
    - **Мультимедиа и система**: воспроизведение/пауза, следующий/предыдущий трек, громкость +/−, без звука, скриншот (`Win+Shift+S`), свернуть все окна (`Win+D`), заблокировать ПК.
  - **Выбрать клавишу** — окно «Нажмите на нужную клавишу» с кнопками «Принять» (становится активной после нажатия) и «Выйти»; при нажатии новой клавиши выбор обновляется на последнюю нажатую.
  - **Выбрать клавишу мышью** — окно с виртуальной клавиатурой (как на вкладке «Проверка»), позволяющее выбрать клавишу кликом мыши, если физическая клавиша сломана.

#### 3. Вкладка «Настройки»
- **Тема приложения**: Система (по умолчанию) / Светлая / Тёмная.
- **Язык приложения**: Система (по умолчанию) / Русский / English (меняется мгновенно без перезапуска).
- **Автозапуск с Windows**: создаёт стандартный ярлык `.lnk` в папке автозагрузки (`%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup`) без записи в реестр Windows.
- **Глобальное отключение**: тумблер в интерфейсе и безопасная комбинация клавиш **`Ctrl + Alt + F12`**, временно отключающая все переназначения без удаления списка правил (работает даже если сами эти клавиши были отключены).
- **Экспорт и импорт конфигурации (JSON)**: сохранение и перенос правил и настроек между компьютерами.
- **Сброс настроек**: удаление всех правил переназначения и возврат стандартных параметров.

### 🛠️ Сборка из исходников (Windows)

Требуется **Windows 10 / 11** и **.NET 10 SDK**:

```powershell
# Сборка и запуск тестов
dotnet build KeyboardManager.sln -c Release
dotnet test KeyboardManager.sln -c Release

# Запуск приложения
dotnet run --project src/KeyboardManager/KeyboardManager.csproj -c Release

# Публикация автономного .exe (win-x64)
dotnet publish src/KeyboardManager/KeyboardManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

> **Совет**: чтобы переназначение работало и в окнах, запущенных от имени администратора (игры с античитом, Диспетчер задач и т. п.), запускайте `KeyboardManager.exe` от имени администратора (ограничение Windows UIPI).

---

## 🇬🇧 English

**Keyboard Manager** is a native Windows 10/11 utility built with **C# and WPF (.NET 10)** featuring a modern Windows 11 **Fluent / Mica (WPF-UI)** interface. Key interception and remapping are implemented via the low-level **`WH_KEYBOARD_LL`** hook and **`SendInput`** (Win32 API / P/Invoke) — **without modifying the Windows Registry**.

### ⬇️ Download `.exe`

Get the latest prebuilt binary from **[Releases](https://github.com/kulykp47/keyboard_manager/releases/latest)**:
- **`KeyboardManager-win-x64-standalone.exe`** — self-contained single-file executable (no .NET runtime installation required).
- **`KeyboardManager-win-x64.exe`** — compact single-file executable (requires [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).

### ✨ Features

#### 1. Tester Tab
- Full-size 104-key virtual keyboard with clear visual feedback:
  - **Neutral** — not tested yet;
  - **Blue** — currently held down;
  - **Green** — tested and working.
- Accurately distinguishes left/right modifiers (`Shift`, `Ctrl`, `Alt`, `Win`), main `Enter` vs `Num Enter`, and Numpad keys even when `Num Lock` is off.
- Live telemetry bar showing the last pressed key, Win32 VK code, scan code, tested key counter, and any active remap target.
- **Reset** button to clear tested states and start over.

#### 2. Remapping Tab
- Clean rule list with the structure **`Key [dropdown] remap to [dropdown]`**, individual enable/disable switches, and one-click rule removal.
- Loop-safe bidirectional key swapping (e.g., `Tab ↔ Left Shift`) using tagged `SendInput` `dwExtraInfo` markers and stuck-key release protection.
- Target dropdown options:
  - **Disable** — completely suppresses the key.
  - **Command** — opens a categorized action picker:
    - **Switch input language** on a single keypress;
    - **New virtual key (`F13`–`F24`)** — suppresses the original key (e.g., `Caps Lock`) and emits a genuine holdable `F13`–`F24` key for games, Discord, or OBS bindings;
    - **Window management**: minimize, maximize/restore, close, toggle always on top;
    - **Clipboard & editing**: Copy (`Ctrl+C`), Paste (`Ctrl+V`), Cut (`Ctrl+X`), Select All (`Ctrl+A`), Undo (`Ctrl+Z`), Redo (`Ctrl+Y`);
    - **Media & system**: Play/Pause, Next/Previous track, Volume Up/Down/Mute, Screenshot (`Win+Shift+S`), Show Desktop (`Win+D`), Lock Workstation.
  - **Choose key** — opens a capture dialog ("Press the desired key") with **Accept** (enabled after a keypress) and **Exit**; pressing another key updates the selection to the latest key pressed.
  - **Choose key with mouse** — opens the interactive virtual keyboard so you can select keys with the mouse even if the physical key is broken.

#### 3. Settings Tab
- **App theme**: System (default) / Light / Dark.
- **App language**: System (default) / Russian / English (switches immediately without restarting).
- **Start with Windows**: creates/removes a standard `.lnk` shortcut in the user's Startup folder (`%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup`) without modifying the Registry.
- **Global disable**: toggle switch plus the emergency hotkey **`Ctrl + Alt + F12`** to pause all remappings without deleting your rules (works even if those keys were remapped or disabled).
- **Export & import configuration (JSON)**: save and transfer your rules and settings across machines.
- **Reset settings**: deletes all remapping rules and restores default settings.

### 🏗️ Project Structure

```text
├── src/
│   ├── KeyboardManager.Core/   # Platform-neutral key catalog, 104-key layout, RemapEngine, JSON serializer
│   └── KeyboardManager/        # WPF (.NET 10 + WPF-UI) views, dialogs, WH_KEYBOARD_LL hook & SendInput
├── tests/
│   └── KeyboardManager.Tests/  # xUnit tests for remapping engine, layout, config, localization & icons
└── .github/workflows/          # Native Windows x64 CI build & Release workflow
```

### 🛠️ Build from Source (Windows)

Requirements: **Windows 10 / 11** and **.NET 10 SDK**.

```powershell
# Build and run tests
dotnet build KeyboardManager.sln -c Release
dotnet test KeyboardManager.sln -c Release

# Run the app
dotnet run --project src/KeyboardManager/KeyboardManager.csproj -c Release

# Publish standalone single-file .exe (win-x64)
dotnet publish src/KeyboardManager/KeyboardManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

> **Note**: Due to Windows UIPI security rules, run `KeyboardManager.exe` as Administrator if you want remappings to also apply inside elevated windows (such as Task Manager or elevated games).
