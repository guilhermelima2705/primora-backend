[CmdletBinding()]
param([switch]$SemNavegador,[switch]$Interativo)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'PrimoraDemonstracao.Common.ps1')
$ambienteInicialDemo=@{}
foreach($nomeDemo in @('ConnectionStrings__Primora','ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT','ASPNETCORE_URLS','Hosting__TlsTerminatedByProxy','Gestao__Habilitada','Gestao__SigningKey','Gestao__Login__Usuario','Gestao__Login__SenhaHash','Gestao__Login__Unidades')){
    $ambienteInicialDemo[$nomeDemo]=[Environment]::GetEnvironmentVariable($nomeDemo,'Process')
}
$registrosAnterioresDemo=@()
$estadoCarregadoDemo=$false
Push-Location $script:DemoRoot
try {
    Enter-DemoLock
    foreach($ferramentaDemo in @('git','dotnet','node.exe','docker')){
        if(!(Get-Command $ferramentaDemo -ErrorAction SilentlyContinue)){throw ('Ferramenta não encontrada: '+$ferramentaDemo+'. Nenhuma instalação foi executada.')}
    }
    foreach($arquivoDemo in @($script:DemoVite,(Join-Path $script:DemoFront 'src\pages\Login\index.jsx'),
        (Join-Path $script:DemoRoot '.secrets\gestao-jwt.dpapi'),(Join-Path $script:DemoRoot '.secrets\gestao-login.dpapi'))){
        if(!(Test-Path -LiteralPath $arquivoDemo -PathType Leaf)){throw 'Faltam dependências instaladas ou a configuração local de login. Prepare o ambiente conforme o README; nada será instalado nem haverá geração de senha.'}
    }
    Initialize-DemoState
    $estadoCarregadoDemo=$true
    $script:DemoState.Processes=@($script:DemoState.Processes | Where-Object {Test-DemoProcess $_})
    $registrosAnterioresDemo=@($script:DemoState.Processes | ForEach-Object {$_.Pid})
    Save-DemoState
    Start-DemoDatabase
    & {
        . (Join-Path $PSScriptRoot 'Set-PrimoraGestaoDemoEnvironment.ps1') 6>$null
        . (Join-Path $PSScriptRoot 'Set-PrimoraGestaoLogin.ps1') 6>$null
    }
    $conexaoDemo=[System.Data.Common.DbConnectionStringBuilder]::new()
    $conexaoDemo.set_ConnectionString($env:ConnectionStrings__Primora)
    if($conexaoDemo['Host'] -ne '127.0.0.1' -or [string]$conexaoDemo['Port'] -ne '5433' -or $conexaoDemo['Database'] -ne 'primora_gestao_demo'){
        throw 'A conexão não corresponde ao banco local exclusivo de demonstração.'
    }
    $env:ASPNETCORE_URLS='https://localhost:7246;http://localhost:5246'
    $env:Hosting__TlsTerminatedByProxy='false'
    $listenersApiDemo=@(Get-DemoListeners 7246)
    $registroApiDemo=$null
    if($listenersApiDemo.Count){
        foreach($idApiDemo in @($listenersApiDemo | Select-Object -ExpandProperty OwningProcess -Unique)){
            if(!(Test-DemoExistingService $idApiDemo 'Backend')){throw 'A porta 7246 está ocupada por outro processo. Ele foi preservado.'}
        }
        Write-Host 'Reaproveitando a API já em execução.'
    } else {
        if(@(Get-DemoListeners 5246).Count){throw 'A porta 5246 está ocupada. Nenhum processo existente foi encerrado.'}
        Write-Host 'Compilando a API para a demonstração...'
        & dotnet build (Join-Path $script:DemoRoot 'Primora.slnx') -c Release --no-restore --nologo
        if($LASTEXITCODE -ne 0){throw 'A compilação falhou. Os dados foram preservados.'}
        $registroApiDemo=Start-DemoProcess 'Backend'
        Write-Host 'API iniciada. Aguardando HTTPS e banco...'
    }
    Wait-DemoHttp 'https://localhost:7246/health' 60 $registroApiDemo
    Assert-DemoApi
    Write-Host 'API HTTPS autenticada disponível.'
    $listenersFrontDemo=@(Get-DemoListeners 5173)
    $registroFrontDemo=$null
    if($listenersFrontDemo.Count){
        foreach($idFrontDemo in @($listenersFrontDemo | Select-Object -ExpandProperty OwningProcess -Unique)){
            if(!(Test-DemoExistingService $idFrontDemo 'Frontend')){throw 'A porta 5173 está ocupada por outro projeto. Ele foi preservado.'}
        }
        Write-Host 'Reaproveitando o frontend já em execução.'
    } else {
        $registroFrontDemo=Start-DemoProcess 'Frontend'
        Write-Host 'Frontend iniciado. Aguardando disponibilidade...'
    }
    Wait-DemoHttp 'http://127.0.0.1:5173/login' 45 $registroFrontDemo
    Assert-DemoFrontend
    Save-DemoState
    Write-Host ''
    Write-Host 'Primora pronto: http://127.0.0.1:5173/login' -ForegroundColor Green
    Write-Host 'Use o usuário e a senha já configurados. Nenhuma senha foi gerada ou alterada.'
    Write-Host 'Para encerrar, use Stop-PrimoraDemonstracao.ps1 ou o atalho de encerramento.'
    if(!$SemNavegador){Start-Process 'http://127.0.0.1:5173/login'}
} catch {
    if($estadoCarregadoDemo){
        $mantidosDemo=@()
        foreach($registroDemo in @($script:DemoState.Processes)){
            if($registroDemo.Pid -notin $registrosAnterioresDemo){
                try{if(!(Stop-DemoOwnedProcess $registroDemo)){$mantidosDemo+=@($registroDemo)}}catch{$mantidosDemo+=@($registroDemo)}
            }else{$mantidosDemo+=@($registroDemo)}
        }
        $script:DemoState.Processes=$mantidosDemo
        try{Save-DemoState}catch{}
    }
    Write-Host ('Não foi possível iniciar a demonstração: '+$_.Exception.Message) -ForegroundColor Red
    Write-Host 'Instâncias anteriores, credenciais e dados foram preservados. Logs locais: .checks.'
    if($Interativo){Read-Host 'Pressione Enter para fechar esta janela' | Out-Null}
    exit 1
} finally {
    foreach($nomeDemo in $ambienteInicialDemo.Keys){[Environment]::SetEnvironmentVariable($nomeDemo,$ambienteInicialDemo[$nomeDemo],'Process')}
    Exit-DemoLock
    Pop-Location
}

