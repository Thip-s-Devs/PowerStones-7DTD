# PowerStones 0.4.2 — «Камни силы»

Мод для 7 Days to Die V3.5. Runtime-пакет содержит DLL, игровые конфигурации и иконки. Полный репозиторий и актуальный статус разработки: [PowerStones-7DTD](https://github.com/Thip-s-Devs/PowerStones-7DTD).

## Установка

Скопируйте содержимое папки `Mod/` в отдельную папку мода под `<игра>/Mods/PowerStones/`. Нужен установленный Harmony-мод `0_TFP_Harmony`. Не копируйте в игровой каталог исходники, инструменты или документацию.

## Сборка

Единственный C# project находится в `Mod/Source/PowerStones.csproj`; сборка выдаёт `Mod/PowerStones.dll`:

```powershell
dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"
```

## Функции, описанные исходниками версии 0.4.2

- Камни трёх размеров с 1–5 звёздами, бафами и сохранёнными metadata.
- Изучение неизвестной заготовки, разборка камня через Scrap и установка камня в броню.
- Удача игрока, зелье удачи, бафы «Удача» и Soft Pity для генерации.
- Мешочки зомби, бонус Коллекционера и вампиризм.
- Команды диагностики и симуляции находятся в `Mod/Source/Commands/`.

Это перечень возможностей по коду и документации. Сборка против DLL целевой игры и игровые сценарии подтверждаются только отдельным фактическим запуском; актуальную отметку см. в `AI/CURRENT_STATUS.md`.

## Проверки и публикация игрового ZIP

Из корня репозитория:

```powershell
python Mod/Tools/gen_buffs.py --check
python Scripts/validate_project.py
python Scripts/package_mod.py --check
python Scripts/package_mod.py
```

Упаковщик включает только `ModInfo.xml`, `PowerStones.dll`, `Config/` и `UIAtlases/`. Он не включает C# исходники, тесты, инструменты, README и AI-документацию.

Подробности изменений смотрите в корневом `CHANGELOG.md`; текущий статус и известные ограничения — в `AI/CURRENT_STATUS.md`.
