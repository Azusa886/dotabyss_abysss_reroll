$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$OC = [Mono.Cecil.Cil.OpCodes]
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage9'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage8\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule

$bp = $mod.GetType('AbyssSniff.Reroll.NetherBuffPicker')
$nr = $mod.GetType('AbyssSniff.Reroll.NetherRoute')
$so = $bp.Methods | Where-Object { $_.Name -eq 'ScoreOffer' } | Select-Object -First 1
if (-not $so) { throw 'ScoreOffer not found' }
$fCurType = $nr.Fields | Where-Object { $_.Name -eq 'CurrentNetherType' } | Select-Object -First 1

# find anchor: operand of the bne.un that follows ldsfld CurrentNetherType ; ldc.i4.2
$ins = $so.Body.Instructions
$anchor = $null
for ($i = 0; $i -lt $ins.Count - 2; $i++) {
    if ($ins[$i].OpCode -eq $OC::Ldsfld -and $ins[$i].Operand -is [Mono.Cecil.FieldReference] -and $ins[$i].Operand.Name -eq 'CurrentNetherType' -and $ins[$i + 1].OpCode -eq $OC::Ldc_I4_2 -and $ins[$i + 2].OpCode -eq $OC::Bne_Un) {
        $anchor = $ins[$i + 2].Operand
        break
    }
}
if ($null -eq $anchor) { throw 'anchor (bne.un target) not found' }
if ($anchor.OpCode -ne $OC::Ldarg_1) { throw "unexpected anchor: $($anchor.OpCode.Name)" }

# find get_CodePurpleFirst memberref
$getCPF = $null
foreach ($t in $mod.GetTypes()) {
    foreach ($m in $t.Methods) {
        if (-not $m.HasBody) { continue }
        foreach ($x in $m.Body.Instructions) {
            $o = $x.Operand
            if ($o -is [Mono.Cecil.MethodReference] -and $o.Name -eq 'get_CodePurpleFirst') { $getCPF = $o }
        }
    }
    if ($getCPF) { break }
}
if (-not $getCPF) { throw 'get_CodePurpleFirst ref not found' }

$pAnti = $so.Parameters | Where-Object { $_.Name -eq 'anti' } | Select-Object -First 1
if (-not $pAnti) { throw 'anti param not found' }

$il = $so.Body.GetILProcessor()
$seq = New-Object System.Collections.Generic.List[Mono.Cecil.Cil.Instruction]
$seq.Add($il.Create($OC::Ldsfld, $fCurType))
$seq.Add($il.Create($OC::Ldc_I4_2))
$iBeq = $il.Create($OC::Beq, $anchor); $seq.Add($iBeq)
$seq.Add($il.Create($OC::Call, $getCPF))
$iBrtrue = $il.Create($OC::Brtrue, $anchor); $seq.Add($iBrtrue)
$seq.Add($il.Create($OC::Ldc_I4_0))
$seq.Add($il.Create($OC::Starg, $pAnti))
foreach ($s in $seq) { $il.InsertBefore($anchor, $s) }
# retarget other branches that jump straight to the anchor (e.g. stage8's "not special" bne.un)
$retargeted = 0
foreach ($bi in $so.Body.Instructions) {
    if ([object]::ReferenceEquals($bi, $iBeq) -or [object]::ReferenceEquals($bi, $iBrtrue)) { continue }
    if ($bi.Operand -is [Mono.Cecil.Cil.Instruction] -and [object]::ReferenceEquals($bi.Operand, $anchor)) {
        $bi.Operand = $seq[0]
        $retargeted++
    }
}
Write-Host "stage9 patch inserted, retargeted=$retargeted"

$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage9 written'
