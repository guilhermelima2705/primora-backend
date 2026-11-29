$ErrorActionPreference = 'Stop'
$secretPath = Join-Path $PSScriptRoot '..\.secrets\primora_app_password'
if (-not (Test-Path -LiteralPath $secretPath)) { throw 'Senha local não encontrada.' }
$databasePassword = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $secretPath)).Trim()
$builder = [System.Data.Common.DbConnectionStringBuilder]::new()
$builder['Host'] = '127.0.0.1'
$builder['Port'] = 5433
$builder['Database'] = 'primora_gestao_demo'
$builder['Username'] = 'primora_app'
$builder['Password'] = $databasePassword
$env:ConnectionStrings__Primora = $builder.get_ConnectionString()
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
Write-Host 'Destino selecionado: loopback 127.0.0.1:5433 / primora_gestao_demo. Credencial omitida.'
