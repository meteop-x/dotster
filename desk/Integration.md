# Обновление задач из локального PowerShell

Для локального исполнителя, который получил доступ к компьютеру и разрешение вести статусы. Подставьте собственный короткий ID, уникальный для задачи. Не помещайте в аргументы ключи, личные данные или текст переписки.

```powershell
$cli = Join-Path $env:LOCALAPPDATA 'Programs\DotsterDesk\DotsterCLI.exe'
& $cli --cli task demo 'Проверка' running --detail 'Чтение' --progress 20
& $cli --cli show
```

Во время работы обновляйте карточку после каждого подтверждённого этапа. Значение `--progress unknown` очищает процент. Для отложенной задачи укажите `--resume-prompt`. Кнопки панели работают через локальные сигналы. В долгом цикле можно использовать такую функцию перед началом очередного безопасного для приостановки этапа.

```powershell
function Wait-DotsterStep([string]$Id, [string]$Title) {
    if ($Id -cnotmatch '\A[A-Za-z0-9._-]{1,80}\z') { throw 'Bad ID' }
    $hex = [BitConverter]::ToString([Text.Encoding]::ASCII.GetBytes($Id)).Replace('-','')
    $file = Join-Path $env:LOCALAPPDATA "Dotster\Desk\control-$hex.txt"
    $cli = Join-Path $env:LOCALAPPDATA 'Programs\DotsterDesk\DotsterCLI.exe'
    $paused = $false
    while (Test-Path -LiteralPath $file) {
        $signal = [IO.File]::ReadAllText($file).Trim()
        if ($signal -in @('resume','')) { break }
        if ($signal -ne 'pause') { throw 'Unknown control signal' }
        if (-not $paused) {
            & $cli --cli task $Id $Title deferred --detail 'Пауза подтверждена'
            if ($LASTEXITCODE) { throw 'Status update failed' }
            $paused = $true
        }
        Start-Sleep -Seconds 2
    }
    if ($paused) {
        & $cli --cli task $Id $Title running --detail 'Работа возобновлена'
        if ($LASTEXITCODE) { throw 'Status update failed' }
    }
}
Wait-DotsterStep 'demo' 'Проверка'
& $cli --cli task demo 'Проверка' complete --detail 'Проверка завершена'
```

Управление добровольное. До получения паузы завершается текущий шаг. Снятие запроса также разблокирует ожидающий цикл. Для приложений, которым недопустим перерыв в работе, такой цикл применять нельзя. Облачные задачи ChatGPT и процессы Windows панель не останавливает.
