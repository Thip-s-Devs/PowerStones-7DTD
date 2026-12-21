[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$RepositoryPath = 'D:\PowerStones-7DTD'
)

$ErrorActionPreference = 'Stop'
$PatchRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$FilesRoot = Join-Path $PatchRoot 'Files'
$ExpectedHead = 'b424b14ed4e146d069d175de39ed6145304d0d8d'
$ExpectedOrigin = 'https://github.com/Thip-s-Devs/PowerStones-7DTD.git'

function Invoke-GitText {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$GitArgs)
    $result = & git -C $RepositoryPath @GitArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Git command failed: git $($GitArgs -join ' ')"
    }
    return (($result -join [Environment]::NewLine).Trim())
}

function Get-RelativeFiles {
    param([string]$Directory)
    Get-ChildItem -LiteralPath $Directory -File -Recurse | ForEach-Object {
        $_.FullName.Substring($Directory.Length).TrimStart('\')
    }
}

if (-not (Test-Path -LiteralPath $FilesRoot -PathType Container)) {
    throw "Patch files folder not found: $FilesRoot"
}
if (-not (Test-Path -LiteralPath (Join-Path $RepositoryPath '.git'))) {
    throw "Not a Git repository: $RepositoryPath"
}

$origin = Invoke-GitText remote get-url origin
$branch = Invoke-GitText branch --show-current
$head = Invoke-GitText rev-parse HEAD
$actualOrigin = ($origin.TrimEnd('/') -replace '\.git$', '').ToLowerInvariant()
$expectedOrigin = ($ExpectedOrigin -replace '\.git$', '').ToLowerInvariant()
if ($actualOrigin -ne $expectedOrigin) {
    throw "Unexpected origin '$origin'. Expected '$ExpectedOrigin'. No files were changed."
}
if ($branch -ne 'main') {
    throw "Current branch is '$branch'. This patch is prepared for main. Switch only after protecting local work; no files were changed."
}
if ($head -ne $ExpectedHead) {
    throw "HEAD is '$head', but this patch was audited for '$ExpectedHead'. Refresh/reconcile the patch before applying. No files were changed."
}
if (Test-Path -LiteralPath (Join-Path $RepositoryPath 'Source')) {
    throw 'A root-level Source folder still exists locally, although it is deleted in this main commit. Inspect it before applying the patch. No files were changed.'
}
if (-not (Test-Path -LiteralPath (Join-Path $RepositoryPath 'Mod/Source/PowerStones.csproj') -PathType Leaf)) {
    throw 'The canonical Mod/Source/PowerStones.csproj is missing. No files were changed.'
}

# Protect any user edits to paths this patch replaces or deletes.
$targetPaths = @(
    'README.md',
    'PUBLISH_TO_GITHUB.md',
    'CHANGELOG.md',
    'Mod/README.md',
    'Mod/Config/loot.xml',
    'AI/AI_START_HERE.md',
    'AI/AI_DEVELOPER_INSTRUCTIONS.md',
    'AI/API_REFERENCE_INDEX.md',
    'AI/ARCHITECTURE.md',
    'AI/CURRENT_STATUS.md',
    'AI/DECISIONS.md',
    'AI/FILE_INDEX.md',
    'AI/LOCAL_REFERENCE_SETUP.md',
    'AI/MODDING_RULES.md',
    'AI/PROJECT_CONTEXT.md',
    'AI/SYSTEMS_INDEX.md',
    'AI/TESTING.md',
    'AI/WORKFLOW.md',
    'Scripts/validate_project.py',
    'Scripts/package_mod.py',
    'Scripts/publish_to_github.ps1',
    'Tools/gen_buffs.py',
    'Mod/Tools/gen_buffs.py',
    'Tools/Tests/Harness.cs',
    'Tools/Tests/GameStubs.cs'
)
$status = Invoke-GitText status --porcelain -- @targetPaths
if (-not [string]::IsNullOrWhiteSpace($status)) {
    throw "Target files have local changes. Preserve/reconcile them before applying:`n$status`nNo files were changed."
}

# Only delete the two known stale duplicate test files; stop if either differs from the audited main blob.
$staleHashes = @{
    'Tools/Tests/Harness.cs' = '5106633abbb721a31314b0a7aea261c11cbd74fb'
    'Tools/Tests/GameStubs.cs' = 'f7d64924134e8a001cd07ce84e539060a2b18fed'
}
foreach ($entry in $staleHashes.GetEnumerator()) {
    $full = Join-Path $RepositoryPath ($entry.Key -replace '/', '\')
    if (Test-Path -LiteralPath $full -PathType Leaf) {
        $actual = Invoke-GitText rev-parse "HEAD:$($entry.Key)"
        if ($actual -ne $entry.Value) {
            throw "Refusing to delete locally different duplicate file '$($entry.Key)'. No files were changed."
        }
    }
}

$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$backupRoot = Join-Path $env:TEMP "PowerStones_RepoFix_Backup_$stamp"
$Utf8NoBom = New-Object System.Text.UTF8Encoding -ArgumentList $false
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null

# Back up every target that exists before writing anything.
foreach ($relative in $targetPaths) {
    $source = Join-Path $RepositoryPath $relative
    if (Test-Path -LiteralPath $source -PathType Leaf) {
        $backup = Join-Path $backupRoot $relative
        $parent = Split-Path -Parent $backup
        if (-not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
        Copy-Item -LiteralPath $source -Destination $backup -Force
    }
}

try {
    # Copy the patch's mirrored repository tree.
    foreach ($relative in (Get-RelativeFiles -Directory $FilesRoot)) {
        $source = Join-Path $FilesRoot $relative
        $destination = Join-Path $RepositoryPath $relative
        $parent = Split-Path -Parent $destination
        if (-not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
        Copy-Item -LiteralPath $source -Destination $destination -Force
    }

    # Add a current-state override to the long historical context document without deleting its useful history.
    $contextPath = Join-Path $RepositoryPath 'AI/PROJECT_CONTEXT.md'
    $context = Get-Content -LiteralPath $contextPath -Raw -Encoding UTF8
    $marker = '## Актуальное дополнение: структура и состояние на 19 декабря 2026 года'
    if (-not $context.Contains($marker)) {
        $addition = @'

## Актуальное дополнение: структура и состояние на 19 декабря 2026 года

Это дополнение имеет приоритет над более старыми статусными утверждениями в последующих исторических разделах этого документа.

- Проверенный `main` на момент аудита: `b424b14ed4e146d069d175de39ed6145304d0d8d`.
- Ветка `main` больше не содержит корневой `Source/`. Единственные актуальные исходники C# — `Mod/Source/`; единственный проект — `Mod/Source/PowerStones.csproj`.
- `Mod/ModInfo.xml` и `Mod/Source/Patches/Hooks.cs` содержат версию `0.4.1`; `Hooks` регистрирует `actions`.
- В `Mod/Source/Patches/ActionPatches.cs` находятся обработчик действий и `Disassembler.Rewrite`; `Mod/Source/Runtime/Runtime.cs` содержит обработку `powerStonePouchOpened`.
- Генератор `Mod/Tools/gen_buffs.py` — канонический. Корневой `Tools/gen_buffs.py` — совместимая точка входа.
- Актуальные C# тесты — `Mod/Tools/Tests/`; прежние корневые `Tools/Tests/` были дубликатами старой копии.
- Сборка выполняется из корня командой `dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir=...` и должна выдавать `Mod/PowerStones.dll`.
- Игровой release ZIP содержит только `ModInfo.xml`, `PowerStones.dll`, `Config/**` и `UIAtlases/**`. Исходники и инструменты не входят.
- Ранее приведённые в исторических разделах commit SHA `3e720927...` и утверждения о том, что в `main` отсутствуют ActionPatches/Scrap/pouch handlers, относятся к состоянию 17 декабря и больше не описывают текущий `main`.
- Подробная актуальная сверка и непроверенные игровые сценарии приведены в `AI/CURRENT_STATUS.md`.

Исторические ссылки на `Source/` в старых материалах следует читать как пути прежней структуры. Не использовать их в новых командах, индексах или инструкциях.

---
'@
        $firstNewline = $context.IndexOf("`n")
        if ($firstNewline -ge 0) {
            $context = $context.Insert($firstNewline + 1, $addition)
        } else {
            $context = $context + $addition
        }
        [System.IO.File]::WriteAllText($contextPath, $context, $Utf8NoBom)
    }

    # Correct paths and build/generator commands in the existing mod manual, retaining its historical feature notes.
    $modReadmePath = Join-Path $RepositoryPath 'Mod/README.md'
    if (Test-Path -LiteralPath $modReadmePath) {
        $modReadme = Get-Content -LiteralPath $modReadmePath -Raw -Encoding UTF8
        # Paths such as Source/ and Tools/ in this nested README are relative to Mod/.
        # Only shell commands are written from the repository root.
        $modReadme = $modReadme.Replace('dotnet build Source -c Release', 'dotnet build Mod/Source/PowerStones.csproj -c Release')
        $modReadme = [regex]::Replace($modReadme, '(?m)^    dotnet build Mod/Source/PowerStones\.csproj', "Из корня репозитория:`n`n    dotnet build Mod/Source/PowerStones.csproj", 1)
        $modReadme = $modReadme.Replace('python3 Tools/gen_buffs.py', 'python Mod/Tools/gen_buffs.py')
        $structurePattern = '(?s)(## Структура\s*\r?\n\s*```)[\s\S]*?(\r?\n```)' 
        $structureReplacement = @'
## Структура

Игровая папка, которая устанавливается в `7 Days To Die/Mods/`:

```text
PowerStones/
  ModInfo.xml
  PowerStones.dll
  Config/
    items.xml
    item_modifiers.xml
    buffs.xml
    loot.xml
    recipes.xml
    Localization.csv
  UIAtlases/ItemIconAtlas/
    powerStoneSmall.png
    powerStoneMedium.png
    powerStoneLarge.png
    powerStoneUnknown.png
    powerStoneShard.png
    powerStonePouch.png
```

В репозитории разработчика исходники находятся в `Mod/Source/`, а генератор и тестовый Harness — в `Mod/Tools/`. Эти каталоги не входят в игровой ZIP. Указанные ниже пути `Source/...` и `Tools/...` в исторических разделах этой документации относятся к папкам внутри `Mod/`.
'@
        # Avoid applying the block rewrite if the file no longer has the audited section shape.
        if ($modReadme -match $structurePattern) {
            $modReadme = [regex]::Replace($modReadme, $structurePattern, [System.Text.RegularExpressions.MatchEvaluator]{ param($m) $structureReplacement.Trim() }, 1)
        }
        [System.IO.File]::WriteAllText($modReadmePath, $modReadme, $Utf8NoBom)
    }

    # Append a dated changelog entry once.
    $changePath = Join-Path $RepositoryPath 'CHANGELOG.md'
    $change = Get-Content -LiteralPath $changePath -Raw -Encoding UTF8
    $changeMarker = '## Repository layout and release validation — 2026-12-19'
    if (-not $change.Contains($changeMarker)) {
        $changeEntry = @'

## Repository layout and release validation — 2026-12-19

- Зафиксирована единая структура исходников: `Mod/Source/` и единственный проект `Mod/Source/PowerStones.csproj`; корневой `Source/` не восстанавливается.
- Исправлен валидатор: проверяет текущий путь проекта, наличие `ActionPatches`, тестов и runtime-иконок, согласованность `ModInfo.xml` и `Hooks.Version`, канонический генератор и состав release ZIP.
- Канонический генератор перемещён в `Mod/Tools/gen_buffs.py`; `Tools/gen_buffs.py` оставлен совместимым wrapper.
- Упаковщик теперь включает только runtime-файлы: `ModInfo.xml`, `PowerStones.dll`, `Config/**` и `UIAtlases/**`. Исходники, инструменты, README и тесты исключены.
- Старые дубли C# Harness/GameStubs в корневом `Tools/Tests/` удалены; актуальная тестовая копия находится в `Mod/Tools/Tests/`.
- Устаревший `Scripts/publish_to_github.ps1` больше не делает автоматический push сразу двух веток; он перенаправляет в Git Menu.
- Исправлен комментарий в `Mod/Config/loot.xml`: `powerStoneUnknown` остаётся неизвестным в контейнере и проходит изучение только после действия игрока.
- Обновлены AI-документы, индексы, инструкции сборки и описание структуры репозитория.
- Статический CI до исправления подтверждал корректность XML/CSV и генератора; падение было вызвано единственной ошибкой `MISSING: Source/PowerStones.csproj`. После применения patch требуется новый запуск CI.
- Сборка DLL и запуск игры этим документационным/структурным патчем не подтверждаются.
'@
        [System.IO.File]::AppendAllText($changePath, $changeEntry, $Utf8NoBom)
    }

    # Remove only the two known byte-for-byte stale duplicate test files.
    foreach ($relative in $staleHashes.Keys) {
        $full = Join-Path $RepositoryPath ($relative -replace '/', '\\')
        if (Test-Path -LiteralPath $full -PathType Leaf) {
            Remove-Item -LiteralPath $full -Force
        }
    }

    Write-Host 'Patch files copied and documentation reconciled.' -ForegroundColor Green
    Write-Host "Backup: $backupRoot"
    Write-Host 'No git add, commit, push, branch switch, or force operation was performed.' -ForegroundColor Yellow
    Write-Host ''
    Write-Host 'Next checks from the repository root:' -ForegroundColor Cyan
    Write-Host '  python Mod/Tools/gen_buffs.py --check'
    Write-Host '  python Scripts/validate_project.py'
    Write-Host '  python Scripts/package_mod.py --check'
    Write-Host '  dotnet build Mod/Source/PowerStones.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\7 Days To Die"'
    Write-Host ''
    Write-Host (Invoke-GitText status -sb)
}
catch {
    Write-Host "PATCH FAILED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Backups are available at: $backupRoot" -ForegroundColor Yellow
    Write-Host 'No Git commit or push was attempted. If files were copied before the failure, restore from the backup folder.' -ForegroundColor Yellow
    throw
}
