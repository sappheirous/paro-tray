# Сборка и выпуск версии

[English](build.md) · [К описанию проекта](README.ru.md)

## Локальная сборка

На Windows установите [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). SDK нужен для компиляции. Сама программа работает на .NET Framework 4.8. Пакеты для тестов и, при необходимости, эталонные сборки .NET Framework загружаются из NuGet.

В PowerShell откройте корень проекта и выполните

```powershell
.\build.cmd
```

Скрипт находит SDK в `PATH` или в `%USERPROFILE%\.dotnet`, собирает [ParoTray.sln](../ParoTray.sln) в режиме Release и запускает тесты. После успешной проверки в `artifacts\` появятся два файла.

| Файл | Назначение |
| --- | --- |
| `paro-tray.exe` | Готовое приложение с иконкой, манифестом и текстом лицензии |
| `SHA256SUMS.txt` | Контрольная сумма SHA-256 для проверки загрузки |

Перед запуском новой копии завершите предыдущую через **Exit**. В одном сеансе Windows одновременно работает один экземпляр.

## Разработка

Откройте решение в Visual Studio или используйте команды из корня проекта. Если SDK установлен только для текущего пользователя и команда `dotnet --list-sdks` ничего не выводит, добавьте его каталог в `PATH` текущего окна PowerShell.

```powershell
$env:Path = "$HOME\.dotnet;$env:Path"
```

Сборка, тесты и проверка форматирования запускаются отдельно.

```powershell
dotnet build ParoTray.sln -c Release
dotnet test ParoTray.sln -c Release --no-build
dotnet tool restore
dotnet csharpier check src tests
```

Для применения форматирования выполните `dotnet csharpier format src tests`. Версия CSharpier закреплена в [манифесте инструментов](../.config/dotnet-tools.json).

## Тестирование

Обычные тесты работают без мыши. Запись настроек проверяется в памяти с помощью [SimulatedMouse](../tests/ParoTray.Tests/SimulatedMouse.cs). Тесты меню проверяют несколько масштабов интерфейса. Если экран слишком мал для конкретного масштаба, этот случай пропускается.

Два интерактивных теста запускаются по имени. Первый показывает карточку, меню и редактор DPI на рабочем столе.

```powershell
dotnet test -c Release --filter "FullyQualifiedName~MenuAndHoverCardTransitions"
```

Для второго теста подключите мышь LAMZU Paro Aurora и выведите её из спящего режима. Тест читает заряд и настройки профиля без их изменения.

```powershell
dotnet test -c Release --filter "FullyQualifiedName~ReadsProfileAndBatteryFromConnectedMouse"
```

## Следующий релиз

1. Обновите `Version` в [Directory.Build.props](../Directory.Build.props), например до `1.0.1`. Добавьте запись в историю изменений на [английском](../CHANGELOG.md) и [русском](CHANGELOG.ru.md).
2. Запустите `.\build.cmd`, закоммитьте изменения и отправьте их в `main`. Дождитесь успешной [сборки GitHub Actions](https://github.com/sappheirous/paro-tray/actions/workflows/build.yml).
3. Создайте тег для проверенного коммита. Для версии `1.0.1` команды будут такими.

   ```powershell
   git tag -a v1.0.1 -m "Paro Tray 1.0.1"
   git push origin v1.0.1
   ```

4. [GitHub Actions](../.github/workflows/build.yml) соберёт приложение на Windows, проверит тесты и совпадение версии EXE с тегом. После проверки SHA-256 появится черновик с двумя файлами.
5. Откройте [Releases](https://github.com/sappheirous/paro-tray/releases), проверьте файлы, дополните описание и нажмите **Publish release**. Архивы исходников GitHub прикрепляет автоматически.
