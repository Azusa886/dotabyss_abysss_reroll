$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$OC = [Mono.Cecil.Cil.OpCodes]
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage12'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'E:\XQS\dotabyss_x_cl\BepInEx\plugins\AbyssSniff\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule

$pat = $mod.GetType('AbyssSniff.Reroll.NetherAutoPather')
if (-not $pat) { throw 'NetherAutoPather not found' }
$tick = $pat.Methods | Where-Object { $_.Name -eq 'Tick' -and $_.Parameters.Count -eq 0 } | Select-Object -First 1
if (-not $tick) { throw 'Tick not found' }
$apType = $mod.GetType('AbyssSniff.Reroll.AutoPlayer')
if (-not $apType) { throw 'AutoPlayer not found' }
$screenHasText = $apType.Methods | Where-Object { $_.Name -eq 'ScreenHasText' -and $_.Parameters.Count -eq 1 } | Select-Object -First 1
if (-not $screenHasText) { throw 'ScreenHasText not found' }
$pluginType = $mod.GetType('AbyssSniff.Plugin')
$logBoth = $null
if ($pluginType) {
    $logBoth = $pluginType.Methods | Where-Object { $_.Name -eq 'LogBoth' -and $_.Parameters.Count -eq 1 -and $_.Parameters[0].ParameterType.FullName -eq 'System.String' } | Select-Object -First 1
}
if (-not $logBoth) { throw 'Plugin.LogBoth(string) not found' }
$strType = $mod.TypeSystem.String

$il = $tick.Body.GetILProcessor()
$first = $tick.Body.Instructions[0]
$skipNop = $il.Create($OC::Nop)
$seq = @(
    $il.Create($OC::Ldc_I4_1),
    $il.Create($OC::Newarr, $strType),
    $il.Create($OC::Dup),
    $il.Create($OC::Ldc_I4_0),
    $il.Create($OC::Ldstr, ([string][char]0x6D78) + ([string][char]0x98DF) + ([string][char]0x7387) + ([string][char]0x304C) + ([string][char]0x38) + ([string][char]0x30) + ([string][char]0x25) + ([string][char]0x4EE5) + ([string][char]0x4E0A) + ([string][char]0x3067) + ([string][char]0x3059)),
    $il.Create($OC::Stelem_Ref)
)
$call = $il.Create($OC::Call, $screenHasText)
$brfalse = $il.Create($OC::Brfalse, $skipNop)
$loadMsg = "[AutoPath] erosion caution popup visible (" + ([string][char]0x6D78) + ([string][char]0x98DF) + ([string][char]0x7387) + ([string][char]0x2265) + "80%) -> hold (no move/start-battle)."
$logIns = $il.Create($OC::Ldstr, $loadMsg)
$callLog = $il.Create($OC::Call, $logBoth)
$retIns = $il.Create($OC::Ret)
foreach ($ins in $seq) { $il.InsertBefore($first, $ins) }
$il.InsertBefore($first, $call)
$il.InsertBefore($first, $brfalse)
$il.InsertBefore($first, $logIns)
$il.InsertBefore($first, $callLog)
$il.InsertBefore($first, $retIns)
$il.InsertBefore($first, $skipNop)
Write-Host 'stage12: NetherAutoPather.Tick guard inserted (erosion popup -> hold)'
$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage12 written'
