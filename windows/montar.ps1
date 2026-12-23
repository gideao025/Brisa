# Monta o Brisa para Windows (x64 e ARM64 ficam em pastas separadas em dist\).
#   .\montar.ps1            monta para este PC e abre
#   .\montar.ps1 -Pacote    gera dist\Brisa-<versão>-win-x64.zip e dist\Brisa-<versão>-win-arm64.zip
# Precisa do .NET SDK 10 (winget install Microsoft.DotNet.SDK.10). Quem só usa o app precisa do
# .NET Desktop Runtime 10 e do WebView2 Runtime (já vem no Windows 11).
param([switch]$Pacote)
$ErrorActionPreference = 'Stop'
$aqui = $PSScriptRoot
$versao = ([xml](Get-Content "$aqui\Brisa.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$arqs = if ($Pacote) { 'win-x64', 'win-arm64' } else { if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'win-arm64' } else { 'win-x64' } }

foreach ($rid in $arqs) {
  $saida = "$aqui\dist\Brisa-$rid"
  # pasta nova a cada montagem: o zip leva só o que este publish gerou
  Remove-Item $saida -Recurse -Force -ErrorAction SilentlyContinue
  dotnet publish "$aqui\Brisa.csproj" -c Release -r $rid --self-contained false -p:PublishSingleFile=true -p:PublishReadyToRun=true -o $saida
  if ($LASTEXITCODE -ne 0) { throw "a montagem falhou ($rid)" }
  Remove-Item "$saida\*.pdb" -ErrorAction SilentlyContinue
  if ($Pacote) { Compress-Archive -Path "$saida\*" -DestinationPath "$aqui\dist\Brisa-$versao-$rid.zip" -Force }
}
if (-not $Pacote) { Start-Process "$aqui\dist\Brisa-$($arqs[0])\Brisa.exe" }
