# Индекс систем и исходников PowerStones

Актуальные C#-исходники находятся в `Mod/Source/`. Корневого `Source/` в `main` нет.

| Система | Основные файлы | Главные типы | Ответственность |
|---|---|---|---|
| Bootstrap / Harmony | `Mod/Source/Patches/Hooks.cs` | `PowerStonesMod`, `Hooks` | Инициализация мода, регистрация хуков, статусы и тик |
| Модели / настройки | `Mod/Source/Generation/StoneTypes.cs`, `StoneConfig.cs` | `StoneSize`, `BuffDef`, `StoneRoll`, `StoneConfig` | Типы данных и параметры генерации |
| Пулы бафов | `Mod/Source/Generation/StoneBuffPools.cs` | `StoneBuffPools` | Каталог эффектов по размеру и поиск по ID |
| Генерация | `Mod/Source/Generation/StoneRoller.cs`, `StoneLuck.cs`, `SoftPity.cs` | `StoneRoller`, `LuckTables`, `SoftPity` | Ролл камней, удача и Soft Pity |
| Метаданные / текст | `Mod/Source/Generation/StoneMetadata.cs`, `StoneItemFactory.cs`, `StoneText.cs` | `StoneMetadata`, `StoneItemFactory`, `StoneText` | Сохранение результата, создание предметов, названия и описания |
| Экипировка / эффекты | `Mod/Source/Runtime/Armor.cs`, `Totals.cs`, `Vampirism.cs` | `Armor`, `StoneTotals`, `Vampirism` | Сканирование брони и применение эффектов камней |
| Runtime / CVar | `Mod/Source/Runtime/Runtime.cs`, `LuckService.cs`, `StudyXp.cs` | `Runtime`, `LuckService`, `StudyXp` | Тик, удача, изучение и состояние игрока |
| Лут / мешочки | `Mod/Source/Patches/LootPatches.cs`, `Mod/Source/Runtime/ZombiePouch.cs` | `LootPatch`, `ZombiePouch`, `PouchGrant` | Лут-контейнеры, мешочки и выдача камней |
| Бой | `Mod/Source/Patches/CombatPatches.cs`, `VampirismPatch.cs` | `DamagePatch`, `VampirismPatch` | Боевые хуки и вампиризм |
| UI / actions | `Mod/Source/Patches/VisualPatches.cs`, `ActionPatches.cs` | `VisualPatch`, `ActionPatch`, `Disassembler` | Названия, описания, действия и Scrap |
| Консоль | `Mod/Source/Commands/` | `PsCommand`, `ConsoleCmd*` | Отладочные и пользовательские команды |
| Runtime XML/CSV | `Mod/Config/` | XML/CSV | Предметы, бафы, лут и локализация |
| Инструменты / тесты | `Mod/Tools/` | генератор, Harness | Генерация конфигурации и проверки чистой логики |

## Поток инициализации / runtime

```text
ModManager -> PowerStonesMod.InitMod -> Hooks.Install
GameManager.Update -> Runtime.Tick -> Armor.Scan -> StoneTotals -> CVar / XML effects
XUi actions -> ActionPatch / Disassembler
Console -> commands
```

## Инварианты

- `Mod/Source/PowerStones.csproj` — единственный текущий проект сборки.
- Сборка проекта должна выдавать `Mod/PowerStones.dll`.
- `ModInfo.xml` и `Hooks.Version` должны совпадать.
- `StatChannels.All` должен быть согласован с `Mod/Tools/gen_buffs.py` и `Mod/Config/buffs.xml`.
- `Mod/Source/`, `Mod/Tools/`, `AI/` и `7dtd_kit/` не входят в игровой ZIP.
| Станция модификации | `Mod/Source/Runtime/StoneWorkshop.cs`, `WorkshopUi.cs`, `Mod/Config/blocks.xml`, `recipes.xml`, `XUi/`, `XUi_InGame/` | `StoneWorkshop`, `XUiC_PowerStonesWorkshopWindowGroup` | Вход камня, операции reroll/upgrade, замки, цены, сохранение metadata и UI |
