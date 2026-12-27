$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$OC = [Mono.Cecil.Cil.OpCodes]
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage8'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'E:\XQS\dotabyss_x_cl\BepInEx\plugins\AbyssSniff\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule

$bp = $mod.GetType('AbyssSniff.Reroll.NetherBuffPicker')
$nr = $mod.GetType('AbyssSniff.Reroll.NetherRoute')
$so = $bp.Methods | Where-Object { $_.Name -eq 'ScoreOffer' } | Select-Object -First 1
if (-not $so) { throw 'ScoreOffer not found' }
$fCurType = $nr.Fields | Where-Object { $_.Name -eq 'CurrentNetherType' } | Select-Object -First 1
if (-not $fCurType) { throw 'CurrentNetherType field not found' }

$ins = $so.Body.Instructions
# locate BlockedIds Contains call, then the following ret, anchor = next instruction
$idxContains = -1
for ($i = 0; $i -lt $ins.Count; $i++) {
    $o = $ins[$i].Operand
    if ($o -is [Mono.Cecil.MethodReference] -and $o.Name -eq 'Contains' -and $o.DeclaringType.Name -like 'List*') { $idxContains = $i }
}
if ($idxContains -lt 0) { throw 'Contains(BlockedIds) not found' }
$idxRet = -1
for ($i = $idxContains; $i -lt $ins.Count; $i++) { if ($ins[$i].OpCode -eq $OC::Ret) { $idxRet = $i; break } }
if ($idxRet -lt 0) { throw 'ret after BlockedIds not found' }
$anchor = $ins[$idxRet + 1]
if ($anchor.OpCode -ne $OC::Ldarg_1) { throw "unexpected anchor: $($anchor.OpCode.Name)" }

$tagSpecial = -join ([char[]](0x7279,0x6B8A,0x6DF1,0x6DF5,0x0020,0x7D2B,0x003E,0x7D05,0x003E,0x9EC3,0x003E,0x85CD))
$il = $so.Body.GetILProcessor()
$lblSC2 = $il.Create($OC::Nop)
$lblSC3 = $il.Create($OC::Nop)
$lblSC1 = $il.Create($OC::Nop)
$lblSC4 = $il.Create($OC::Nop)
$lblEnd = $il.Create($OC::Nop)

$seq = New-Object System.Collections.Generic.List[Mono.Cecil.Cil.Instruction]
$tagParam = $so.Parameters | Where-Object { $_.Name -eq 'tag' } | Select-Object -First 1
if (-not $tagParam) { throw 'tag param not found' }
$seq.Add($il.Create($OC::Ldsfld, $fCurType))
$seq.Add($il.Create($OC::Ldc_I4_2))
$seq.Add($il.Create($OC::Bne_Un, $anchor))
$seq.Add($il.Create($OC::Ldarg_S, $tagParam))
$seq.Add($il.Create($OC::Ldstr, $tagSpecial))
$seq.Add($il.Create($OC::Stind_Ref))
$seq.Add($il.Create($OC::Ldloc_1))
$seq.Add($il.Create($OC::Ldc_I4_4))
$seq.Add($il.Create($OC::Beq, $lblSC4))
$seq.Add($il.Create($OC::Ldloc_1))
$seq.Add($il.Create($OC::Ldc_I4_1))
$seq.Add($il.Create($OC::Beq, $lblSC1))
$seq.Add($il.Create($OC::Ldloc_1))
$seq.Add($il.Create($OC::Ldc_I4_2))
$seq.Add($il.Create($OC::Beq, $lblSC2))
$seq.Add($il.Create($OC::Ldloc_1))
$seq.Add($il.Create($OC::Ldc_I4_3))
$seq.Add($il.Create($OC::Beq, $lblSC3))
$seq.Add($il.Create($OC::Ldc_I4, [int32]500))
$seq.Add($il.Create($OC::Br, $lblEnd))
$seq.Add($lblSC4)
$seq.Add($il.Create($OC::Ldc_I4, [int32]4000))
$seq.Add($il.Create($OC::Br, $lblEnd))
$seq.Add($lblSC1)
$seq.Add($il.Create($OC::Ldc_I4, [int32]3000))
$seq.Add($il.Create($OC::Br, $lblEnd))
$seq.Add($lblSC2)
$seq.Add($il.Create($OC::Ldc_I4, [int32]2000))
$seq.Add($il.Create($OC::Br, $lblEnd))
$seq.Add($lblSC3)
$seq.Add($il.Create($OC::Ldc_I4, [int32]1000))
$seq.Add($lblEnd)
$seq.Add($il.Create($OC::Conv_I8))
$seq.Add($il.Create($OC::Ret))
foreach ($s in $seq) { $il.InsertBefore($anchor, $s) }
# retarget branches that used to jump to the anchor (skip BlockedIds check) into the new block start
$retargeted = 0
$ownBne = $seq | Where-Object { $_.OpCode -eq $OC::Bne_Un } | Select-Object -First 1
foreach ($bi in $so.Body.Instructions) {
    if ([object]::ReferenceEquals($bi, $ownBne)) { continue }
    if ($bi.Operand -is [Mono.Cecil.Cil.Instruction] -and [object]::ReferenceEquals($bi.Operand, $anchor)) {
        $bi.Operand = $seq[0]
        $retargeted++
    }
}
Write-Host "retargeted=$retargeted"

$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage8 written'
