<#
.SYNOPSIS
  Roda os testes EditMode do projeto no Unity em modo batch e mostra o resumo.

.DESCRIPTION
  Precisa do editor FECHADO para este projeto (a Unity não abre o mesmo projeto duas vezes).
  Acha o Unity pela versão em ProjectSettings/ProjectVersion.txt nas pastas padrão do Unity Hub.
  Resultado: Logs/testes-editmode.xml (NUnit) e Logs/testes-editmode.log (log do editor).

.PARAMETER UnityExe
  Caminho do Unity.exe. Se omitido, usa a variável UNITY_EXE ou procura no Unity Hub.

.PARAMETER Platform
  EditMode (padrão) ou PlayMode.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools/rodar-testes.ps1
#>
param(
    [string]$UnityExe = $env:UNITY_EXE,
    [ValidateSet('EditMode', 'PlayMode')]
    [string]$Platform = 'EditMode'
)

$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

function Find-Unity {
    $versionFile = Join-Path $projectPath 'ProjectSettings/ProjectVersion.txt'
    $wanted = $null
    if (Test-Path $versionFile) {
        $line = Get-Content $versionFile | Where-Object { $_ -match '^m_EditorVersion:\s*(\S+)' } | Select-Object -First 1
        if ($line -match '^m_EditorVersion:\s*(\S+)') { $wanted = $Matches[1] }
    }

    $roots = @(
        (Join-Path $env:ProgramFiles 'Unity\Hub\Editor'),
        'C:\Program Files\Unity\Hub\Editor'
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -Unique

    foreach ($root in $roots) {
        if ($wanted) {
            $exact = Join-Path $root "$wanted\Editor\Unity.exe"
            if (Test-Path $exact) { return $exact }
        }
        # Qualquer 6000.0.x serve (o README aceita outra versão 6000.0.x).
        $candidate = Get-ChildItem $root -Directory -Filter '6000.0.*' -ErrorAction SilentlyContinue |
            Sort-Object Name -Descending |
            ForEach-Object { Join-Path $_.FullName 'Editor\Unity.exe' } |
            Where-Object { Test-Path $_ } |
            Select-Object -First 1
        if ($candidate) { return $candidate }
    }
    return $null
}

if (-not $UnityExe) { $UnityExe = Find-Unity }
if (-not $UnityExe -or -not (Test-Path $UnityExe)) {
    Write-Host 'Não achei o Unity 6000.0.x. Passe o caminho com -UnityExe "C:\...\Unity.exe" ou defina UNITY_EXE.' -ForegroundColor Red
    exit 3
}

if (Test-Path (Join-Path $projectPath 'Temp\UnityLockfile')) {
    $editorOpen = Get-Process -Name 'Unity' -ErrorAction SilentlyContinue
    if ($editorOpen) {
        Write-Host 'O editor da Unity parece estar aberto com este projeto. Feche-o ou rode pelo Test Runner (Window > General > Test Runner).' -ForegroundColor Yellow
        exit 3
    }
}

$logsDir = Join-Path $projectPath 'Logs'
New-Item -ItemType Directory -Force -Path $logsDir | Out-Null
$name = 'testes-' + $Platform.ToLower()
$resultsXml = Join-Path $logsDir "$name.xml"
$logFile = Join-Path $logsDir "$name.log"
Remove-Item $resultsXml -ErrorAction SilentlyContinue

Write-Host "Unity: $UnityExe"
Write-Host "Rodando testes $Platform (pode levar alguns minutos na primeira vez)..."

$unityArgs = @(
    '-batchmode', '-nographics',
    '-projectPath', "`"$projectPath`"",
    '-runTests', '-testPlatform', $Platform,
    '-testResults', "`"$resultsXml`"",
    '-logFile', "`"$logFile`""
)
$proc = Start-Process -FilePath $UnityExe -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow
$code = $proc.ExitCode

if (-not (Test-Path $resultsXml)) {
    Write-Host "A Unity terminou (código $code) sem gerar resultados. Provável erro de compilação." -ForegroundColor Red
    $errors = Select-String -Path $logFile -Pattern 'error CS\d+' -ErrorAction SilentlyContinue |
        ForEach-Object { $_.Line.Trim() } | Select-Object -Unique -First 20
    if ($errors) { Write-Host 'Erros de compilação:'; $errors | ForEach-Object { Write-Host "  $_" } }
    else { Write-Host "Veja o log: $logFile" }
    exit 3
}

[xml]$xml = Get-Content $resultsXml
$run = $xml.'test-run'
Write-Host ''
Write-Host ("Total: {0}  Passaram: {1}  Falharam: {2}  Ignorados: {3}" -f $run.total, $run.passed, $run.failed, $run.skipped)

$failed = $xml.SelectNodes("//test-case[@result='Failed']")
foreach ($case in $failed) {
    Write-Host ''
    Write-Host "FALHOU: $($case.fullname)" -ForegroundColor Red
    $node = $case.SelectSingleNode('failure/message')
    $msg = if ($node) { $node.InnerText } else { $null }
    if ($msg) { Write-Host ('  ' + $msg.Trim()) }
}

if ([int]$run.failed -gt 0) { exit 2 }
Write-Host 'Todos os testes passaram.' -ForegroundColor Green
exit 0
