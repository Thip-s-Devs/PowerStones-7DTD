# PowerStones — Repo Fix Patch

Патч подготовлен по публичному GitHub `Thip-s-Devs/PowerStones-7DTD`, ветка `main`, HEAD:

`b424b14ed4e146d069d175de39ed6145304d0d8d`

## Что исправляет

1. Переводит проверки и сборочную документацию на единственный актуальный проект `Mod/Source/PowerStones.csproj`.
2. Делает `Mod/Tools/gen_buffs.py` каноническим генератором с `--check`; `Tools/gen_buffs.py` становится совместимым wrapper.
3. Обновляет `Scripts/validate_project.py`: XML/CSV, обязательные файлы и иконки, совпадение версии, генератор и состав игрового ZIP.
4. Исправляет `Scripts/package_mod.py`: игровой ZIP получает только runtime-файлы — `ModInfo.xml`, DLL, `Config/**`, `UIAtlases/**`.
5. Удаляет два устаревших дубликата Harness/GameStubs из корневого `Tools/Tests/` после проверки их точных Git blob SHA.
6. Отключает устаревший `publish_to_github.ps1`, который отправлял сразу обе ветки без отдельного выбора; направляет владельца в Git Menu.
7. Переписывает устаревшие AI-инструкции и индексы, обновляет статус, архитектуру, README и changelog.
8. Вставляет актуальную поправку в исторический `AI/PROJECT_CONTEXT.md`, не удаляя полезный старый контекст.
9. Исправляет комментарий в `Mod/Config/loot.xml`, чтобы он соответствовал текущему потоку `powerStoneUnknown` → осознанный `OpenBundle` → промежуточный `powerStoneSmall` → `PlaceholderSweep`.
10. Добавляет проверку совпадения и порядка `StatChannels.All` в C# с каналами в `Mod/Tools/gen_buffs.py`.
11. В `CURRENT_STATUS.md` фиксирует два оставшихся технических ограничения: sweep не имеет отдельного study-token для базовых камней, а C# Harness пока не подключён к запускаемому тестовому проекту/CI.

## Как применить

1. Сделай резервную копию локальной папки или убедись, что работа сохранена.
2. Убедись, что локальная рабочая копия — чистый `main` на HEAD `b424b14ed4e146d069d175de39ed6145304d0d8d` и `origin` указывает на `Thip-s-Devs/PowerStones-7DTD`.
3. Распакуй ZIP в отдельную папку, не поверх проекта.
4. Открой PowerShell и запусти:

```powershell
.\APPLY_PATCH.ps1 -RepositoryPath "D:\PowerStones-7DTD"
```

Скрипт сам проверит репозиторий, ветку, HEAD, пользовательские изменения в файлах, которые будет заменять, и точные SHA двух дубликатов перед удалением. Он создаст резервную копию заменяемых файлов в `%TEMP%`.

Скрипт не выполняет `git add`, commit, push, switch, merge или force push.

## После применения

Из корня репозитория:

```powershell
python Mod/Tools/gen_buffs.py --check
python Scripts/validate_project.py
python Scripts/package_mod.py --check
python Scripts/package_mod.py

dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"
```

Затем проверь список содержимого `dist/PowerStones.zip`, запусти 7DTD и выполни игровые проверки из `AI/CURRENT_STATUS.md`.

## Что не делалось

- Ничего не отправлялось в GitHub.
- Не выполнялась сборка против установленных DLL игры и не запускалась сама игра из этой среды.
- Не менялась игровая логика и баланс; патч устраняет структуру, проверки, упаковку и документацию.
- `PlaceholderSweep` и ручное изучение требуют отдельного игрового сценарного теста. Подпись UI сама по себе не доказывает правильность механики.
