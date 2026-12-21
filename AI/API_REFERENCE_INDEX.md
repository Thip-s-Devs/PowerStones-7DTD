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
