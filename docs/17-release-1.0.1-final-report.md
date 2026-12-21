# Релиз MEI PC Assistant 1.0.1: итоговый отчёт

Дата проверки: 2026-12-21
Версия: **1.0.1**
Коммит с кодом и документацией: `357c4df705bb7df34182929add3d67d75a835971`
Установщик: `artifacts/installer/MEI-PC-Assistant-Setup-1.0.1.exe`
Размер: **54 449 538 байт**
SHA-256: **`9D61EFD66F07D2E23F6BC85549DC9EC0DAE9CAC166228C3BCFB524777339CC44`**

## Что вошло в релиз

- Единый драйверный центр (Windows Update, NVIDIA, AMD, ASUS).
- Проверка совместимости, HWID, SHA-256, Authenticode, CAT и WHQL.
- Очередь установки, прогресс, отмена, подтверждение и UAC-помощник.
- История операций в SQLite и экспорт Markdown-отчёта.
- Обновлённые интерфейс, локализация RU/EN и документация.
- 135 unit-тестов; установщик Inno Setup версии 1.0.1.

## Эталонный компьютер

- Windows 11 Pro 10.0.26300.9974 (26H2).
- AMD Ryzen 5 8400F (6 ядер, 12 потоков).
- NVIDIA GeForce RTX 4060 8 ГБ, установленный драйвер 621.47.
- 32 ГБ DDR5-6000 (2 × 16 ГБ).
- ASUS PRIME B650M-K.
- 2 накопителя (SATA и NVMe), 1920×1080 165 Гц.

## Сборка и тесты

| Проверка | Результат |
|---|---|
| `dotnet build -c Debug` | 0 ошибок, 0 предупреждений |
| `dotnet build -c Release` | 0 ошибок, 0 предупреждений |
| `TestRunner` Debug | 128 passed, 7 skipped, 0 failed |
| `TestRunner` Release | 128 passed, 7 skipped, 0 failed |
| Всего тестов | 135 |
| `dotnet test` в песочнице | неприменим: `Win32Exception (5)` в testhost; на GitHub Actions используется стандартный `dotnet test` |

Пропущенные 7 тестов — `AutostartServiceTests` и `RegistryTweakServiceTests`,
которые пишут в HKCU. Песочница запрещает запись в тестовый ключ реестра; вне
песочницы тесты выполняются. Пропуски не считаются успешными.

## Проверка драйверного центра в интерфейсе

Установленная версия 1.0.1 запущена с чистой временной папкой данных и
`--lang en`; нажата кнопка **Check drivers**, ожидание 35 секунд:

```text
Search finished: candidates 4, failed sources 0 · checked at 12/21/2026 8:39 PM
Windows Update: No driver updates found in Windows Update.
NVIDIA: Installed driver 621.47 is up to date.
AMD: Available candidates: 1.
ASUS: Available candidates: 2.
```

Найденные кандидаты:

- ASUS: AMD Chipset Driver 8.09.10.2141 (ZIP, 79.6 МБ, WHQL) и Realtek
  RTL8125 LAN 1125.31.50.603 (ZIP, 7.59 МБ).
- AMD: AMD Chipset Software 8.11.26.148 (EXE, официальный сервис AMD).
- NVIDIA: GeForce RTX 4060 621.47 (актуальная версия; карточка не предлагается
  к установке как обязательное обновление).

Скриншот: `artifacts/qa-final-drivers-after.png`.
Версия в сайдбаре: **1.0.1**. Всего устройств в списке: 202.

### Проверка пакета ASUS LAN

- Пакет скачан в `artifacts/qa-lan.zip`.
- SHA-256 совпал с сообщённым ASUS:
  `E10D2CEA0405574299E80CB5E11E9FE6F7170C047688AF19637C7D2802CDC480`.
- 8 CAT-файлов, все `Valid`, подписант — Microsoft Windows Hardware
  Compatibility Publisher; 8 INF-файлов.
- `VEN_10EC&DEV_8125` найден в `WIN11\64\rt25cx21x64.inf`.
- По итогам проверки логика принимает WHQL-подпись Microsoft для CAT-файлов и
  сохраняет ожидаемого производителя в отчёте; для EXE/MSI действует строгая
  проверка издателя. Добавлен соответствующий unit-тест.

## Проверка установщика

Установщик собран на эталонной машине (Windows 11, .NET 10 SDK, Inno Setup 6).

| Сценарий | Результат |
|---|---|
| Тихая установка `/LANG=russian` | код 0; 298 файлов; 0 файлов `.pdb`; `ProductVersion=1.0.1`, `FileVersion=1.0.1.0` |
| Удаление | код 0; каталог установки, меню «Пуск», ярлык рабочего стола, запись удаления, HKCU Run и задача планировщика удалены |
| Данные приложения | `%LOCALAPPDATA%\MeiPcAssistant` сохраняется при удалении (3 файла до и после) |
| Повторная установка `/LANG=russian` | код 0; 298 файлов; 0 `.pdb`; `DisplayVersion=1.0.1`; `InstallerLanguage=ru` |
| Ярлык рабочего стола | создан по умолчанию |

Логи: `artifacts/qa-final-install.log`, `artifacts/qa-final-reinstall.log`.
Для сравнения: при установке версии 0.1.0 в системе было 281 файл; в 1.0.1 —
298, что соответствует добавленным драйверным модулям и локализациям.

## Ограничения проверки

- Реальная установка драйвера через интерактивный UAC в песочнице не
  выполнялась: приложение не запускало установку без подтверждения пользователя.
  Проверены сборка, живые поисковые запросы, загрузка и разбор официального
  ASUS LAN-пакета, подписи CAT, HWID и логика подготовки установки.
- `dotnet test` в песочнице падает из-за ограничения testhost; использован
  `tools/TestRunner`. GitHub Actions использует стандартный `dotnet test`.
- Полноценная физическая проверка Windows 10 и видеокарт AMD не проводилась.
- NVIDIA/AMD источники зависят от доступности и формата официальных страниц;
  ошибки источника показываются пользователю и не заменяются фиктивными данными.
- GPU-разгон/undervolting в 1.0.1 не входит.

## Публикация

Релиз опубликован 2026-12-21:

- GitHub Release: https://github.com/Empitne55/MEI-PC-Assistant/releases/tag/v1.0.1
- Название: **MEI PC Assistant 1.0.1**.
- Тег `v1.0.1` указывает на коммит `b25897ed29c0ac278994befd0de5489e7bbeb129`.
- Ветка `main` обновлена до того же коммита через `git push origin HEAD:main`.
- GitHub Actions «Build and test» для коммита `b25897e`:
  https://github.com/Empitne55/MEI-PC-Assistant/actions/runs/50849036733 — **success**.
- Вложения релиза:
  - `MEI-PC-Assistant-Setup-1.0.1.exe` (54 449 538 байт);
  - `SHA256SUMS.txt` (100 байт).
- Оба вложения скачаны заново после публикации; SHA-256 установщика совпал с
  `9D61EFD66F07D2E23F6BC85549DC9EC0DAE9CAC166228C3BCFB524777339CC44`.
- Примечания релиза содержат описание изменений, контрольную сумму, инструкцию
  установки и ограничения.

Локальная резервная копия проекта вне git-репозитория:

`C:\Users\lebus\OneDrive\Documents\deepseek-harness\backups\mei-pc-assistant-1.0.1-20261221-204347`

В ней: установщик 1.0.1, `SHA256SUMS.txt`, `mei-pc-assistant-1.0.1-source.zip`,
git bundle всех веток `mei-pc-assistant-1.0.1.bundle`, `BACKUP-INFO.txt` и копия
настоящего отчёта. Старые резервные копии не перезаписывались.

После публикации отчёт дополнен коммитом, который отправлен в `main`; релизный
тег остаётся на проверенном коммите `b25897e`, а итоговый отчёт доступен в
актуальном `main`.

## Ссылки

- Репозиторий: https://github.com/Empitne55/MEI-PC-Assistant
- Релиз: https://github.com/Empitne55/MEI-PC-Assistant/releases/tag/v1.0.1
- Предыдущий релиз: https://github.com/Empitne55/MEI-PC-Assistant/releases/tag/v0.1.0
- Драйверный центр: `docs/16-driver-center.md`
- Продолжение работы: `docs/PROJECT-CONTINUATION.md`
