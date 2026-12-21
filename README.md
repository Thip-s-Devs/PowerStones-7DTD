# PowerStones — 7 Days to Die V3.5

Публичный GitHub-репозиторий проекта мода **PowerStones / «Камни силы»**:

https://github.com/Thip-s-Devs/PowerStones-7DTD

## Быстрый старт

- Инструкция для ИИ и разработчиков: [`AI/AI_START_HERE.md`](AI/AI_START_HERE.md).
- Текущий аудит кода и проверок: [`AI/CURRENT_STATUS.md`](AI/CURRENT_STATUS.md).
- Контекст, требования и решения владельца: [`AI/PROJECT_CONTEXT.md`](AI/PROJECT_CONTEXT.md).
- Runtime C#-исходники: [`Mod/Source/`](Mod/Source/).
- Единственный проект сборки: [`Mod/Source/PowerStones.csproj`](Mod/Source/PowerStones.csproj). Он компилирует исходники из `Mod/Source/` в `Mod/PowerStones.dll`.
- Устанавливаемый runtime-пакет: [`Mod/`](Mod/).
- Справочник базовой игры: [`7dtd_kit/README.md`](7dtd_kit/README.md).

## Структура репозитория

```text
PowerStones-7DTD/
├── 7dtd_kit/              # read-only справочник игры; не часть мода
├── AI/                    # инструкции, контекст, архитектура, аудит
├── Mod/
│   ├── Config/            # runtime XML/CSV
│   ├── UIAtlases/         # runtime PNG-иконки
│   ├── ModInfo.xml
│   ├── PowerStones.dll    # DLL, устанавливаемая в игру
│   ├── Source/            # runtime-копия исходников, поставляемая с модом
│   ├── Tools/             # генератор и тестовый Harness; не runtime
│   └── README.md          # документация мода; не входит в игровой ZIP
├── Scripts/               # проверка проекта, сборка игрового ZIP, Git menu
├── Tests/                 # fixtures
└── Tools/                 # совместимые точки входа/прочие инструменты
```

Корневая папка `Source/` — устаревшая копия и удалена. Единственные актуальные исходники и проект сборки находятся в `Mod/Source/`.

## Сборка DLL

Из корня репозитория в PowerShell:

```powershell
dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"
```

Проект использует `.NET Framework 4.8` (`net48`) и C# 7.3. `GameDir` должен указывать на установленную целевую игру; сборка также использует её `Managed` DLL и Harmony. Результат проекта направляется в `Mod/PowerStones.dll`. Перед сборкой проверьте фактический `OutputPath` в csproj.

## Генератор buffs.xml

Канонический генератор: `Mod/Tools/gen_buffs.py`.

```powershell
python Mod/Tools/gen_buffs.py
python Mod/Tools/gen_buffs.py --check
```

Для совместимости сохранена команда `python Tools/gen_buffs.py`; она запускает канонический генератор из `Mod/Tools/`.

## Проверка и игровой ZIP

```powershell
python Scripts/validate_project.py
python Scripts/package_mod.py
```

`validate_project.py` проверяет XML, CSV, наличие текущих файлов, совпадение `ModInfo.xml` и `Hooks.Version`, актуальность `buffs.xml` и состав игрового архива.

`package_mod.py` включает в `dist/PowerStones.zip` только runtime-файлы: `ModInfo.xml`, `PowerStones.dll`, содержимое `Config/` и `UIAtlases/`. Он намеренно **не включает** исходники, `Tools/`, тесты, README, AI-документы или справочник `7dtd_kit/`.

## Ветки и Git

- `main` — стабильная ветка и основная ветка для чтения ИИ.
- `dev` — отдельная ветка для изменений, уже проверенных/принятых владельцем и ожидающих отдельного переноса в `main`.
- Владелец выбирает прямой коммит в `main`, коммит в `dev` или fast-forward перенос `dev` → `main` через `Scripts/GIT_MENU.ps1`.
- ИИ не выполняет commit/push, не переключает ветки и не меняет настройки репозитория без прямого поручения.
- Не использовать `push --force`; при конфликте или расхождении истории остановиться и сначала проанализировать состояние.

## Справочник базовой игры и права

`7dtd_kit/` — read-only справочник, помеченный как 7 Days to Die 3.50 (build 16). Перед использованием сигнатур проверьте, что build совпадает с установленной у владельца игрой. Не копируйте справочник в `Mod/` и не включайте его в игровой релиз.

Публичная доступность репозитория сама по себе не предоставляет лицензию или разрешение на повторное распространение материалов базовой игры. Отдельно проверяйте применимые права и условия.
