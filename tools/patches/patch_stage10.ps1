$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$OC = [Mono.Cecil.Cil.OpCodes]
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage10'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'E:\XQS\dotabyss_x_cl\BepInEx\plugins\AbyssSniff\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule

$da = $mod.GetType('AbyssSniff.Reroll.DropAnalyzer')
$m = $da.Methods | Where-Object { $_.Name -eq 'CheckResponse' } | Select-Object -First 1
if (-not $m) { throw 'CheckResponse not found' }
$ins = @($m.Body.Instructions)
$idxLdc110 = -1
for ($i = 0; $i -lt $ins.Count; $i++) {
    if ($ins[$i].OpCode -eq $OC::Ldc_I4_S -and ([int]$ins[$i].Operand) -eq 110) { $idxLdc110 = $i; break }
}
if ($idxLdc110 -lt 0) { throw 'ldc.i4.s 110 not found' }
$insCeq = $ins[$idxLdc110 + 1]
$insStloc = $ins[$idxLdc110 + 2]
if ($insCeq.OpCode -ne $OC::Ceq) { throw "expected ceq after 110, got $($insCeq.OpCode.Name)" }
if ($insStloc.OpCode.Name -notlike 'stloc*') { throw "expected stloc after ceq, got $($insStloc.OpCode.Name)" }
# find the ldloc of num2 two instructions before ldc (pattern ldloc.X ; ldc.i4.s 110 ; ceq)
$insLdNum2 = $ins[$idxLdc110 - 1]
if ($insLdNum2.OpCode.Name -notlike 'ldloc*') { throw "unexpected before 110: $($insLdNum2.OpCode.Name)" }

$il = $m.Body.GetILProcessor()
# duplicate the ldloc instruction (same opcode+operand) for the 111 comparison
$ld2 = $il.Create($insLdNum2.OpCode); $ld2.Operand = $insLdNum2.Operand
$ldc111 = $il.Create($OC::Ldc_I4_S, [sbyte]111)
$ceq2 = $il.Create($OC::Ceq)
$orIns = $il.Create($OC::Or)
$il.InsertBefore($insStloc, $ld2)
$il.InsertBefore($insStloc, $ldc111)
$il.InsertBefore($insStloc, $ceq2)
$il.InsertBefore($insStloc, $orIns)
Write-Host "stage10 patch inserted (110|111 at IL_$($insStloc.Offset.ToString('X4')))"

$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage10 written'
