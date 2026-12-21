# Индекс типов и методов C# — текущий код

**Источник:** `Mod/Source/` в `main` на HEAD `b424b14ed4e146d069d175de39ed6145304d0d8d`.  
Это навигационный индекс, а не полная документация сигнатур и семантики. Для точного контракта открывайте соответствующую строку в актуальном файле. Номера строк могут измениться после новых коммитов; при расхождении приоритет у исходника выбранной ветки.

## `Mod/Source/Commands/Commands.cs`
**Типы:** `ConsoleCmdStoneBag` (L10), `ConsoleCmdStoneGive` (L44), `ConsoleCmdStoneStats` (L91), `ConsoleCmdStoneInfo` (L149), `ConsoleCmdStoneFx` (L186), `ConsoleCmdStudyFeedback` (L218), `ConsoleCmdStoneCard` (L231), `ConsoleCmdStoneDebug` (L292), `ConsoleCmdStoneTest` (L307), `ConsoleCmdStoneScan` (L373), `ConsoleCmdStoneType` (L401).  
**Ключевые методы:** `Run` (L15, L49, L96, L154, L191, L223, L238, L297, L317, L378, L406), `Spawn` (L34), `Plain` (L273), `Count` (L275), `Card` (L277), `RoundTrip` (L338), `Verify` (L352).

## `Mod/Source/Commands/PsCommand.cs`
**Тип:** `PsCommand` (L9).  
**Методы:** `getCommands` (L15), `getDescription` (L16), `getHelp` (L17), `Execute` (L19), `Out` (L30), `IsRemote` (L38), `LocalPlayer` (L44), `SenderPlayer` (L49), `Give` (L59), `StacksOf` (L76), `Describe` (L111).

## `Mod/Source/Generation/StoneBuffPools.cs`
**Тип:** `StoneBuffPools` (L9).  
**Методы:** `S` (L71), `M` (L74), `L` (L77), `F` (L81), `Add` (L84), `ForSize` (L95), `TryGet` (L105).

## `Mod/Source/Generation/StoneConfig.cs`
**Тип:** `StoneConfig` (L10).  
**Методы:** `SelfCheck` (L106), `LoPermille` (L134), `HiPermille` (L139), `ItemNameFor` (L144).

## `Mod/Source/Generation/StoneItemFactory.cs`
**Тип:** `StoneItemFactory` (L11).  
**Методы:** `CreateRandom` (L13), `Create` (L18, L23), `CreateStack` (L29), `GetDisplayName` (L49), `TryGetTint` (L56).

## `Mod/Source/Generation/StoneMetadata.cs`
**Типы:** `ItemMeta` (L16), `StoneMetadata` (L77).  
**Методы:** `SetInt` (L18), `SetString` (L19), `Set` (L21), `Get` (L41), `Unwrap` (L51), `GetInt` (L63), `GetString` (L69), `Write` (L89), `IsStone` (L103), `TryRead` (L113), `TryReadUncached` (L123), `Snapshot` (L166), `SerializeBuffs` (L171), `DeserializeBuffs` (L185), `FormatValue` (L207).

## `Mod/Source/Generation/StoneRoller.cs`
**Типы:** `StoneRng` (L7), `StoneRoller` (L31).  
**Методы:** `Roll` (L45), `RollSize` (L61), `RollStars` (L83), `BuffCount` (L121), `RollBuffs` (L129), `ValueWindow` (L176), `RollValue` (L191), `RollColor` (L205), `HsvToRgb` (L213), `ToByte` (L229), `CategoryWeight` (L237).

## `Mod/Source/Generation/StoneText.cs`
**Тип:** `StoneText` (L9); enum `BuffGroup` (L110).  
**Методы:** `Label` (L43), `FormatBuff` (L49), `SizeName` (L60), `DisplayName` (L71, L79), `Color` (L86), `DisplayNameColored` (L89), `BuffLinesColored` (L96), `TryGroupOf` (L128), `GroupColor` (L151), `UiLabel` (L178), `UiValue` (L185), `RowName` (L196), `RowValue` (L205), `CardTitle` (L211), `StarsRow` (L222), `StarsRowFull` (L229), `StarsRowColored` (L235), `StarsRowFullColored` (L236), `DividerLine` (L239), `TooltipText` (L246), `DescriptionText` (L252), `BuffLines` (L262).

## `Mod/Source/Generation/StoneTypes.cs`
**Типы:** enum `StoneSize` (L7), enum `BuffCategory` (L15), enum `BuffKind` (L23), class `BuffDef` (L34), struct `StoneBuff` (L68), struct `StoneRgb` (L88), class `StoneRoll` (L101).  
**Методы:** `ToValue` (L64), `ToHex` (L93), `TryParseHex` (L98).

## `Mod/Source/Patches/ActionPatches.cs`
**Типы:** `ActionPatch` (L10), `Disassembler` (L100).  
**Методы:** `Install` (L16), `IsItem` (L30), `ListPostfix` (L37), `UsePrefix` (L69), `QueuePrefix` (L87), `Notify` (L93), `ShardsFor` (L103), `Rewrite` (L111).

## `Mod/Source/Patches/CombatPatches.cs`
**Типы:** `DamagePatch` (L14), `KillPatch` (L128), `AmmoPatch` (L156).  
**Методы:** `Install` (L26, L130, L162), `PrefixInt` (L53), `PrefixVoid` (L60), `Handle` (L66), `AttackerId` (L116), `Prefix` (L141, L185).

## `Mod/Source/Patches/Hooks.cs`
**Типы:** `PowerStonesMod` (L11), `Hooks` (L28).  
**Методы:** `InitMod` (L13), `Ok` (L36), `StatusLine` (L42), `Install` (L49), `Register` (L71), `Patch` (L75), `Declared` (L94), `PatchTick` (L104), `TickPostfix` (L112), `Chance` (L122), `RecordAttacker` (L132), `KillerOf` (L141), `TotalsFor` (L151).

## `Mod/Source/Patches/LootPatches.cs`
**Типы:** `StoneState` (L10), `LootPatch` (L57), nested `LootState` (L59), `BagDropPatch` (L180).  
**Методы:** `ItemName` (L20), `IsStoneBase` (L34), `IsStoneId` (L51), `Install` (L67, L182), `Prefix` (L85, L195), `Postfix` (L126, L222), `Fill` (L133).

## `Mod/Source/Patches/VisualPatches.cs`
**Тип:** `VisualPatch` (L11).  
**Методы:** `InstallTint` (L15), `TintPostfix` (L31), `InstallStringGetters` (L51), `InstallName` (L71), `InstallDescription` (L76), `InstallBindings` (L87), `ItemFieldsOf` (L110), `StoneItemFromController` (L127), `Is` (L141), `BindingPostfix` (L143), `LogCard` (L207), `LogBinding` (L220), `RollFrom` (L226), `NamePostfix` (L241), `DescriptionPostfix` (L251).

## `Mod/Source/Runtime/Armor.cs`
**Типы:** `EquippedStone` (L10), `Armor` (L20).  
**Методы:** `EquipmentSlots` (L27), `Dump` (L81), `ModsOf` (L105), `SetMod` (L122), `IsEmpty` (L132), `IsBroken` (L137), `Scan` (L144), `TotalsOf` (L169), `Eject` (L190), `GiveToPlayer` (L216), `DropAtFeet` (L228).

## `Mod/Source/Runtime/Core.cs`
**Типы:** `PsLog` (L11), `Refl` (L38), `G` (L252).  
**Методы:** `Info` (L17), `Warn` (L26), `Error` (L27), `Trace` (L28), `WarnOnce` (L31), `MethodsNamed` (L48), `FindMember` (L63), `TypeByName` (L83), `TryGet` (L100), `Get` (L117), `GetFirst` (L122), `TrySet` (L132), `Coerce` (L153), `Accepts` (L162), `TryCall` (L176), `Call` (L220), `CallBool` (L225), `ToInt` (L231), `ToFloat` (L237), `IsA` (L243), `GameManager` (L254), `World` (L259), `PrimaryPlayer` (L264), `Entity` (L270), `EntityId` (L276), `Position` (L281), `IsPlayer` (L287), `IsLocalPlayer` (L288), `IsZombie` (L289), `IsDead` (L290).

## `Mod/Source/Runtime/Runtime.cs`
**Типы:** `Runtime` (L9), `StudyFeedback` (L158), `NewLife` (L181), `PlaceholderSweep` (L296).  
**Методы:** `Tick` (L28, L167), `ResetSession` (L62, L198), `SetCVar` (L75), `GetCVar` (L82), `WriteCVar` (L89), `SyncStats` (L102), `TrackLevel` (L131), `Request` (L163), `Reset` (L164), `OnCooldown` (L202), `TryActivate` (L211), `Housekeeping` (L234), `MaxHealth` (L246), `SetHealth` (L254), `EnsureAlive` (L263), `PlaySound` (L268), `Run` (L300), `OpenPouches` (L337), `PouchCount` (L357), `ReadRoll` (L359).

## `Mod/Source/Runtime/Totals.cs`
**Типы:** `StatChannels` (L14), `StoneTotals` (L44).  
**Методы:** `CVar` (L29), `Cap` (L32), `Get` (L57), `From` (L67), `AddCh` (L80), `Add` (L85), `Clamp` (L108), `SameAs` (L117), `ToString` (L125).

## Справочник API базовой игры

Этот документ индексирует исходники **самого PowerStones**. Для API базовой игры используйте `7dtd_kit/`:

1. `7dtd_kit/README.md` и `FINDINGS.md`.
2. `7dtd_kit/00_ATLAS.md` — маршрутизация по подсистемам.
3. `7dtd_kit/7dtd_atlas/` — тематические заметки и индексы.
4. `7dtd_kit/src/` и `7dtd_kit/Config/` — конкретные игровые исходники и конфигурации.

Сверяйте заявленную версию 3.50 (build 16) с фактическим build игры. Декомпилированный код не всегда доказывает, что API доступен модам в том же виде.
