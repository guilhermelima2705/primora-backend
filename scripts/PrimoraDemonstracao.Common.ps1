$ErrorActionPreference = 'Stop'
$script:DemoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$script:DemoFront = Join-Path (Split-Path -Parent $script:DemoRoot) 'desafio-primora-painel-inteligencia'
$script:DemoChecks = Join-Path $script:DemoRoot '.checks'
$script:DemoStatePath = Join-Path $script:DemoChecks 'demonstracao-state.json'
$script:DemoApiExe = Join-Path $script:DemoRoot 'src\Primora.Api\bin\Release\net10.0\Primora.Api.exe'
$script:DemoVite = Join-Path $script:DemoFront 'node_modules\vite\bin\vite.js'
$script:DemoDockerHost=$null

function Enter-DemoLock {
    $hashDemo = [Security.Cryptography.SHA256]::Create()
    try { $nomeDemo=[BitConverter]::ToString($hashDemo.ComputeHash([Text.Encoding]::UTF8.GetBytes($script:DemoRoot.ToLowerInvariant()))).Replace('-','') }
    finally { $hashDemo.Dispose() }
    $script:DemoMutex=New-Object Threading.Mutex($false,('Local\PrimoraDemonstracao.'+$nomeDemo))
    try { $script:DemoLockHeld=$script:DemoMutex.WaitOne(0) }
    catch [Threading.AbandonedMutexException] { $script:DemoLockHeld=$true }
    if (!$script:DemoLockHeld) { throw 'O ambiente já está sendo iniciado ou encerrado. Aguarde e tente novamente.' }
}
function Exit-DemoLock {
    if ($script:DemoLockHeld) { $script:DemoMutex.ReleaseMutex() }
    if ($script:DemoMutex) { $script:DemoMutex.Dispose() }
}
function Initialize-DemoState {
    & git -C $script:DemoRoot check-ignore .checks/demonstracao-state.json 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'A pasta .checks precisa estar ignorada pelo Git.' }
    [IO.Directory]::CreateDirectory($script:DemoChecks) | Out-Null
    $script:DemoState=[pscustomobject]@{ Version=1; Root=$script:DemoRoot; Processes=@(); Database=$null }
    if (Test-Path -LiteralPath $script:DemoStatePath) {
        try { $lidoDemo=[IO.File]::ReadAllText($script:DemoStatePath) | ConvertFrom-Json }
        catch { throw 'O registro local da demonstração está inválido. Nenhum processo foi encerrado.' }
        if ($lidoDemo.Version -ne 1 -or $lidoDemo.Root -ne $script:DemoRoot) { throw 'Registro de processos não corresponde a este projeto.' }
        $script:DemoState=$lidoDemo
    }
}
function Save-DemoState {
    $temporarioDemo=Join-Path $script:DemoChecks ('demonstracao-state.'+[Guid]::NewGuid().ToString('N')+'.tmp')
    [IO.File]::WriteAllText($temporarioDemo,($script:DemoState | ConvertTo-Json -Depth 5),[Text.UTF8Encoding]::new($true))
    Move-Item -LiteralPath $temporarioDemo -Destination $script:DemoStatePath -Force
}
function Get-DemoListeners([int]$Port) {
    @(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue)
}
function Test-DemoProcess([object]$Record) {
    if (!$Record -or $Record.Role -notin @('Backend','Frontend')) { return $false }
    $processoDemo=Get-Process -Id $Record.Pid -ErrorAction SilentlyContinue
    if (!$processoDemo) { return $false }
    try {
        if ($processoDemo.StartTime.ToUniversalTime().Ticks.ToString() -ne $Record.StartTicks) { return $false }
        $cimDemo=Get-CimInstance Win32_Process -Filter ("ProcessId="+[int]$Record.Pid)
        if ($Record.Role -eq 'Backend') { return $processoDemo.Path -eq $script:DemoApiExe -and $Record.Executable -eq $script:DemoApiExe }
        $nodeDemo=(Get-Command node.exe -ErrorAction Stop).Source
        return $processoDemo.Path -eq $nodeDemo -and $Record.Executable -eq $nodeDemo -and
            $cimDemo.CommandLine.IndexOf($script:DemoVite,[StringComparison]::OrdinalIgnoreCase) -ge 0
    } catch { return $false }
}
function Test-DemoExistingService([int]$Id,[string]$Role) {
    $cimDemo=Get-CimInstance Win32_Process -Filter ("ProcessId="+$Id)
    if (!$cimDemo) { return $false }
    if ($Role -eq 'Backend') { return $cimDemo.ExecutablePath -eq $script:DemoApiExe }
    return $cimDemo.ExecutablePath -eq (Get-Command node.exe).Source -and
        $cimDemo.CommandLine -match [regex]::Escape($script:DemoFront) -and $cimDemo.CommandLine -match 'vite[\\/]'
}
function Start-DemoProcess([string]$Role) {
    $marcadorDemo=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $saidaDemo=Join-Path $script:DemoChecks ($Role.ToLowerInvariant()+'-'+$marcadorDemo+'.out.log')
    $erroDemo=Join-Path $script:DemoChecks ($Role.ToLowerInvariant()+'-'+$marcadorDemo+'.err.log')
    if ($Role -eq 'Backend') {
        $processoDemo=Start-Process -FilePath $script:DemoApiExe -WorkingDirectory (Join-Path $script:DemoRoot 'src\Primora.Api') -WindowStyle Hidden -RedirectStandardOutput $saidaDemo -RedirectStandardError $erroDemo -PassThru
        $executavelDemo=$script:DemoApiExe
    } else {
        # O servidor de arquivos do React não precisa das credenciais do backend.
        $ambienteDemo=@{}
        foreach ($nomeDemo in @([Environment]::GetEnvironmentVariables('Process').Keys)) {
            if ($nomeDemo -match '^(ConnectionStrings__|Gestao__|PRIMORA_.*(SENHA|TOKEN|PASSWORD))') {
                $ambienteDemo[$nomeDemo]=[Environment]::GetEnvironmentVariable($nomeDemo,'Process')
                [Environment]::SetEnvironmentVariable($nomeDemo,$null,'Process')
            }
        }
        $apiAnteriorDemo=$env:VITE_API_BASE_URL
        $nodeAnteriorDemo=$env:NODE_ENV
        try {
            $env:VITE_API_BASE_URL='https://localhost:7246'
            $env:NODE_ENV='development'
            $executavelDemo=(Get-Command node.exe).Source
            $processoDemo=Start-Process -FilePath $executavelDemo -ArgumentList @(('"'+$script:DemoVite+'"'),'--host','127.0.0.1','--port','5173','--strictPort') -WorkingDirectory $script:DemoFront -WindowStyle Hidden -RedirectStandardOutput $saidaDemo -RedirectStandardError $erroDemo -PassThru
        } finally {
            $env:VITE_API_BASE_URL=$apiAnteriorDemo
            $env:NODE_ENV=$nodeAnteriorDemo
            foreach ($nomeDemo in $ambienteDemo.Keys) { [Environment]::SetEnvironmentVariable($nomeDemo,$ambienteDemo[$nomeDemo],'Process') }
        }
    }
    $registroDemo=[pscustomobject]@{Role=$Role;Pid=$processoDemo.Id;StartTicks=$processoDemo.StartTime.ToUniversalTime().Ticks.ToString();Executable=$executavelDemo}
    $script:DemoState.Processes=@($script:DemoState.Processes)+@($registroDemo)
    Save-DemoState
    return $registroDemo
}
function Stop-DemoOwnedProcess([object]$Record) {
    if (Test-DemoProcess $Record) {
        Stop-Process -Id $Record.Pid -ErrorAction Stop
        Write-Host ($Record.Role+' encerrado com segurança.')
        return $true
    }
    if (Get-Process -Id $Record.Pid -ErrorAction SilentlyContinue) {
        Write-Warning ($Record.Role+': identidade do processo não confere. Processo preservado.')
        return $false
    }
    return $true
}
function Get-DemoHttp([string]$Url,[hashtable]$Headers=@{}) {
    try {
        $rDemo=Invoke-WebRequest -Uri $Url -Headers $Headers -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 3
        return [pscustomobject]@{ Status=[int]$rDemo.StatusCode; Content=$rDemo.Content }
    } catch {
        if ($_.Exception.Response) { return [pscustomobject]@{ Status=[int]$_.Exception.Response.StatusCode; Content='' } }
        return [pscustomobject]@{ Status=0; Content='' }
    }
}
function Wait-DemoHttp([string]$Url,[int]$Seconds,[object]$Record=$null) {
    $limiteDemo=[DateTime]::UtcNow.AddSeconds($Seconds)
    do {
        if ($Record -and !(Test-DemoProcess $Record)) { throw 'O processo encerrou antes de ficar disponível. Consulte os logs em .checks.' }
        $rDemo=Get-DemoHttp $Url
        if ($rDemo.Status -eq 200) { return }
        Start-Sleep -Milliseconds 500
    } while ([DateTime]::UtcNow -lt $limiteDemo)
    throw ('Serviço indisponível em '+$Url+'. Confira os logs locais e, para HTTPS, a confiança do certificado. Nenhuma validação TLS foi desativada.')
}
function Invoke-DemoDocker([string[]]$Arguments) {
    $preferenciaDemo=$ErrorActionPreference
    try { $ErrorActionPreference='Continue'; $argumentosDockerDemo=@($Arguments)
        if ($script:DemoDockerHost -and $Arguments[0] -ne 'context') {
            $argumentosDockerDemo=@('--host',$script:DemoDockerHost)+$argumentosDockerDemo
        }
        $textoDemo=@(& docker @argumentosDockerDemo 2>&1); $codigoDemo=$LASTEXITCODE }
    finally { $ErrorActionPreference=$preferenciaDemo }
    [pscustomobject]@{Code=$codigoDemo;Text=($textoDemo -join [Environment]::NewLine)}
}
function Assert-DemoDockerLocal {
    if ($env:DOCKER_HOST -and $env:DOCKER_HOST -notmatch '^npipe:////\./pipe/') {
        throw 'O Docker está configurado para um destino não local. Selecione o contexto local do Docker Desktop.'
    }
    $contextoDemo=Invoke-DemoDocker @('context','inspect')
    $endpointContextoDemo=$null
    if ($contextoDemo.Code -eq 0) { $endpointContextoDemo=@($contextoDemo.Text | ConvertFrom-Json)[0].Endpoints.docker.Host }
    if ($contextoDemo.Code -ne 0 -or $endpointContextoDemo -notmatch '^npipe:////\./pipe/') {
        throw 'O contexto Docker não usa o canal local do Windows. Nenhuma operação remota será executada.'
    }
    $script:DemoDockerHost=$endpointContextoDemo
}
function Get-DemoContainer {
    Assert-DemoDockerLocal
    $rDemo=Invoke-DemoDocker @('inspect','primora-postgres')
    if ($rDemo.Code -ne 0) { throw 'O contêiner primora-postgres não existe ou o Docker está indisponível. Nada será criado automaticamente.' }
    $containerDemo=@($rDemo.Text | ConvertFrom-Json)[0]
    $bindingDemo=@($containerDemo.HostConfig.PortBindings.'5432/tcp')
    if ($containerDemo.Config.Labels.'com.docker.compose.project' -ne 'primora-backend' -or
        $containerDemo.Config.Labels.'com.docker.compose.service' -ne 'postgres' -or
        $containerDemo.Config.Labels.'com.docker.compose.project.working_dir' -ne $script:DemoRoot -or
        $bindingDemo.Count -ne 1 -or $bindingDemo[0].HostIp -ne '127.0.0.1' -or $bindingDemo[0].HostPort -ne '5433') {
        throw 'O contêiner não corresponde ao PostgreSQL local deste projeto. Operação interrompida.'
    }
    return $containerDemo
}
function Start-DemoDatabase {
    if (!(Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker não encontrado. Nenhuma ferramenta será instalada.' }
    Assert-DemoDockerLocal
    $infoDemo=Invoke-DemoDocker @('info','--format','{{.ServerVersion}}')
    if ($infoDemo.Code -ne 0) {
        Write-Host 'Aguardando o Docker Desktop...'
        if (!(Get-Process 'Docker Desktop' -ErrorAction SilentlyContinue)) {
            $opcoesDemo=@((Join-Path $env:ProgramFiles 'Docker\Docker\Docker Desktop.exe'),'D:\Desenvolvimento\Docker\Docker Desktop.exe')
            $desktopDemo=$opcoesDemo | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
            if (!$desktopDemo) { throw 'Abra o Docker Desktop já instalado e tente novamente. Nenhuma instalação foi executada.' }
            Start-Process -FilePath $desktopDemo -WindowStyle Hidden
        }
        $limiteDemo=[DateTime]::UtcNow.AddSeconds(120)
        do {
            Start-Sleep -Seconds 2
            $infoDemo=Invoke-DemoDocker @('info','--format','{{.ServerVersion}}')
        } while ($infoDemo.Code -ne 0 -and [DateTime]::UtcNow -lt $limiteDemo)
        if ($infoDemo.Code -ne 0) { throw 'O Docker Desktop não ficou disponível. Verifique se há uma confirmação pendente no Windows.' }
    }
    $containerDemo=Get-DemoContainer
    if (!$containerDemo.State.Running) {
        Write-Host 'Iniciando o PostgreSQL local existente...'
        $rDemo=Invoke-DemoDocker @('start','primora-postgres')
        if ($rDemo.Code -ne 0) { throw 'Não foi possível iniciar o PostgreSQL local. O contêiner e o volume foram preservados.' }
        $containerDemo=Get-DemoContainer
        $script:DemoState.Database=[pscustomobject]@{Id=$containerDemo.Id;StartedAt=$containerDemo.State.StartedAt}
        Save-DemoState
    } else { Write-Host 'PostgreSQL já está em execução.' }
    $limiteDemo=[DateTime]::UtcNow.AddSeconds(90)
    do {
        $prontoDemo=Invoke-DemoDocker @('exec','primora-postgres','pg_isready','-U','primora_app','-d','primora_gestao_demo')
        if ($prontoDemo.Code -eq 0) { break }
        Start-Sleep -Seconds 1
    } while ([DateTime]::UtcNow -lt $limiteDemo)
    if ($prontoDemo.Code -ne 0) { throw 'O PostgreSQL local não ficou disponível.' }
    $consultaDemo=Invoke-DemoDocker @('exec','primora-postgres','psql','-X','-U','primora_app','-d','primora_gestao_demo','-At','-v','ON_ERROR_STOP=1','-c',"SELECT current_database() || '|' || (to_regclass('public.cadastros_clientes') IS NOT NULL)::text || '|' || (to_regclass('public.versoes_dataset') IS NOT NULL)::text;")
    if ($consultaDemo.Code -ne 0 -or $consultaDemo.Text.Trim() -ne 'primora_gestao_demo|true|true') {
        throw 'O banco primora_gestao_demo não está preparado. Nenhuma migration ou importação será executada.'
    }
    Write-Host 'Banco confirmado: 127.0.0.1:5433 / primora_gestao_demo.'
}
function Assert-DemoApi {
    if ((Get-DemoHttp 'https://localhost:7246/unidades').Status -ne 401 -or
        (Get-DemoHttp 'https://localhost:7246/auth/login').Status -ne 405) {
        throw 'A API existente não corresponde à demonstração autenticada. Encerre-a no terminal original antes de iniciar novamente.'
    }
    & {
        . (Join-Path $PSScriptRoot 'Set-PrimoraGestaoAccess.ps1') -Unidades ($env:Gestao__Login__Unidades.Split(',')) 6>$null
        try {
            $cabecalhosDemo=@{Authorization=('Bearer '+$script:PrimoraGestaoToken)}
            if ((Get-DemoHttp 'https://localhost:7246/gestao/clientes' $cabecalhosDemo).Status -ne 200) {
                throw 'A API não reconheceu a configuração local atual. Nenhuma instância externa foi encerrada.'
            }
        } finally { Remove-Variable PrimoraGestaoToken -Scope Script -ErrorAction SilentlyContinue }
    }
}
function Assert-DemoFrontend {
    $moduloDemo=Get-DemoHttp 'http://127.0.0.1:5173/src/api/gestaoConfig.js'
    if ($moduloDemo.Status -ne 200 -or $moduloDemo.Content -notmatch '"VITE_API_BASE_URL"\s*:\s*"https://localhost:7246/?"' -or
        $moduloDemo.Content -notmatch '"DEV"\s*:\s*true') {
        throw 'O frontend existente não usa a API HTTPS local de demonstração. Encerre-o no terminal original e tente novamente.'
    }
}

