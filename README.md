# Торренты · Torrents

Автор / Author: **GraZZLok** · [Сайт / Website](https://grazzlok.github.io/torrents/) · [Скачать / Download](https://github.com/GraZZLok/torrents/releases/latest/download/Torrents_Setup.exe)

![Окно программы](docs/main.webp)

## По-русски

Торрент-клиент для Windows 10 и 11. Качает по очереди, а когда всё готово, выключает компьютер. Файлы загружает свободная программа [qBittorrent](https://www.qbittorrent.org/), «Торренты» запускают её незаметно и дают своё окно. Язык, русский или английский, меняется в «Настройках» на вкладке «Общие».

- **Установка.** `Torrents_Setup.exe` скачивает последнюю версию из релизов этого репозитория и сверяет её по SHA-256. Если нет qBittorrent 5.3 или новее, берёт его с официального сервера. Права администратора нужны только для этого шага.
- **Где лежит.** Программа: `%LOCALAPPDATA%\Programs\GraZZLok Torrents`. Настройки и список загрузок: `%LOCALAPPDATA%\GraZZLok Torrents`. Твой обычный профиль qBittorrent не меняется.
- **Безопасность.** qBittorrent отвечает только на этом компьютере и только по случайному ключу, который хранится зашифрованным.
- **Удаление.** «Параметры» Windows → «Приложения» → «Торренты».

## In English

A torrent client for Windows 10 and 11. It downloads one item after another and shuts the PC down when everything is done. The downloading is done by [qBittorrent](https://www.qbittorrent.org/), which Torrents runs out of sight. The app and the installer are in English and Russian; the app language is in Settings → General.

- **Install.** `Torrents_Setup.exe` fetches the latest release from this repository and verifies its SHA-256. If qBittorrent 5.3 or newer is missing, it is taken from the official server. Administrator rights are needed only for that step.
- **Files.** App: `%LOCALAPPDATA%\Programs\GraZZLok Torrents`. Settings and download list: `%LOCALAPPDATA%\GraZZLok Torrents`. Your regular qBittorrent profile is not changed.
- **Security.** qBittorrent listens on this computer only and requires a random key that is stored encrypted.
- **Remove.** Windows Settings → Apps → Torrents.

## Сборка / Build

`powershell -ExecutionPolicy Bypass -File build.ps1`. Нужен только .NET Framework, встроенный в Windows. / Needs only the .NET Framework built into Windows. The result is in `dist`.

Новая версия / New version: `src/Version.cs`, `?v=` в `www/private/index.html`, `build.ps1`, `publish.ps1`.

---

© 2026 GraZZLok. Проект не связан с разработчиками qBittorrent. / Not affiliated with the qBittorrent project. Microsoft WebView2: `licenses/WebView2.txt`.
