[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string]$RepositoryUrl = 'https://github.com/Thip-s-Devs/PowerStones-7DTD.git'
)

$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $RepoRoot
$ExpectedRemote = 'https://github.com/Thip-s-Devs/PowerStones-7DTD.git'

Write-Host 'Старый скрипт первичной публикации отключён.' -ForegroundColor Yellow
Write-Host 'Он отправлял сразу обе ветки main и dev без покоммитного выбора.'

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'Git не найден. Установите Git for Windows.'
}

$inside = & git rev-parse --is-inside-work-tree
if ($LASTEXITCODE -ne 0 -or $inside -ne 'true') {
    throw 'Текущая папка не является Git-репозиторием.'
}

$origin = & git remote get-url origin 2>$null
if ($LASTEXITCODE -ne 0 -or -not $origin) {
    throw 'Remote origin не настроен. Не публикую автоматически; настройте и проверьте его вручную.'
}

$normalize = { param([string]$Url) return (($Url.Trim().TrimEnd('/').ToLowerInvariant()) -replace '\.git$', '') }
if ((& $normalize (($origin -join '').Trim())) -ne (& $normalize $ExpectedRemote)) {
    throw "origin не совпадает с основным репозиторием. Текущий: $origin; ожидаемый: $ExpectedRemote"
}

if ((& $normalize $RepositoryUrl) -ne (& $normalize $ExpectedRemote)) {
    throw "Этот репозиторий уже настроен на $ExpectedRemote. Не пытайтесь использовать устаревший сценарий первичной публикации для другого адреса."
}

Write-Host ''
Write-Host 'Для обычной публикации используйте единое меню:' -ForegroundColor Cyan
Write-Host '  .\Scripts\GIT_MENU.ps1'
Write-Host ''
Write-Host '[1] Commit + push в main'
Write-Host '[2] Commit + push в dev'
Write-Host '[3] Fast-forward перенос dev -> main'
Write-Host 'Никакие Git-изменения этим устаревшим скриптом не выполнялись.' -ForegroundColor Green
