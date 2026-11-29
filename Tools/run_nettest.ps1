# Genera el prototipo, compila la build y lanza 2 instancias en este PC: anfitrión y cliente.
# Cada una juega con su héroe manejado por un bot y escribe la tabla final en su log.
param([int]$MatchSeconds = 60, [int]$Bots = 2, [int]$Mode = 0, [int]$Map = 0, [float]$LeaveAfter = -1, [switch]$SkipBuild, [switch]$Spread, [int]$Offset = 0, [switch]$Relay)
$t = "D:\Progamas de Windows\Unity\temp"; $env:TEMP = $t; $env:TMP = $t
$u = "D:\Progamas de Windows\Unity\Editores\6000.3.29f1\Editor\Unity.exe"
$proj = "D:\Proyectos\runeclash-unity"
if (-not $SkipBuild) {
  foreach ($m in "PrototypeSetup.Run", "BuildTools.BuildWindows") {
    $log = "$proj\Logs\$m.log"
    Start-Process $u -ArgumentList '-batchmode','-quit','-projectPath',"`"$proj`"",'-executeMethod',$m,'-logFile',"`"$log`"" -Wait -NoNewWindow
    Select-String -Path $log -Pattern "error CS|\[PrototypeSetup\]|\[BuildTools\]|Exception:|NullReference" | ForEach-Object { $_.Line } | Select-Object -Unique
  }
}
$exe = "$proj\Builds\Windows\Runeclash.exe"
$shot = "$proj\Builds\net_m$Mode"
Remove-Item "$shot*.png" -ErrorAction SilentlyContinue
$hostLog = "$proj\Builds\net_host.log"; $clientLog = "$proj\Builds\net_client.log"
$extra = @(); if ($Spread) { $extra = @("-spreadclasses", "-classoffset", "$Offset") }
# -Relay: la sala va por los servidores de Unity Relay con código, como entre casas distintas.
$relayArgs = @(); if ($Relay) { $relayArgs = @("-relaycode", "`"$proj\Builds\relay_code.txt`"") }
$h = Start-Process $exe -ArgumentList (@('-autotest','-role','host','-waitclients','1','-bots',"$Bots",'-mode',"$Mode",'-map',"$Map",'-matchseconds',"$MatchSeconds",'-shot',"`"$shot`"",'-logFile',"`"$hostLog`"",'-screen-width','960','-screen-height','540') + $extra + $relayArgs) -PassThru
Start-Sleep -Seconds 3
$c = Start-Process $exe -ArgumentList (@('-autotest','-role','client','-leaveafter',"$LeaveAfter",'-shot',"`"$shot`"",'-logFile',"`"$clientLog`"",'-screen-width','960','-screen-height','540') + $relayArgs) -PassThru
$h.WaitForExit(); $c.WaitForExit()
foreach ($f in $hostLog, $clientLog) {
  Select-String -Path $f -Pattern "\[AutoTest\]|\[Relay\]|Exception|NullReference|\[Netcode\].*(Error|error)" | ForEach-Object { $_.Line } | Select-Object -Unique -First 40
}
"C libre: {0} GB" -f [math]::Round((Get-PSDrive C).Free/1GB,2)
