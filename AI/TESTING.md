# Тестирование PowerStones

## Уровни проверки

1. **Статические проверки:** XML well-formed, CSV-таблицы корректны, обязательные runtime/source файлы присутствуют, `ModInfo.xml` совпадает с `Hooks.Version`, `buffs.xml` соответствует каноническому генератору, release ZIP не содержит developer files.
2. **Тесты чистой логики:** генерация, диапазоны, пулы, metadata round-trip, агрегирование и ограничения — `Mod/Tools/Tests/Harness.cs` с `GameStubs.cs`.
3. **Сборка DLL:** `dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir=...`; необходимы целевые игровые Managed DLL и Harmony.
4. **Проверка в игре:** загрузка мода и каждого Harmony hook, XML, предметы/лут/UI, сохранение, инвентарь, Scrap, мешочки, мультиплеер и dedicated server — ручные сценарии.

## Команды из корня

```powershell
python Mod/Tools/gen_buffs.py --check
python Scripts/validate_project.py
python Scripts/package_mod.py --check

dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"
```

Для создания игрового архива:

```powershell
python Scripts/package_mod.py
```

## Канонические тестовые файлы

- `Mod/Tools/Tests/Harness.cs` — актуальный Harness.
- `Mod/Tools/Tests/GameStubs.cs` — заглушки API игры/Unity/Harmony для компиляции и тестов чистой логики.
- `Tests/Fixtures/stonetest_expected.txt` — текстовый fixture.

Старые дубли в корневом `Tools/Tests/` не использовать; актуальные тестовые исходники находятся в `Mod/Tools/Tests/`.

## Ограничения

- В репозитории есть `Harness.cs` и `GameStubs.cs`, но отдельный `.csproj`/runner, который собирает и запускает Harness, пока не настроен. Поэтому его нельзя считать автоматически запускаемым unit-test suite; не заявляй `ALL PASS`, пока не оформлен и не выполнен отдельный запуск.
- Наличие Harness не означает, что он был запущен. Перед отчётом указывай конкретный запуск и результат.
- Заглушки не являются заменой DLL игры и не подтверждают правильность игровых API.
- GitHub Actions запускает только статический Python/XML/CSV валидатор и проверку состава архива. C# Harness сейчас не привязан к CI; это отдельная задача инфраструктуры тестирования. Это не сборка C# и не игровой тест.
- В текущем аудите сборка и in-game запуск не выполнялись.

## Обязательный отчёт по каждому патчу

Укажи изменённые файлы, статические проверки, команду/результат сборки, unit/integration тесты, ручные игровые сценарии, ограничения и всё, что не удалось проверить.
