$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$OC = [Mono.Cecil.Cil.OpCodes]
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage14'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'E:\XQS\dotabyss_x_cl\BepInEx\plugins\AbyssSniff\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule
$t = $mod.GetType('AbyssSniff.Reroll.NetherAutoPather')
if (-not $t) { throw 'NetherAutoPather not found' }
$tick = $t.Methods | Where-Object { $_.Name -eq 'Tick' } | Select-Object -First 1
if (-not $tick) { throw 'Tick not found' }
$ins = @($tick.Body.Instructions)
$iBusy = -1
for ($i = 0; $i -lt $ins.Count; $i++) {
    $x = $ins[$i]
    if (($x.Operand -is [Mono.Cecil.MethodReference]) -and ($x.Operand.Name -eq 'get_IsBusy')) { $iBusy = $i; break }
}
if ($iBusy -lt 0) { throw 'IsBusy call not found' }
$retIns = $ins[$iBusy + 2]
if (-not $retIns) { throw 'instruction after IsBusy brfalse not found' }
$timeCall = $null
foreach ($x in $ins) {
    if (($x.Operand -is [Mono.Cecil.MethodReference]) -and ($x.Operand.Name -eq 'get_time') -and ($x.Operand.DeclaringType.Name -eq 'Time')) { $timeCall = $x.Operand; break }
}
if (-not $timeCall) { throw 'Time.get_time not found' }
$arrivedField = $null
foreach ($f in $t.Fields) { if ($f.Name -eq '_arrivedAt') { $arrivedField = $f; break } }
if (-not $arrivedField) { throw '_arrivedAt field not found' }
$il = $tick.Body.GetILProcessor()
$ldarg0 = $il.Create($OC::Ldarg_0)
$callTime = $il.Create($OC::Call, $timeCall)
$stfld = $il.Create($OC::Stfld, $arrivedField)
$il.InsertBefore($retIns, $ldarg0)
$il.InsertBefore($retIns, $callTime)
$il.InsertBefore($retIns, $stfld)
Write-Host 'stage14: IsBusy branch now resets _arrivedAt = Time.time (settle window restarts after buff flow)'
$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage14 written'
