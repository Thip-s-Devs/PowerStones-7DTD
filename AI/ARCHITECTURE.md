# Архитектура PowerStones — актуальная структура

**Исходники:** `Mod/Source/`  
**Runtime package:** `Mod/`  
**Единственный C#-проект:** `Mod/Source/PowerStones.csproj`

## 1. Bootstrap и Harmony

`Mod/Source/Patches/Hooks.cs` содержит `PowerStonesMod : IModApi` и класс `Hooks`. `InitMod()` настраивает логирование и вызывает `Hooks.Install()`. Патчи регистрируются независимо: `tick`, `loot`, `bagdrop`, `damage`, `kill`, `ammo`, `tint`, `name`, `desc`, `ui`, `actions`. Статус каждой группы записывается для диагностики.

## 2. Runtime / эффекты экипировки

`Mod/Source/Runtime/Runtime.cs` содержит `Runtime.Tick()`. Тик ограничен интервалом примерно 0,5 секунды реального времени. Основная последовательность: получить локального игрока, проверить состояние сессии, просканировать броню (`Armor.Scan()`), получить `StoneRoll` из metadata, рассчитать `StoneTotals`, синхронизировать CVar и XML-бафф, обслужить специальные механики.

Классы `StudyFeedback`, `NewLife` и `PlaceholderSweep` также находятся в `Runtime.cs`. `PlaceholderSweep` участвует в преобразовании промежуточных предметов в камни и в обработке результата открытия мешочка. При изменениях потока изучения обязательно проверять реальные условия запуска: не допускать нежелательного ролла от простого подбора/перемещения неизвестного предмета.

## 3. Генерация и сохранение свойств

Пакет `Mod/Source/Generation/` разделяет ответственность:

- `StoneTypes.cs` — типы размеров, категорий, бафов, RGB и результата ролла.
- `StoneConfig.cs` — веса размеров/звёзд, количество бафов, окна значений и проверки.
- `StoneBuffPools.cs` — допустимые эффекты по размеру и поиск по ID.
- `StoneRoller.cs` — выбор размера/звёзд, состава бафов, значений и цвета.
- `StoneMetadata.cs` — запись/чтение ролла в `ItemValue.Metadata`.
- `StoneItemFactory.cs` — создание предметов/стеков с metadata, tint и display name.
- `StoneText.cs` — названия, категории, цвета, строки эффектов, звёзды и разделители.

Идентификаторы бафов и `ps_*` metadata являются частью совместимости сохранений. Не переименовывайте их в обычном рефакторинге.

## 4. Экипировка, totals и XML-баф

`Mod/Source/Runtime/Armor.cs` сканирует экипировку, читает камни, рассчитывает итоги и возвращает камень при поломке брони. `Totals.cs` задаёт каналы CVar, суммирование и ограничения. `Runtime.cs` синхронизирует CVar с XML-бафом.

Канонический генератор `Mod/Tools/gen_buffs.py` создаёт `Mod/Config/buffs.xml`. Согласованность между `StatChannels.All`, таблицей каналов генератора и XML обязательна. Корневой `Tools/gen_buffs.py` только перенаправляет запуск в канонический скрипт.

## 5. Harmony-патчи

- `Patches/LootPatches.cs` — предметы-заготовки, контейнерный лут, мешочки и режим диагностики.
- `Patches/CombatPatches.cs` — урон, смерть, боевые бонусы и расход боеприпасов.
- `Patches/VisualPatches.cs` — tint, отображение названий, описаний и UI bindings.
- `Patches/ActionPatches.cs` — подписи действий, обработка предметов и переписывание рецепта ванильного Scrap.
- `Hooks.cs` — общие методы установки Harmony и статусы патчей.

### Разборка

`ActionPatch.QueuePrefix()` вызывает `Disassembler.Rewrite()`. Патч распознаёт ванильный Scrap готового камня, задаёт результат в виде `powerStoneShard`, количество 1/2/3 по размеру и время 5 секунд. Тестировать отмену, чтобы убедиться, что ванильная очередь возвращает тот же исходный предмет.

### Действия «Изучить» и «Открыть»

`ActionPatch.ListPostfix()` меняет подписи ванильных действий. Отдельно проверять фактическое исполнение действия и `PlaceholderSweep`: текст кнопки сам по себе не подтверждает целевое поведение.

## 6. Консоль и диагностика

`Mod/Source/Commands/PsCommand.cs` — базовая команда; `Commands.cs` — конкретные команды, включая выдачу, статистику, диагностику эффектов, проверку сохранения и `stonecard`.

## 7. Конфигурации и assets

- `Mod/Config/` — `items.xml`, `item_modifiers.xml`, `buffs.xml`, `loot.xml`, `recipes.xml`, `Localization.csv` и XUi-конфигурации.
- `Mod/UIAtlases/ItemIconAtlas/` — базовые PNG-иконки.
- `Mod/ModInfo.xml` — имя и версия мода.
- `Mod/PowerStones.dll` — собранная runtime DLL; проверять соответствие исходникам выбранного commit отдельно.
- `Mod/README.md` — документация мода; не runtime-файл.

## 8. Сборка и упаковка

Единственный текущий проект — `Mod/Source/PowerStones.csproj` (`net48`, C# 7.3). Сборка из корня:

```powershell
dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"
```

Результат должен попасть в `Mod/PowerStones.dll`. Упаковщик `Scripts/package_mod.py` должен включать только `ModInfo.xml`, DLL, `Config/**`, `UIAtlases/**`. Исходники, инструменты, README и тесты не должны попадать в ZIP для игроков.

## 5.0 Рабочая станция модификации камней

- `Runtime/StoneWorkshop.cs` реализует выбор валидного готового камня, апгрейд, перекрутку, замки, цены, списание осколков и сохранение результата.
- `Runtime/WorkshopUi.cs` — `XUiC_PowerStonesWorkshopWindowGroup`: биндинги, состояние режимов, автообновление входа/баланса, сброс выбора и безопасное закрытие.
- `Config/blocks.xml`, `recipes.xml` задают блок и крафт; `Config/XUi/` и `Config/XUi_InGame/` задают дерево и окно станции.
- Разрушение станции: защитный Harmony prefix нормализует размер input slot array перед ванильным `TileEntityWorkstation.ReplacedBy`.
- При изменениях проверять совместно C# и оба XUI XML: неверная привязка компонента может привести к ошибкам обновления окна.
