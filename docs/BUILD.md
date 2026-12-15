# Сборка и проверка

Запускайте команды в PowerShell 7 из корня репозитория на Windows x64. Для обычного использования достаточно [готовой версии](https://github.com/malysh-dev/CDZ/releases/latest).

## Windows

Нужны .NET Framework 4.8 с компилятором C#, системный `tar.exe` и [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).

```powershell
.\build.ps1
.\tests\run.ps1
```

Первая команда скачивает зафиксированные сборки WebView2 SDK и OpenCode, проверяет контрольные суммы и компилирует `dist\3\CDZ.exe`. Клиент OpenCode находится рядом с приложением. В состав входят тексты лицензий [OpenCode](https://github.com/anomalyco/opencode/blob/v1.19.6/LICENSE), WebView2 и шрифта [Onest](../ui/Onest-LICENSE.txt).

Тесты работают в отдельном временном профиле WebView2 на вымышленных примерах. Для проверки каталога клиента добавьте параметр `-Catalog`. После сборки тестов можно отдельно проверить публичные каталоги и текстовые источники.

```powershell
.\tests\run.ps1 -Catalog
.\.tools\Checks.exe --api --books --read
```

Эта проверка требует сети. Она не открывает дневник ученика и не решает реальные тесты.

### Установщик для Windows

Для сборки одного EXE нужен [Inno Setup 6.6 или новее в ветке 6](https://jrsoftware.org/inno-setup/downloads) с русским языковым файлом.

```powershell
.\windows\build.ps1
```

Скрипт каждый раз компилирует программу в новую папку, проверяет список файлов и собирает `artifacts\windows\CDZ-Setup.exe`. Если компилятор стоит в другой папке, укажите путь к `ISCC.exe` через параметр `-Compiler`.

В [проверке установщика](../.github/workflows/windows.yml) используется чистая машина Windows. Скрипт ставит программу, сверяет хеши файлов и ярлыки, повторяет установку и удаляет программу. Он отдельно проверяет, что локальная запись сохраняется, а автозапуск выключен. Для безопасности тест установки выполняется только на одноразовых машинах GitHub Actions.

## Android

Нужны JDK 21, Android SDK Platform 35 и Android Build Tools 35.0.0. Задайте `JAVA_HOME` и `ANDROID_SDK_ROOT` или передайте пути через `-Jdk` и `-Sdk`. Для тестовых сценариев используйте Node.js 22 или новее.

```powershell
.\android\build.ps1
node tests/mobile.cjs
.\tests\phone.ps1 -Apk dist\3-android\CDZ-Android.apk
.\android\build.ps1 -TestMode
.\tests\phone.ps1
```

- Основной APK появляется в `dist\3-android\CDZ-Android.apk`. Сборка выполняет выравнивание и проверку подписи.
- Локальная пара ключей подписи создаётся при первой сборке и хранится в `%LOCALAPPDATA%\CdzBuild\signing`. Пароль защищён средствами Windows. Не публикуйте ключи. Для обновления уже установленного пакета требуется прежняя подпись.
- `-TestMode` создаёт отдельный пакет `dev.malysh.cdz.mock` с другой подписью и демонстрационными данными. Файл лежит в `artifacts\android\CDZ-Test.apk`. В этом режиме вход в МЭШ и запросы к моделям отключены.
- `tests\phone.ps1` извлекает интерфейс из APK и проверяет его в WebView2 через тестовый канал сообщений. Скрипт не подключается к телефону.
- В разделе Actions вручную запускается [проверка Android](../.github/workflows/android.yml). Она собирает тестовый пакет и проверяет запуск, работу WebView, сохранение записи и восстановление после перезапуска на чистом эмуляторе Android 15. Используются только демонстрационные данные.

## Иконка и снимки

Исходники иконки и панели установщика находятся в [mark.svg](../scripts-art/mark.svg) и [setup.svg](../scripts-art/setup.svg). Все нужные приложению изображения уже в репозитории. Для повторного рендера установите `@resvg/resvg-js@2.6.2` в папку `.tools/art` и выполните команды ниже.

```powershell
node scripts-art/mark.cjs
.\tests\run.ps1
node scripts-art/preview.cjs
```

Снимки для документации берутся только из демонстрационного профиля. Для распространения собирайте установщик и APK из проверенных исходников в чистой папке. Не включайте рабочий профиль, логи и файлы тестового окружения.

[Вернуться к описанию](../README.md)
