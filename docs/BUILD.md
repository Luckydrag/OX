# Сборка OX S27 Community на Windows x64

Для сборки движка не нужны игра, исходники S25 и готовый EXE. Рабочие каталоги создаются заново. В примерах E:\OXBuild, E:\OXApp и E:\OXTest — свободные пути на диске с запасом места. Замените их на свои. Не используйте папку игры или каталог репозитория.

## Подготовка

- Нужны PowerShell 7.2+, Git, Rust через rustup и компилятор Microsoft для x64. Откройте PowerShell 7 из x64 Native Tools Command Prompt, чтобы он унаследовал пути к cl.exe и link.exe. В примерах команды выполняются из корня OX. Не запускайте незнакомый код с повышенными правами.
- На контрольном ПК использовались MSVC 14.44.35207, Windows SDK 10.0.26100.0, Rust 1.98.1 x86_64-pc-windows-msvc и .NET SDK 8.0.420. Для WPF нужен .NET Desktop Runtime 8 x64. Целевой набор инструкций x86-64-v3. Рекомендуется использовать тот же набор инструментов. Загрузки инструментов выполняйте из официальных источников.
- Исходные версии и контрольные суммы записаны в [engine.lock.json](../engine/engine.lock.json). Список модифицированных файлов включает 155 файлов изменений и два объявления лицензий Cargo. Внешние HLSL-замены отсутствуют, отдельный DXC не требуется. При явном указании параметра -Dxc проверяются три файла из [Microsoft.Windows.SDK.CPP 10.0.26100.7175](https://www.nuget.org/packages/Microsoft.Windows.SDK.CPP/10.0.26100.7175), каталог c/bin/10.0.26100.0/x64.

~~~powershell
rustup toolchain install 1.98.1-x86_64-pc-windows-msvc --profile minimal
pwsh -NoProfile -File .\engine\Build.ps1 -Work E:\OXBuild -Jobs 6
~~~

Проверяются точные идентификаторы коммита, дерева Git, SHA-256 патча, изменённых файлов и Cargo.lock. Cargo вызывается с --locked. Для проверки только исходников используйте -PrepareOnly с отдельным новым путём. Для автономной сборки с уже установленной цепочкой Rust, кэшем Cargo и локальным репозиторием с меткой v0.8.1 используйте -Offline -Mirror E:\LMB-repo. Результат — E:\OXBuild\out\x86_64-pc-windows-msvc\release\larp.exe и журнал контрольной суммы E:\OXBuild\result.json. Сверяйте его с фактическим файлом.

## Установка в отдельную папку

Для локальных тестов и сборки лаунчера самостоятельно получите полный LarpMoreBetter-0.8.1.zip из [выпуска LMB](https://github.com/larp-more-better/larp-more-better/releases/tag/v0.8.1) и ознакомьтесь с его условиями. Оригинальный архив SHA-256 4366518eda1362ad040477a591da75699098dbb70355e000490974cc29d7c724. Не меняйте и не распаковывайте его для скриптов. Скрипты читают только перечисленные в [runtime.lock.json](../engine/runtime.lock.json) файлы с проверкой SHA-256. Установка Windows-драйвера не производится.

~~~powershell
pwsh -NoProfile -File .\engine\Test.ps1 -Work E:\OXBuild -LmbArchive E:\LarpMoreBetter-0.8.1.zip
pwsh -NoProfile -File .\engine\Stage.ps1 -Work E:\OXBuild -LmbArchive E:\LarpMoreBetter-0.8.1.zip -Destination E:\OXApp
~~~

Test.ps1 устанавливает проверенную D3D12Core.dll рядом с тестовым процессом в рабочем каталоге. Без неё тесты воды могут упасть с 0x887E0003. Требуются подходящая RTX и рабочий DirectX 12. Stage.ps1 копирует 27 проверенных файлов, добавляет локально собранный движок и таблицу правил, закрепляет хеш описи этих 29 файлов в лаунчере. Прямой вызов dotnet publish без Stage.ps1 не создаёт рабочую связку.

Запускать E:\OXApp\OX.exe. Папку установки не переносите поверх предыдущих сборок. Для начала игры потребуются собственные законно полученные файлы. Сохранения и импорт выполняются отдельно. Данные профилей хранятся в R4, кэш в %LOCALAPPDATA%\OX\R4-S27-community\cache. Каталог E:\OXApp предназначен для локального использования и не входит в исходный выпуск.

## Повторная проверка

Повторите сборку в другой папке и сравните SHA-256. После клонирования не исправляйте окончания строк вручную. В исходном репозитории OX для патча закреплены исходные байты. Совпадение на одной конфигурации не обещает идентичности при смене версий компилятора или SDK.

~~~powershell
pwsh -NoProfile -File .\engine\Build.ps1 -Work E:\OXTest -Jobs 8
Get-FileHash -Algorithm SHA256 E:\OXBuild\out\x86_64-pc-windows-msvc\release\larp.exe, E:\OXTest\out\x86_64-pc-windows-msvc\release\larp.exe
~~~
