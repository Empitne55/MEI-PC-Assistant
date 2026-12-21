# Contributing / Участие в разработке

Спасибо за интерес к MEI PC Assistant.

## Правила

- Проект распространяется под лицензией MIT.
- Не добавляйте скрытое изменение системы, отключение защиты, удалённое выполнение скриптов, сбор персональных данных и фиктивные результаты.
- Любимая функция должна быть честной: если операция не поддерживается или не проверена, покажите это пользователю.
- Все пользовательские строки добавляйте в оба файла ресурсов:
  `src/MeiPcAssistant.Core/Resources/Strings.resx` (English) и `Strings.ru.resx` (Русский).
- Не коммитьте токены, пароли, персональные файлы, локальные БД и логи.
- Новые зависимости проверяйте по лицензии и обновляйте `THIRD-PARTY-NOTICES.md`.

## Сборка и тесты

Требуется .NET 10 SDK.

```powershell
dotnet build MeiPcAssistant.slnx -c Release
dotnet test MeiPcAssistant.slnx -c Release --no-build
```

Если в вашем окружении `dotnet test` заблокирован (например, sandbox), используйте резервный раннер:

```powershell
dotnet run --project tools/TestRunner/TestRunner.csproj -c Debug -- tests/MeiPcAssistant.Core.Tests/bin/Debug/net10.0-windows/win-x64/MeiPcAssistant.Core.Tests.dll
```

Установщик (нужен Inno Setup 6):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File installer/build.ps1
```

## Pull request

- Делайте небольшие атомарные изменения.
- Описывайте, что изменено, как проверено и какие ограничения остались.
- После изменения кода убедитесь, что решение собирается, тесты проходят, документация обновлена.
- Не отправляйте изменения в `main` без проверки и согласования; релизы публикует владелец репозитория.

## Сообщество

Telegram: https://t.me/meipcassis
