# Equilibrio: varias partidas en red con una clase por bot (-spreadclasses) y bajas medias por héroe de cada clase.
# Cada partida empieza los bots 8 clases más allá, así 3 partidas cubren las 14 clases.
param([int]$Runs = 3, [int]$MatchSeconds = 120, [int]$Map = 0, [switch]$SkipBuild, [int]$ClassCount = 14)
$proj = "D:\Proyectos\runeclash-unity"
$kills = @{}; $deaths = @{}; $count = @{}
for ($i = 0; $i -lt $Runs; $i++) {
  $skip = $SkipBuild -or $i -gt 0
  & "$proj\Tools\run_nettest.ps1" -MatchSeconds $MatchSeconds -Bots 8 -Map $Map -Spread -Offset (($i * 8) % $ClassCount) -SkipBuild:$skip | Out-Null
  foreach ($line in Select-String -Path "$proj\Builds\net_host.log" -Pattern "host: TABLA") {
    $p = $line.Line -split '\|'
    $cls = $p[2]
    $k = [int]($p[3] -replace 'bajas=', ''); $d = [int]($p[4] -replace 'muertes=', '')
    $kills[$cls] += $k; $deaths[$cls] += $d; $count[$cls] += 1
  }
  Select-String -Path "$proj\Builds\net_host.log", "$proj\Builds\net_client.log" -Pattern "Exception|HABILIDADES" | ForEach-Object { $_.Line } | Select-Object -First 4
}
$kills.Keys | Sort-Object { -$kills[$_] / $count[$_] } | ForEach-Object {
  "{0,-12} bajas {1,5:0.0}  muertes {2,5:0.0}  ({3} héroes)" -f $_, ($kills[$_] / $count[$_]), ($deaths[$_] / $count[$_]), $count[$_]
}
