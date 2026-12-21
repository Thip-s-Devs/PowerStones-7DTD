# AI_START_HERE — точка входа для ИИ и разработчиков

## Сначала зафиксируй фактическое состояние

1. Определи репозиторий, ветку и точный HEAD SHA. По умолчанию работай с `main`, если владелец не указал другую ветку, commit SHA или переданный архив.
2. Прочитай `AI/AI_DEVELOPER_INSTRUCTIONS.md` и `AI/CURRENT_STATUS.md`.
3. Прочитай `AI/PROJECT_CONTEXT.md`, `AI/DECISIONS.md` и `CHANGELOG.md`.
4. Для архитектуры открой `AI/ARCHITECTURE.md`, `AI/SYSTEMS_INDEX.md` и `AI/API_REFERENCE_INDEX.md`.
5. Для рабочего процесса и проверок открой `AI/WORKFLOW.md` и `AI/TESTING.md`.
6. Единственные актуальные исходники находятся в `Mod/Source/`. `Source/` в корне — устаревшая дублирующая копия, подлежащая удалению. Runtime-файлы находятся в `Mod/Config/`, `Mod/UIAtlases/`, `Mod/ModInfo.xml` и `Mod/PowerStones.dll`.
7. Канонический генератор и C# Harness находятся в `Mod/Tools/`. Версия 0.5.0 содержит station runtime в `Mod/Source/Runtime/StoneWorkshop.cs` и `WorkshopUi.cs`, а её XUI-файлы находятся в `Mod/Config/XUi/` и `Mod/Config/XUi_InGame/`.
8. `AI/NEW_ACCOUNT_CONTEXT.md` содержит переносимый контекст проекта и способ передать его новому аккаунту. `7dtd_kit/` — read-only справочник базовой игры; используй `README.md`, `FINDINGS.md`, `00_ATLAS.md`, тематический атлас и точные файлы по задаче.
9. `AI/Archive/` — исторические снимки и руководства; они не заменяют текущие исходники.

## Единственная актуальная структура исходников

```text
Mod/
├── Source/
│   ├── Commands/
│   ├── Generation/
│   ├── Patches/
│   ├── Runtime/
│   └── PowerStones.csproj
├── Tools/
│   ├── gen_buffs.py
│   └── Tests/
│       ├── Harness.cs
│       └── GameStubs.cs
├── Config/
├── UIAtlases/
├── ModInfo.xml
└── PowerStones.dll
```

Единственный актуальный проект: `Mod/Source/PowerStones.csproj`. Корневого `Source/` в актуальном дереве нет; валидатор проверяет это.

## Правила достоверности

Отдельно обозначай:

- решение владельца / требование;
- наличие кода в выбранном commit;
- статическую проверку;
- успешную компиляцию;
- прохождение автотестов;
- ручную проверку в игре;
- то, что осталось непроверенным.

Не утверждай, что функция работает только потому, что она описана в README. Код текущей выбранной ветки показывает фактическую реализацию; прямые решения владельца и `PROJECT_CONTEXT.md` задают целевое поведение. При конфликте явно покажи разницу.

`AI/CURRENT_STATUS.md` — актуальная точка сводки по текущей структуре и последней проведённой статической проверке. После новых изменений обновляй его. Не переносить старые статусы по устаревшим HEAD в настоящее.

## Сборка и проверки

Из корня репозитория:

```powershell
dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"
python Mod/Tools/gen_buffs.py --check
python Scripts/validate_project.py
python Scripts/package_mod.py --check
```

`Mod/Source/PowerStones.csproj` — единственный текущий C#-проект. Он собирает `Mod/PowerStones.dll`. Не собирай архивный или удалённый проект. Тестовые файлы в `Mod/Tools/Tests/` не являются игровым runtime.

## Git и границы полномочий

- Не переключай ветки и не выполняй commit/push без прямого поручения владельца.
- Не делай force push, hard reset, автоматический выбор стороны конфликтов или удаление пользовательских изменений.
- Перед Git-операцией проверь `git status -sb`, текущую ветку, remote и ahead/behind.
- Для локальных операций владельца используется `Scripts/GIT_MENU.ps1`: 1 — commit + push `main`, 2 — commit + push `dev`, 3 — fast-forward `dev` → `main`.
- В случае конфликта сначала собери факты (`git status`, `git diff --cc`, история, `git show`), затем предложи точечное разрешение.

## Перед изменениями

1. Составь перечень затронутых файлов и подсистем.
2. Прочитай текущий код и связанные XML/config.
3. Проверь, не исправлена ли проблема уже в текущей ветке.
4. Внеси минимальный согласованный патч.
5. Обнови затронутые документы и `CHANGELOG.md`.
6. Выполни доступные проверки и подготовь ZIP с исходной структурой путей или diff.
7. В отчёте укажи SHA, изменённые файлы, команды проверок, результаты, ограничения и ручные проверки.
