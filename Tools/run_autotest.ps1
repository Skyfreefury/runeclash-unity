# Genera el prototipo, compila la build de Windows y lanza la prueba automática.
$t = "D:\Progamas de Windows\Unity\temp"; $env:TEMP = $t; $env:TMP = $t
$u = "D:\Progamas de Windows\Unity\Editores\6000.3.29f1\Editor\Unity.exe"
$proj = "D:\Proyectos\runeclash-unity"
foreach ($m in "PrototypeSetup.Run", "BuildTools.BuildWindows") {
  $log = "$proj\Logs\$m.log"
  Start-Process $u -ArgumentList '-batchmode','-quit','-projectPath',"`"$proj`"",'-executeMethod',$m,'-logFile',"`"$log`"" -Wait -NoNewWindow
  Select-String -Path $log -Pattern "error CS|\[PrototypeSetup\]|\[BuildTools\]|Exception:|NullReference" | ForEach-Object { $_.Line } | Select-Object -Unique
}
$shot = "$proj\Builds\autotest"; $alog = "$proj\Builds\autotest.log"
Remove-Item "$shot*.png" -ErrorAction SilentlyContinue
Start-Process "$proj\Builds\Windows\Runeclash.exe" -ArgumentList '-autotest','-matchseconds','240','-shot',"`"$shot`"",'-logFile',"`"$alog`"" -Wait
Select-String -Path $alog -Pattern "\[AutoTest\]|Exception|NullReference" | ForEach-Object { $_.Line } | Select-Object -Unique
"C libre: {0} GB" -f [math]::Round((Get-PSDrive C).Free/1GB,2)
