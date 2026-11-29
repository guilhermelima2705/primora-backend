[CmdletBinding()]
param([switch]$PararBanco)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'PrimoraDemonstracao.Common.ps1')
Push-Location $script:DemoRoot
try {
    Enter-DemoLock
    if(!(Test-Path -LiteralPath $script:DemoStatePath)){Write-Host 'Não há processos registrados por este inicializador.';return}
    Initialize-DemoState
    $mantidosDemo=@()
    foreach($registroDemo in @($script:DemoState.Processes | Sort-Object Role -Descending)){
        if(!(Stop-DemoOwnedProcess $registroDemo)){$mantidosDemo+=@($registroDemo)}
    }
    $script:DemoState.Processes=$mantidosDemo
    if($PararBanco -and $script:DemoState.Database){
        $containerDemo=Get-DemoContainer
        if($containerDemo.Id -eq $script:DemoState.Database.Id -and $containerDemo.State.StartedAt -eq $script:DemoState.Database.StartedAt){
            if($containerDemo.State.Running){
                $rDemo=Invoke-DemoDocker @('stop','--time','20','primora-postgres')
                if($rDemo.Code -ne 0){throw 'As aplicações foram encerradas, mas não foi possível parar o contêiner.'}
                Write-Host 'Contêiner PostgreSQL iniciado pelo script foi parado. Volume e dados preservados.'
            }
            $script:DemoState.Database=$null
        }else{
            Write-Warning 'O contêiner foi substituído ou reiniciado por outro meio. Banco preservado.'
            $script:DemoState.Database=$null
        }
    } elseif($script:DemoState.Database){
        Write-Host 'Banco mantido em execução. Use -PararBanco somente se também quiser parar o contêiner iniciado por este script.'
    }
    Save-DemoState
    Write-Host 'Encerramento concluído. Serviços reaproveitados e outros processos não foram encerrados.'
    Write-Host 'Docker Desktop permanece aberto para preservar outros serviços do computador.'
} catch {
    Write-Host ('Encerramento interrompido: '+$_.Exception.Message) -ForegroundColor Red
    exit 1
} finally {Exit-DemoLock;Pop-Location}

