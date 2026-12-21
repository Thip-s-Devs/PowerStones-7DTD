# Текущий статус PowerStones

**Актуальность:** сверено с локальным `main` и GitHub `main` на `f290d978a830827f2ec32942dc9b20297fb22bd4`.
**Версия мода:** 0.4.2 (`Mod/ModInfo.xml` и `Mod/Source/Patches/Hooks.cs`).
**Структура:** единственный актуальный C#-проект — `Mod/Source/PowerStones.csproj`; корневой `Source/` удалён как дубликат.

## Состояние функций по исходникам

- Удача игрока, зелье удачи, Luck tables и Soft Pity реализованы в `Mod/Source/Generation/` и `Mod/Source/Runtime/`.
- Изучение заготовок, опыт за изучение, лут и мешочки реализованы в `Mod/Source/Runtime/Runtime.cs`, `ZombiePouch.cs`, `PouchGrant.cs` и `Mod/Source/Patches/LootPatches.cs`.
- Вампиризм и связанные боевые хуки находятся в `Mod/Source/Runtime/Vampirism.cs` и `Mod/Source/Patches/VampirismPatch.cs`.
- UI привязки, действия, Scrap и уведомление зелья реализованы в `Mod/Source/Patches/ActionPatches.cs` и `VisualPatches.cs`.
- Runtime XML/CSV и DLL находятся в `Mod/Config/`, `Mod/UIAtlases/`, `Mod/ModInfo.xml` и `Mod/PowerStones.dll`.

## Проверки и ограничения

В архивных отчётах для v4 указаны Mono Harness и PouchHarness на заглушках. Это результаты, сообщённые в отчётах архива, а не повторный запуск в этой сверке. Сборка против текущих DLL игры, запуск текущей DLL и игровые сценарии в этой сверке не выполнялись.

Наличие исходников и DLL в Git не доказывает, что DLL собрана из этих исходников. Перед игровым выпуском соберите проект `Mod/Source/PowerStones.csproj`, запустите статические проверки и проверьте мод в игре.

`Mod/Tools/Tests/` содержит Harness и заглушки, но отдельного исполняемого тестового проекта и подключения Harness к CI в этой сверке не подтверждено.

## Команды проверки

Из корня репозитория:

```powershell
python Mod/Tools/gen_buffs.py --check
python Scripts/validate_project.py
python Scripts/package_mod.py --check
dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"
```

Эти команды перечислены как доступные проверки; результат их выполнения в рамках данной сверки не заявляется.

## Игровой чек-лист

1. Проверить загрузку мода и статусы Harmony hooks в `Player.log`.
2. Проверить изучение одного предмета из стопки, полный инвентарь и сохранение предметов без потерь/дубликатов.
3. Проверить Scrap, отмену и возврат metadata.
4. Проверить зелье удачи, строку статистики и обновление при смене экипировки.
5. Проверить мешочки: повторное открытие, полный инвентарь, бонус Коллекционера.
6. Проверить вампиризм по уровням и кулдауну.
7. Отдельно проверить мультиплеер и dedicated server, если они входят в целевую поддержку.
