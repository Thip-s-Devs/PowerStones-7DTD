# Индекс файлов репозитория

> Навигационная сводка; полный список путей берите из текущего Git tree. Корневая папка `Source/` удаляется как устаревшая копия. Исходники C# — `Mod/Source/`.

```text
PowerStones-7DTD/
  .github/workflows/validate.yml
  7dtd_kit/                      # read-only справочник базовой игры
  AI/
    AI_START_HERE.md
    NEW_ACCOUNT_CONTEXT.md
    AI_DEVELOPER_INSTRUCTIONS.md
    API_REFERENCE_INDEX.md
    ARCHITECTURE.md
    CURRENT_STATUS.md
    DECISIONS.md
    FILE_INDEX.md
    LOCAL_REFERENCE_SETUP.md
    PROJECT_CONTEXT.md
    SYSTEMS_INDEX.md
    TESTING.md
    WORKFLOW.md
    Archive/
  Mod/
    Config/
      blocks.xml
      recipes.xml
      XUi/                      # окно станции и XUI-контроллер
      XUi_InGame/               # группы окон игры
    UIAtlases/ItemIconAtlas/
    ModInfo.xml
    PowerStones.dll
    README.md
    Source/
      Commands/
      Generation/
      Patches/
      Runtime/
        StoneWorkshop.cs
        WorkshopUi.cs
      PowerStones.csproj
    Tools/
      gen_buffs.py
      Tests/
        Harness.cs
        GameStubs.cs
  Scripts/
    GIT_MENU.ps1
    COMMIT_DEV.ps1
    validate_project.py
    package_mod.py
    publish_to_github.ps1
  Tests/Fixtures/
  Tools/
    gen_buffs.py               # compatibility wrapper
```

## Назначение

- `Mod/Source/` — единственные актуальные исходники C# и единственный `.csproj`.
- `Mod/Config/` и `Mod/UIAtlases/` — runtime-ресурсы игрового мода.
- `Mod/PowerStones.dll` — собранная DLL, устанавливаемая в игру.
- `Mod/Tools/` — канонический генератор `buffs.xml` и актуальный Harness с заглушками.
- `Scripts/` — проверка и упаковка runtime-пакета, а также меню локального Git.
- `Tools/gen_buffs.py` — старый путь запуска, оставленный как wrapper к `Mod/Tools/gen_buffs.py`.
- `Tests/Fixtures/` — текстовые фикстуры.
- `7dtd_kit/` — справочник базовой игры, read-only и не часть мода.

Корневой `Tools/Tests/` с устаревшими копиями Harness/GameStubs удалён из актуальной структуры после переноса единственной тестовой базы в `Mod/Tools/Tests/`.
