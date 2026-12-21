# Работа с публичным репозиторием PowerStones

Репозиторий: https://github.com/Thip-s-Devs/PowerStones-7DTD  
Ожидаемый `origin`: `https://github.com/Thip-s-Devs/PowerStones-7DTD.git`

`main` — стабильная ветка и default branch. `dev` — ветка для отдельно принятых изменений. Перед любым переносом сравнивай HEAD и историю; ветки могут отставать друг от друга.

## Структура

```text
PowerStones-7DTD/
├── 7dtd_kit/       # read-only game reference
├── AI/             # docs for developers/AI
├── Mod/
│   ├── Config/     # runtime XML/CSV
│   ├── UIAtlases/  # runtime icons
│   ├── Source/     # sole C# project/source
│   ├── Tools/      # generator and tests (not runtime)
│   ├── ModInfo.xml
│   └── PowerStones.dll
├── Scripts/
├── Tests/Fixtures/
└── Tools/          # compatibility wrapper(s)
```

Корневой `Source/` удалён; не восстанавливай его. Единственный C# project: `Mod/Source/PowerStones.csproj`.

## Локальная синхронизация

Проверь remote и состояние:

```powershell
git remote -v
git status -sb
git branch -vv
```

Перед pull/fetch/switch убедись, что пользовательские изменения защищены. Для обновления стабильной ветки:

```powershell
git switch main
git pull --ff-only origin main
```

Для работы в `dev` предварительно проверь сравнение `main` и `dev`; не предполагай, что `dev` уже содержит удаление старого Source и актуальные инструкции.

## Игровой релиз

Сначала статические проверки:

```powershell
python Scripts/validate_project.py
python Scripts/package_mod.py --check
```

Собрать архив игроков:

```powershell
python Scripts/package_mod.py
```

Скрипт создаёт `dist/PowerStones.zip` только из `Mod/ModInfo.xml`, `Mod/PowerStones.dll`, `Mod/Config/**` и `Mod/UIAtlases/**`. Не публикуй архив всего Git-репозитория как игровой мод.

## Устаревший сценарий первичной публикации

`Scripts/publish_to_github.ps1` больше не выполняет push обеих веток автоматически. Он оставлен как защитная точка входа и направляет в единое меню, чтобы случайно не отправить одновременно `main` и `dev`.

## Единое Git Menu владельца

```powershell
.\Scripts\GIT_MENU.ps1
```

- `1` — commit + push в `main`.
- `2` — commit + push в `dev`.
- `3` — fast-forward перенос `dev` → `main`.
- `Q` — выход.

ИИ не запускает Git Menu без прямого поручения владельца, не делает push и не использует force push.

## Справочник игры

`7dtd_kit/` read-only. Публичность репозитория не предоставляет лицензию на повторное распространение сторонних материалов; не включай справочник в игровой релиз.
