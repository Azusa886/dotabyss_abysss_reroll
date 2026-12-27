$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$OC = [Mono.Cecil.Cil.OpCodes]
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage11'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'E:\XQS\dotabyss_x_cl\BepInEx\plugins\AbyssSniff\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule

$t = $mod.GetType('AbyssSniff.Reroll.NetherCheckpointPatch')
if (-not $t) { throw 'NetherCheckpointPatch not found' }
$m = $t.Methods | Where-Object { $_.Name -eq 'Initialize' } | Select-Object -First 1
if (-not $m) { throw 'Initialize not found' }
$m.Body.ExceptionHandlers.Clear()
$m.Body.Variables.Clear()
$m.Body.Instructions.Clear()
$il = $m.Body.GetILProcessor()
$il.Append($il.Create($OC::Ret))
$m.Body.MaxStackSize = 1
Write-Host 'stage11: NetherCheckpointPatch.Initialize disabled (no Harmony patch on RequestNetherStartAsync)'
$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage11 written'
