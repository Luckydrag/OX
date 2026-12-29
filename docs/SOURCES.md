# Происхождение и условия · 28 декабря 2026 г.

Этот обзор фиксирует проверенные материалы и открытые вопросы к исходному выпуску. Право распространять файлы игры или чужие бинарные компоненты он не устанавливает.

## Код OX

Базовая версия — [Larp More Better 0.8.1](https://github.com/larp-more-better/larp-more-better/tree/eb5ba05611369b495a6cdffde0dd7fe9fd794485), коммит eb5ba05611369b495a6cdffde0dd7fe9fd794485, дерево 52cc80ae81eef6891def36861bb824ea835d0864. Основа LMB отмечена GPL-3.0-or-later. Исходные уведомления и выбор лицензии для исходных компонентов сохраняются. См. [метаданные Cargo](https://github.com/larp-more-better/larp-more-better/blob/eb5ba05611369b495a6cdffde0dd7fe9fd794485/Cargo.toml) и [список авторов](https://github.com/larp-more-better/larp-more-better/blob/eb5ba05611369b495a6cdffde0dd7fe9fd794485/CREDITS.md).

В изменениях OX от 27.12.2026 использованы доработки VIctory Bogdy по отсечению и предварительной подготовке конвейеров. В проверенной ревизии 9f3551c6b44c610fa5ec15e733c588c9868b7fc1 указан GPL-3.0-only. См. [выпуск 3.1.1](https://git.victorybogdy.com/victory-bogdy/victory-bogdy/releases/tag/v3.1.1). Для объединённого патча применяется **GPL-3.0-only**, с уточнением в манифестах larp и larp-gpu. Лицензия LMB допускает выбор версии 3. Это не меняет лицензии исходного проекта или отдельных компонентов. См. [текст GPLv3](../LICENSE) и [раздел 14](https://spdx.org/licenses/GPL-3.0-or-later.html).

Патч добавляет изменения деревьев, подгрузки, теней, отражений, графических очередей и интерфейса. Полный перечень с SHA-256 — [engine.lock.json](../engine/engine.lock.json). Список авторов дополняется в CREDITS.md исходного дерева. В исходниках сохранены ссылки на [PengVIn](https://radicle.network/nodes/iris.radicle.network/rad%3Az2K8fticzSEZb5PF9YDFk2GHY3V3b), в том числе bd66bedcb0c35edd55cee7e90a3a0a9e207dce47 и 69a3110e9723d389b3458abeabcd54e04a712ba1, и [VODKA](https://git.gtahub.st/skuza/vodka), включая 0.9.1 и 0.9.2. Указания GPL-3.0-or-later по этим заимствованиям опираются на уведомления в исходниках. Независимую проверку всех исторических ревизий завершить не удалось. Сохранены упоминания Deepy, Funk, ka1qux, clancy-larp и остальных авторов. Внешние шейдеры Tequila и отдельные переведённые программы теней в патч не входят.

Для собственных файлов лаунчера, скриптов и графики OX в этом проекте предлагается та же GPL-3.0-only. Перед первой публикацией владелец подтверждает условия для собственных материалов. Кнопка поддержки не предоставляет платных функций. Названия сторонних продуктов служат для указания совместимости.

## Изменения S29

[Патч OX от 28.12.2026](../engine/OX-S27-to-S29.patch) меняет десять файлов движка. Ниже указаны проекты, которые изучали при разработке. Их готовые программы и пакеты шейдеров в архив не включены.

- [Suspect Classic](https://github.com/DKSus17/Suspect/blob/v3.0.1/engine/crates/suspect-gpu/src/mips.rs) — повтор запроса детализации текстуры.
- [PengVIn](https://iris.radicle.network/api/v1/repos/rad:z2K8fticzSEZb5PF9YDFk2GHY3V3b/blob/868b0c824a88fde6517187d9b02a0397a2e3ffbc/crates/pengvin-gpu/src/external/water.comp) — выбор отражения с учётом наклона воды.
- [Tequila](https://github.com/recompdev/tequila/blob/v0.8.1/native/crates/tequila-pc/shaders/programs/34fb51b8a0312e82.compute.hlsl#L1056-L1069) — проверка истории контактных теней по глубине и движению.
- [Polka Native](https://github.com/polka-port/polka/blob/v1.1.8-native/native/crates/darner-shader/src/emit/lower.rs#L666) и работа r3d в LarpSandwich PR 1 — обработка дополнительных источников света.

## Зависимости и границы комплекта

| Компонент | Проверка |
|---|---|
| Rust | [Реестр](CARGO.json) содержит 132 записи из Cargo.lock, полученные через cargo metadata --locked --all-features. Все 114 пакетов crates.io декларируют лицензии. Поле windowsDefaultMetadata отмечает наличие в метаданных рабочего пространства для x86_64-pc-windows-msvc с обычными опциями. Сюда входят тестовые и вспомогательные зависимости. Это не перечень статически слинкованных объектов. |
| Внутренние модули LMB | У larp-ui, larp-ui-d3d12 и larp-ingame-ui нет отдельного поля license. Они обозначены NOASSERTION. В корне и рабочем пространстве LMB указана GPL. Их авторство и условия дополнительных ресурсов нужно учитывать отдельно. |
| Встроенные компоненты | В исходном дереве проверены D3D12 Memory Allocator от AMD с локальными изменениями, libdeflate, RenoDX и NVIDIA NIS под MIT, libopus под BSD-3-Clause, Inter под SIL OFL 1.1. Сохраните локальные файлы LICENSE, NOTICES, COPYING и Inter-LICENSE. |
| WPF и .NET | Лаунчер собирается в режиме framework-dependent. Требуется установленная среда .NET Desktop Runtime 8 x64. В исходном архиве отсутствуют файлы среды Microsoft. |
| Локальная установка | [runtime.lock.json](../engine/runtime.lock.json) перечисляет 27 файлов LMB, включая сопутствующие уведомления. Проверены контрольные суммы. У SDL 3 указана zlib, у компонентов AMD FidelityFX в уведомлении LMB указана MIT. Для D3D12 Agility SDK, библиотек Visual C++, DLSS и Reflex действуют отдельные условия. MIT-файл Streamline не распространяется автоматически на другие SDK. |
| Драйвер | Установщик NVIDIA исключён. Комплект не меняет драйвер и не запрашивает повышение прав. |

Ссылки на условия компонентов — [SDL](https://github.com/libsdl-org/SDL/blob/main/LICENSE.txt), [D3D12MA](https://github.com/GPUOpen-LibrariesAndSDKs/D3D12MemoryAllocator/blob/master/LICENSE.txt), [NVIDIA Streamline](https://github.com/NVIDIA-RTX/Streamline/blob/main/license.txt), [DLSS](https://github.com/NVIDIA/DLSS/blob/main/LICENSE.txt), [GeForce](https://www.nvidia.com/en-us/drivers/geforce-license/), [Microsoft Agility SDK](https://www.nuget.org/packages/Microsoft.Direct3D.D3D12/1.620.2), [Visual C++](https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files).

## До публикации

- Проверить указанные открытые вопросы происхождения, присвоение лицензии собственным файлам, права на графические материалы и уведомления авторов. Отдельно проверить условия использования совместимых игровых файлов и [правила GitHub](https://docs.github.com/en/site-policy/acceptable-use-policies/github-acceptable-use-policies).
- Размещать только исходники этого репозитория. Дистрибутив LMB и каталог локальной установки не являются артефактами исходного выпуска.
- При дальнейшем распространении исполняемых файлов сделать отдельную проверку условий для каждого компонента, подготовить полный соответствующий исходный код, скрипты установки и требуемые уведомления. См. разделы 4–6 [GPLv3](https://spdx.org/licenses/GPL-3.0-only.html).
