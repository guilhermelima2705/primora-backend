# Execute por dot-sourcing depois de Set-PrimoraGestaoDemoEnvironment.ps1.
[CmdletBinding()]
param(
    [string[]]$Unidades = @('vetor-sul','vetor-centro-oeste','vetor-norte','vetor-litoral'),
    [ValidateSet('Administrador','Consulta')][string]$Perfil = 'Administrador',
    [switch]$CopiarToken,
    [switch]$SomenteConfiguracao
)
$ErrorActionPreference = 'Stop'
$repoGestao = Split-Path -Parent $PSScriptRoot
if ($env:ASPNETCORE_ENVIRONMENT -ne 'Development') { throw 'Configure o ambiente local primeiro.' }
$builderGestao = [System.Data.Common.DbConnectionStringBuilder]::new()
$builderGestao.set_ConnectionString($env:ConnectionStrings__Primora)
if ($builderGestao['Host'] -notin @('127.0.0.1','localhost','::1') -or
    [string]$builderGestao['Port'] -ne '5433' -or $builderGestao['Database'] -ne 'primora_gestao_demo') {
    throw 'O acesso administrativo exige o banco local isolado.'
}
if (!$Unidades.Count -or ($Unidades | Where-Object { $_ -notin @('vetor-sul','vetor-centro-oeste','vetor-norte','vetor-litoral') })) {
    throw 'Informe apenas unidades válidas do dataset.'
}
$ignoradoGestao = & git -C $repoGestao check-ignore .secrets/gestao-jwt.dpapi 2>$null
if ($LASTEXITCODE -ne 0 -or !$ignoradoGestao) { throw '.secrets precisa estar ignorada pelo Git.' }
$arquivoGestao = Join-Path $repoGestao '.secrets/gestao-jwt.dpapi'
if (!(Test-Path -LiteralPath $arquivoGestao)) {
    $rngGestao = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $bytesChaveGestao = New-Object byte[] 32; $rngGestao.GetBytes($bytesChaveGestao); $chaveGestao = [Convert]::ToBase64String($bytesChaveGestao) }
    finally { $rngGestao.Dispose() }
    $protegidaGestao = ConvertTo-SecureString $chaveGestao -AsPlainText -Force | ConvertFrom-SecureString
    $fluxoGestao = [IO.File]::Open($arquivoGestao,[IO.FileMode]::CreateNew)
    try { $bytesGestao = [Text.Encoding]::UTF8.GetBytes($protegidaGestao); $fluxoGestao.Write($bytesGestao,0,$bytesGestao.Length) }
    finally { $fluxoGestao.Dispose() }
}
$seguroGestao = Get-Content -LiteralPath $arquivoGestao -Raw | ConvertTo-SecureString
$ptrGestao = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($seguroGestao)
try { $env:Gestao__SigningKey = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptrGestao) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptrGestao) }
$env:Gestao__Habilitada = 'true'
if ($SomenteConfiguracao) { return }
function ConvertTo-GestaoBase64Url([byte[]]$bytes) { [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+','-').Replace('/','_') }
$agoraGestao = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$cabecalhoGestao = ConvertTo-GestaoBase64Url ([Text.Encoding]::UTF8.GetBytes('{"alg":"HS256","typ":"JWT"}'))
$payloadGestao = @{iss='primora-gestao-local';aud='primora-gestao-demo';sub='demonstrador-local';role=$Perfil;unidade=$Unidades;iat=$agoraGestao;nbf=$agoraGestao;exp=$agoraGestao+3600;jti=[Guid]::NewGuid().ToString()} | ConvertTo-Json -Compress
$conteudoGestao = $cabecalhoGestao + '.' + (ConvertTo-GestaoBase64Url ([Text.Encoding]::UTF8.GetBytes($payloadGestao)))
$hmacGestao = [Security.Cryptography.HMACSHA256]::new([Convert]::FromBase64String($env:Gestao__SigningKey))
try { $script:PrimoraGestaoToken = $conteudoGestao + '.' + (ConvertTo-GestaoBase64Url ($hmacGestao.ComputeHash([Text.Encoding]::UTF8.GetBytes($conteudoGestao)))) }
finally { $hmacGestao.Dispose() }
if ($CopiarToken) { Set-Clipboard -Value $script:PrimoraGestaoToken }
Remove-Variable chaveGestao,protegidaGestao,bytesGestao,payloadGestao,conteudoGestao -ErrorAction SilentlyContinue
Write-Host 'Acesso administrativo local habilitado. Token disponível em memória por 1 hora; nenhum segredo foi exibido.'

