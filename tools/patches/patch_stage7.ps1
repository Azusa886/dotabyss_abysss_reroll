$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$OC = [Mono.Cecil.Cil.OpCodes]
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage7'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'E:\XQS\dotabyss_x_cl\BepInEx\plugins\AbyssSniff\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule
$boolT = $mod.TypeSystem.Boolean
$int32 = $mod.TypeSystem.Int32
$int64 = $mod.TypeSystem.Int64

$bp = $mod.GetType('AbyssSniff.Reroll.NetherBuffPicker')
$nr = $mod.GetType('AbyssSniff.Reroll.NetherRoute')

# ---------- 1. NetherRoute.HasErosionDownCode() ----------
$hasActive = $nr.Methods | Where-Object { $_.Name -eq 'HasActiveCode' } | Select-Object -First 1
if (-not $hasActive) { throw 'HasActiveCode not found' }
$newM = New-Object Mono.Cecil.MethodDefinition('HasErosionDownCode', [Mono.Cecil.MethodAttributes]150, $boolT)
$il = $newM.Body.GetILProcessor()
$il.Append($il.Create($OC::Ldc_I4, [int32]30024))
$il.Append($il.Create($OC::Conv_I8))
$il.Append($il.Create($OC::Call, $hasActive))
$lblTrue = $il.Create($OC::Nop)
$il.Append($il.Create($OC::Brtrue, $lblTrue))
$il.Append($il.Create($OC::Ldc_I4, [int32]130024))
$il.Append($il.Create($OC::Conv_I8))
$il.Append($il.Create($OC::Call, $hasActive))
$il.Append($il.Create($OC::Ret))
$il.Append($lblTrue)
$il.Append($il.Create($OC::Ldc_I4_1))
$il.Append($il.Create($OC::Ret))
$nr.Methods.Add($newM)
Write-Host 'step1 HasErosionDownCode added'

# ---------- 2. HandleBuffPopup uses HasErosionDownCode ----------
$hbp = $bp.Methods | Where-Object { $_.Name -eq 'HandleBuffPopup' } | Select-Object -First 1
$ins = @($hbp.Body.Instructions)
$idxCall = -1
for ($i = 0; $i -lt $ins.Count; $i++) {
    $o = $ins[$i].Operand
    if ($o -is [Mono.Cecil.MethodReference] -and $o.Name -eq 'HasActiveCode') { $idxCall = $i }
}
if ($idxCall -lt 2) { throw "HasActiveCode call not found ($idxCall)" }
$insLdc = $ins[$idxCall - 2]
$insConv = $ins[$idxCall - 1]
if ($insLdc.OpCode -ne $OC::Ldc_I4 -or ([int]$insLdc.Operand) -ne 30024) { throw "unexpected ldc: $($insLdc.OpCode.Name) $($insLdc.Operand)" }
$insLdc.OpCode = $OC::Nop; $insLdc.Operand = $null
$insConv.OpCode = $OC::Nop; $insConv.Operand = $null
$ins[$idxCall].OpCode = $OC::Call
$ins[$idxCall].Operand = $newM
Write-Host 'step2 HandleBuffPopup patched'

# ---------- 3. NetherBuffPicker.IsAvoidChaosId(long id) ----------
# avoid: my-team max HP down (life) and my-team defense down
# 110032, 120032, 130031, 140031 (defense) ; 110034, 120034, 130033, 140033 (max HP)
$avoidIds = @(110032, 120032, 130031, 140031, 110034, 120034, 130033, 140033)
$isAvoid = New-Object Mono.Cecil.MethodDefinition('IsAvoidChaosId', [Mono.Cecil.MethodAttributes]150, $boolT)
$paramId = New-Object Mono.Cecil.ParameterDefinition('id', [Mono.Cecil.ParameterAttributes]0, $int64)
$isAvoid.Parameters.Add($paramId)
$ail = $isAvoid.Body.GetILProcessor()
$lblT = $ail.Create($OC::Nop)
foreach ($v in $avoidIds) {
    $ail.Append($ail.Create($OC::Ldarg_0))
    $ail.Append($ail.Create($OC::Ldc_I4, [int32]$v))
    $ail.Append($ail.Create($OC::Conv_I8))
    $ail.Append($ail.Create($OC::Beq, $lblT))
}
$ail.Append($ail.Create($OC::Ldc_I4_0))
$ail.Append($ail.Create($OC::Ret))
$ail.Append($lblT)
$ail.Append($ail.Create($OC::Ldc_I4_1))
$ail.Append($ail.Create($OC::Ret))
$bp.Methods.Add($isAvoid)
Write-Host 'step3 IsAvoidChaosId added'

# ---------- 4. ScoreOffer chaos handling ----------
$so = $bp.Methods | Where-Object { $_.Name -eq 'ScoreOffer' } | Select-Object -First 1
$sin = @($so.Body.Instructions)
$stloc0 = $null
foreach ($x in $sin) {
    if ($x.OpCode -eq $OC::Stloc_0 -or ($x.OpCode -eq $OC::Stloc -and $x.Operand -is [Mono.Cecil.Cil.VariableDefinition] -and $x.Operand.Index -eq 0)) { $stloc0 = $x; break }
}
if (-not $stloc0) { throw 'stloc.0 not found' }
$startIdx = $so.Body.Instructions.IndexOf($stloc0) + 1
$start = $so.Body.Instructions[$startIdx]
$levelField = $null; $idField = $null; $tagParam = $null
foreach ($x in $sin) {
    $o = $x.Operand
    if ($o -is [Mono.Cecil.FieldReference] -and $o.Name -eq 'Level' -and $o.DeclaringType.Name -eq 'CodeInfo') { $levelField = $o }
    if ($o -is [Mono.Cecil.FieldReference] -and $o.Name -eq 'Id' -and $o.DeclaringType.Name -eq 'CodeInfo') { $idField = $o }
    if ($x.OpCode -eq $OC::Ldarg_S -and $o -is [Mono.Cecil.ParameterDefinition] -and $o.Name -eq 'tag') { $tagParam = $o }
}
if (-not $levelField -or -not $idField -or -not $tagParam) { throw "fields missing lf=$levelField idf=$idField tag=$tagParam" }
$chaosTagOther = -join ([char[]](0x30AB,0x30AA,0x30B9,0x30B3,0x30FC,0x30C9,0x0028,0x4ED6,0x0029,0x0020,0x4F4E,0x512A,0x5148))
$chaosTagBad = -join ([char[]](0x5DF1,0x65B9,0x751F,0x547D,0x002F,0x9632,0x5FA1,0x0020,0x907F,0x5F00))
$si = $so.Body.GetILProcessor()
$lblSkip = $start
$lblBad = $si.Create($OC::Nop)
$seq = @()
$seq += $si.Create($OC::Ldloc_0)
$seq += $si.Create($OC::Ldfld, $levelField)
$seq += $si.Create($OC::Ldc_I4_2)
$seq += $si.Create($OC::Blt, $lblSkip)
$seq += $si.Create($OC::Ldloc_0)
$seq += $si.Create($OC::Ldfld, $idField)
$seq += $si.Create($OC::Call, $isAvoid)
$seq += $si.Create($OC::Brtrue, $lblBad)
$seq += $si.Create($OC::Ldarg_S, $tagParam)
$seq += $si.Create($OC::Ldstr, $chaosTagOther)
$seq += $si.Create($OC::Stind_Ref)
$seq += $si.Create($OC::Ldc_I4_2)
$seq += $si.Create($OC::Conv_I8)
$seq += $si.Create($OC::Ret)
$seq += $lblBad
$seq += $si.Create($OC::Ldarg_S, $tagParam)
$seq += $si.Create($OC::Ldstr, $chaosTagBad)
$seq += $si.Create($OC::Stind_Ref)
$seq += $si.Create($OC::Ldc_I4_1)
$seq += $si.Create($OC::Conv_I8)
$seq += $si.Create($OC::Ret)
foreach ($s in $seq) { $si.InsertBefore($lblSkip, $s) }
Write-Host 'step4 ScoreOffer chaos handling inserted'

$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage7 written'
