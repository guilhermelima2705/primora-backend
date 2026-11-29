# Dot-source este arquivo depois de selecionar o banco local de demonstração.
[CmdletBinding()]
param(
    [ValidatePattern('^[a-zA-Z0-9._-]{1,100}$')][string]$Usuario = 'admin',
    [Security.SecureString]$Senha,
    [string[]]$Unidades = @('vetor-sul','vetor-centro-oeste','vetor-norte','vetor-litoral'),
    [switch]$Redefinir,
    [switch]$CopiarSenha
)
$ErrorActionPreference = 'Stop'
$usuarioInformadoLoginPrimora = $PSBoundParameters.ContainsKey('Usuario')
$unidadesInformadasLoginPrimora = $PSBoundParameters.ContainsKey('Unidades')
# Escopo filho: os parâmetros do script legado não substituem os deste script.
& { . (Join-Path $PSScriptRoot 'Set-PrimoraGestaoAccess.ps1') -SomenteConfiguracao }
$repoLoginPrimora = Split-Path -Parent $PSScriptRoot
& git -C $repoLoginPrimora check-ignore .secrets/gestao-login.dpapi 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) { throw '.secrets deve estar ignorada pelo Git.' }
$arquivoLoginPrimora = Join-Path $repoLoginPrimora '.secrets/gestao-login.dpapi'
$novoLoginPrimora = !(Test-Path -LiteralPath $arquivoLoginPrimora)
if (!$novoLoginPrimora -and $Redefinir) {
    $anteriorProtegidoLoginPrimora = Get-Content -LiteralPath $arquivoLoginPrimora -Raw | ConvertTo-SecureString
    $ptrAnteriorLoginPrimora = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($anteriorProtegidoLoginPrimora)
    try { $anteriorLoginPrimora = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptrAnteriorLoginPrimora) | ConvertFrom-Json }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptrAnteriorLoginPrimora) }
    if (!$usuarioInformadoLoginPrimora) { $Usuario=$anteriorLoginPrimora.Usuario }
    if (!$unidadesInformadasLoginPrimora) { $Unidades=$anteriorLoginPrimora.Unidades.Split(',') }
    Remove-Variable anteriorLoginPrimora -ErrorAction SilentlyContinue
}
if ($novoLoginPrimora -or $Redefinir) {
    if (!$Unidades.Count -or ($Unidades | Where-Object { $_ -notin @('vetor-sul','vetor-centro-oeste','vetor-norte','vetor-litoral') })) {
        throw 'Informe somente unidades válidas.'
    }
    $rngLoginPrimora = [Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $saltLoginPrimora = New-Object byte[] 16
        $rngLoginPrimora.GetBytes($saltLoginPrimora)
        if (!$Senha) {
            $bytesLoginPrimora = New-Object byte[] 24
            $rngLoginPrimora.GetBytes($bytesLoginPrimora)
            $senhaTextoLoginPrimora = [Convert]::ToBase64String($bytesLoginPrimora)
            $Senha = ConvertTo-SecureString $senhaTextoLoginPrimora -AsPlainText -Force
        }
    } finally { $rngLoginPrimora.Dispose() }
    $ptrLoginPrimora = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Senha)
    try { $senhaTextoLoginPrimora = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptrLoginPrimora) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptrLoginPrimora) }
    if ($senhaTextoLoginPrimora.Length -lt 12 -or $senhaTextoLoginPrimora.Length -gt 256) { throw 'Use uma senha entre 12 e 256 caracteres.' }
    $derivadorLoginPrimora = [Security.Cryptography.Rfc2898DeriveBytes]::new(
        $senhaTextoLoginPrimora,$saltLoginPrimora,600000,[Security.Cryptography.HashAlgorithmName]::SHA256)
    try { $hashLoginPrimora = $derivadorLoginPrimora.GetBytes(32) }
    finally { $derivadorLoginPrimora.Dispose() }
    $hashFormatadoLoginPrimora = 'PBKDF2-SHA256$600000$'+[Convert]::ToBase64String($saltLoginPrimora)+'$'+[Convert]::ToBase64String($hashLoginPrimora)
    $configLoginPrimora = @{ Usuario=$Usuario; SenhaHash=$hashFormatadoLoginPrimora; Unidades=($Unidades -join ',') }
    $jsonLoginPrimora = $configLoginPrimora | ConvertTo-Json -Compress
    $protegidoLoginPrimora = ConvertTo-SecureString $jsonLoginPrimora -AsPlainText -Force | ConvertFrom-SecureString
    $destinoLoginPrimora = if($novoLoginPrimora){$arquivoLoginPrimora}else{Join-Path $repoLoginPrimora ('.secrets/gestao-login.'+[Guid]::NewGuid().ToString('N')+'.tmp')}
    $fluxoLoginPrimora = [IO.File]::Open($destinoLoginPrimora,[IO.FileMode]::CreateNew)
    try { $dadosLoginPrimora=[Text.Encoding]::UTF8.GetBytes($protegidoLoginPrimora); $fluxoLoginPrimora.Write($dadosLoginPrimora,0,$dadosLoginPrimora.Length) }
    finally { $fluxoLoginPrimora.Dispose() }
    if (!$novoLoginPrimora) {
        $backupLoginPrimora=Join-Path $repoLoginPrimora ('.secrets/gestao-login.'+[Guid]::NewGuid().ToString('N')+'.bak')
        [IO.File]::Replace($destinoLoginPrimora,$arquivoLoginPrimora,$backupLoginPrimora)
    }
    $script:PrimoraSenhaDemonstracao = $Senha
    if ($CopiarSenha) { Set-Clipboard -Value $senhaTextoLoginPrimora }
    Remove-Variable senhaTextoLoginPrimora,jsonLoginPrimora,hashLoginPrimora,hashFormatadoLoginPrimora -ErrorAction SilentlyContinue
} else {
    if ($CopiarSenha) { throw 'O hash não permite recuperar a senha. Use -Redefinir para definir uma nova.' }
    $seguroLoginPrimora=Get-Content -LiteralPath $arquivoLoginPrimora -Raw | ConvertTo-SecureString
    $ptrLoginPrimora=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($seguroLoginPrimora)
    try { $configLoginPrimora=[Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptrLoginPrimora) | ConvertFrom-Json }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptrLoginPrimora) }
}
$env:Gestao__Login__Usuario = $configLoginPrimora.Usuario
$env:Gestao__Login__SenhaHash = $configLoginPrimora.SenhaHash
$env:Gestao__Login__Unidades = $configLoginPrimora.Unidades
Remove-Variable configLoginPrimora,protegidoLoginPrimora,dadosLoginPrimora -ErrorAction SilentlyContinue
Write-Host 'Login local configurado. Credenciais omitidas. Reinicie a API após uma redefinição.'

