# PowerStones 0.5.0 — проект мода

PowerStones — мод для 7 Days to Die V3.5 (b16). Репозиторий содержит исходники, готовую runtime-папку мода, инструменты и документацию для сопровождения проекта.

## Начало работы

- Инструкции: [`AI/AI_START_HERE.md`](AI/AI_START_HERE.md).
- Текущий статус: [`AI/CURRENT_STATUS.md`](AI/CURRENT_STATUS.md).
- Контекст и решения владельца: [`AI/PROJECT_CONTEXT.md`](AI/PROJECT_CONTEXT.md), [`AI/DECISIONS.md`](AI/DECISIONS.md).
- Переносимый контекст: [`AI/NEW_ACCOUNT_CONTEXT.md`](AI/NEW_ACCOUNT_CONTEXT.md).
- C# проект: [`Mod/Source/PowerStones.csproj`](Mod/Source/PowerStones.csproj).
- Runtime мод: [`Mod/`](Mod/).

## PowerStones 0.5.0

Версия включает станцию модификации камней: апгрейд до пяти звёзд, перекрутку незакреплённых баффов, несколько замков, Stoneluck, стоимость в осколках, собственный интерфейс станции и блок с рецептом. Владелец подтвердил работу актуальной версии в игре; список технических деталей и команд проверки см. в `AI/CURRENT_STATUS.md`.

## Сборка

Из корня репозитория в PowerShell:

```powershell
dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"
```

Статическая проверка и упаковка:

```powershell
python Mod/Tools/gen_buffs.py --check
python Scripts/validate_project.py
python Scripts/package_mod.py --check
```

## Git

`main` — стабильная ветка. Проверяйте `git status -sb` и diff перед коммитом. Коммит и push выполнять только по прямому поручению владельца; force push запрещён. Рабочая папка игры `D:\Steam\steamapps\common\7 Days To Die` не редактируется без отдельного разрешения.
