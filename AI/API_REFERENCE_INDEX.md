# Индекс C# API PowerStones

Это карта основных файлов, а не гарантированный список всех типов и сигнатур. Проверяйте объявления непосредственно в коде выбранного commit.

| Область | Файл | Основные типы |
|---|---|---|
| Команды | `Mod/Source/Commands/` | команды `stone*`, диагностика и симуляция |
| Модели и конфигурация | `Mod/Source/Generation/StoneTypes.cs`, `StoneConfig.cs` | `StoneSize`, `BuffDef`, `StoneRoll`, `StoneConfig` |
| Пулы и текст | `Mod/Source/Generation/StoneBuffPools.cs`, `StoneText.cs` | `StoneBuffPools`, `StoneText` |
| Ролл и удача | `Mod/Source/Generation/StoneRoller.cs`, `StoneLuck.cs`, `SoftPity.cs` | `StoneRoller`, `LuckTables`, `SoftPity` |
| Контекст и симуляция | `Mod/Source/Generation/StoneGeneration.cs`, `StoneSimulator.cs` | `GenerationContext`, `GenerationTrace`, `StoneSimulator` |
| Предметы и metadata | `Mod/Source/Generation/StoneItemFactory.cs`, `StoneMetadata.cs` | `StoneItemFactory`, `StoneMetadata` |
| Runtime и эффекты | `Mod/Source/Runtime/` | `Runtime`, `Armor`, `StoneTotals`, `LuckService`, `StudyXp`, `Vampirism`, pouch types |
| Harmony | `Mod/Source/Patches/` | `Hooks`, `LootPatch`, combat/UI/action/vampirism patches |

Публичные игровые API и сигнатуры Harmony сверяйте по `7dtd_kit/` для соответствующего build и по фактической диагностике. Этот индекс не подтверждает совместимость с любой версией игры.

## Рабочая станция 0.5.0

- UI-контроллер: `Mod/Source/Runtime/WorkshopUi.cs`, класс `XUiC_PowerStonesWorkshopWindowGroup`.
- Игровая логика и сериализация: `Mod/Source/Runtime/StoneWorkshop.cs`.
- Блок/крафт/окно: `Mod/Config/blocks.xml`, `recipes.xml`, `XUi/windows.xml`, `XUi/xui.xml`, `XUi_InGame/windows.xml`, `XUi_InGame/xui.xml`.
- Разрушение/замена workstation: ищите Harmony prefix в `StoneWorkshop.cs`, который подготавливает input array до `TileEntityWorkstation.ReplacedBy`.
- Не переносить сигнатуры игры вслепую: сравнить с `7dtd_kit` и целевым build 3.5 b16.
