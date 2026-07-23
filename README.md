# TikTokDownloader

Windows-приложение для скачивания TikTok-видео в максимальном доступном качестве.

## Сборка через GitHub Actions

1. Загрузите все файлы проекта в репозиторий с заменой старых.
2. Откройте вкладку **Actions**.
3. Выберите **Build Windows EXE** → **Run workflow**.
4. После зелёной галочки скачайте артефакт **TikTokDownloader-Windows**.
5. Полностью распакуйте ZIP в отдельную папку.
6. Запустите `TikTokDownloader.exe`.

Рядом с программой должна находиться папка `tools` с файлами `yt-dlp.exe`, `ffmpeg.exe` и `ffprobe.exe`. Не запускайте программу прямо из ZIP.

При критической ошибке рядом с EXE создаётся `TikTokDownloader-error.log`.
