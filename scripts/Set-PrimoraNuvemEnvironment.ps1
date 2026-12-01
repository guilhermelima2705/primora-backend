[CmdletBinding()]
param([ValidateSet('admin','api')][string]$Perfil='admin')
$ErrorActionPreference='Stop'
$repoNuvem=Split-Path -Parent $PSScriptRoot
$arquivoNuvem=Join-Path $repoNuvem ('.secrets/neon-demo-'+$Perfil+'.dpapi')
if(!(Test-Path -LiteralPath $arquivoNuvem)){throw 'Credencial do ambiente isolado não encontrada.'}
$seguroNuvem=(Get-Content -LiteralPath $arquivoNuvem -Raw).Trim() | ConvertTo-SecureString
$ptrNuvem=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($seguroNuvem)
try { $env:ConnectionStrings__Primora=[Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptrNuvem) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptrNuvem) }
$verificacaoNuvem=[System.Data.Common.DbConnectionStringBuilder]::new()
$verificacaoNuvem.set_ConnectionString($env:ConnectionStrings__Primora)
if($Perfil -eq 'api' -and $verificacaoNuvem['Username'] -ne 'primora_demo_api'){throw 'Credencial de API não usa o papel restrito.'}
$env:Gestao__Nuvem__Habilitada='true'
$env:Gestao__Nuvem__HostDireto='ep-divine-meadow-b60c42qf.c-2.sa-east-1.aws.neon.tech'
$env:Gestao__Habilitada='true'
$env:ASPNETCORE_ENVIRONMENT='Production'
$env:DOTNET_ENVIRONMENT='Production'
$env:DatasetPublicacao__HashSha256='57d1bccadc5e2a708f29c5aa67219a5702d40271d4219a8131add469fb112d2e'
Write-Host 'Configuração carregada para o projeto Neon separado de demonstração; credenciais omitidas.'