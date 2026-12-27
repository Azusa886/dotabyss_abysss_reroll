$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$OC = [Mono.Cecil.Cil.OpCodes]
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage5'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'E:\XQS\dotabyss_x_cl\BepInEx\plugins\AbyssSniff\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule
$int32 = $mod.TypeSystem.Int32
$boolT = $mod.TypeSystem.Boolean
$voidT = $mod.TypeSystem.Void

$da = $mod.GetType('AbyssSniff.Reroll.DropAnalyzer')
$nr = $mod.GetType('AbyssSniff.Reroll.NetherRoute')
$cp = $mod.GetType('AbyssSniff.Reroll.NetherCheckpointPatch')
$rule = $mod.GetType('AbyssSniff.Reroll.NetherRule')
$gct = $da.Methods | Where-Object { $_.Name -eq 'GetCurrentNetherTypeOrNether1' } | Select-Object -First 1
$getNetherTypeDef = $null
foreach ($i in $gct.Body.Instructions) {
    $o = $i.Operand
    if ($o -is [Mono.Cecil.MethodReference] -and $o.Name -eq 'get_NetherType') { $getNetherTypeDef = $o }
}
if (-not $getNetherTypeDef) { throw 'get_NetherType ref not found' }
$netherTypeRef = $getNetherTypeDef.ReturnType

# ---------- 1. Configure: 120 -> 150 ----------
$cfg = $cp.Methods | Where-Object { $_.Name -eq 'Configure' } | Select-Object -First 1
$hit = 0
foreach ($i in $cfg.Body.Instructions) {
    if ($i.OpCode -eq $OC::Ldc_I4_S -and ([int]$i.Operand) -eq 120) {
        $i.OpCode = $OC::Ldc_I4; $i.Operand = [int32]150; $hit++
    }
}
if ($hit -ne 1) { throw "Configure 120 hit=$hit" }
foreach ($f in $cp.Fields) { if ($f.Name -eq 'MaxSupportedCheckpointFloor') { $f.Constant = [int32]150 } }
Write-Host 'step1 configure ok'

# ---------- 2. Pre_RequestNetherStart rebuilt ----------
$pre = $cp.Methods | Where-Object { $_.Name -eq 'Pre_RequestNetherStart' } | Select-Object -First 1
$old = @($pre.Body.Instructions)
$refCtor = $null; $refLiteral = $null; $refInt = $null; $refBool = $null; $refToStringClear = $null; $refWarn = $null; $fieldReq = $null
foreach ($i in $old) {
    $o = $i.Operand
    if ($o -is [Mono.Cecil.FieldReference] -and $o.Name -eq '_requestFloor') { $fieldReq = $o }
    if ($o -is [Mono.Cecil.MethodReference]) {
        if ($o.Name -eq '.ctor' -and $o.DeclaringType.Name -eq 'DefaultInterpolatedStringHandler') { $refCtor = $o }
        elseif ($o.Name -eq 'AppendLiteral') { $refLiteral = $o }
        elseif ($o.Name -eq 'AppendFormatted' -and $o -is [Mono.Cecil.GenericInstanceMethod] -and $o.GenericArguments[0].FullName -eq 'System.Int32') { if (-not $refInt) { $refInt = $o } }
        elseif ($o.Name -eq 'AppendFormatted' -and $o -is [Mono.Cecil.GenericInstanceMethod] -and $o.GenericArguments[0].FullName -eq 'System.Boolean') { $refBool = $o }
        elseif ($o.Name -eq 'ToStringAndClear') { $refToStringClear = $o }
        elseif ($o.Name -eq 'WarnBoth') { $refWarn = $o }
    }
}
if (-not $refCtor -or -not $refLiteral -or -not $refInt -or -not $refBool -or -not $refToStringClear -or -not $refWarn -or -not $fieldReq) { throw 'handler refs missing' }
$handlerType = ($cfg.Body.Variables | Where-Object { $_.VariableType.Name -eq 'DefaultInterpolatedStringHandler' } | Select-Object -First 1).VariableType
if (-not $handlerType) { throw 'handler local type not found' }

$pre.Parameters[0].Name = 'netherType'; $pre.Parameters[0].ParameterType = $netherTypeRef
$pre.Parameters[1].Name = 'partyNo'; $pre.Parameters[1].ParameterType = $int32
$pre.Parameters[2].Name = 'useTicket'; $pre.Parameters[2].ParameterType = $int32
$byRefInt = New-Object Mono.Cecil.ByReferenceType($int32)
$p3 = New-Object Mono.Cecil.ParameterDefinition('startFloorLevel', [Mono.Cecil.ParameterAttributes]0, $byRefInt)
$p4 = New-Object Mono.Cecil.ParameterDefinition('difficultyLevel', [Mono.Cecil.ParameterAttributes]0, $int32)
$pre.Parameters.Add($p3); $pre.Parameters.Add($p4)

$body = $pre.Body
$body.Instructions.Clear(); $body.ExceptionHandlers.Clear(); $body.InitLocals = $true; $body.Variables.Clear()
$vReq = New-Object Mono.Cecil.Cil.VariableDefinition($int32)
$vFlag = New-Object Mono.Cecil.Cil.VariableDefinition($boolT)
$vH = New-Object Mono.Cecil.Cil.VariableDefinition($handlerType)
$vMax = New-Object Mono.Cecil.Cil.VariableDefinition($int32)
$body.Variables.Add($vReq); $body.Variables.Add($vFlag); $body.Variables.Add($vH); $body.Variables.Add($vMax)
$il = $body.GetILProcessor()
function Emit {
    param($op, $operand)
    if ($PSBoundParameters.ContainsKey('operand')) { $ins = $script:il.Create($op, $operand) }
    else { $ins = $script:il.Create($op) }
    $script:il.Append($ins)
    return $ins
}
function EmitLit($s) {
    Emit $OC::Ldloca_S $vH | Out-Null
    Emit $OC::Ldstr $s | Out-Null
    Emit $OC::Call $refLiteral | Out-Null
}
function EmitFmtInt($instrs) {
    Emit $OC::Ldloca_S $vH | Out-Null
    foreach ($x in $instrs) { $script:il.Append($x) }
    Emit $OC::Call $refInt | Out-Null
}
Emit $OC::Ldarg_3 | Out-Null
Emit $OC::Ldind_I4 | Out-Null
Emit $OC::Stloc $vReq | Out-Null
Emit $OC::Ldc_I4 ([int32]150) | Out-Null
Emit $OC::Stloc $vMax | Out-Null
$lblSkip30 = $il.Create($OC::Nop)
Emit $OC::Ldarg_0 | Out-Null
Emit $OC::Ldc_I4_2 | Out-Null
Emit $OC::Bne_Un $lblSkip30 | Out-Null
Emit $OC::Ldc_I4_S ([sbyte]30) | Out-Null
Emit $OC::Stloc $vMax | Out-Null
$il.Append($lblSkip30)
$lblFalse = $il.Create($OC::Nop); $lblTrue = $il.Create($OC::Nop); $lblSet = $il.Create($OC::Nop)
Emit $OC::Ldloc $vReq | Out-Null
Emit $OC::Ldc_I4_S ([sbyte]10) | Out-Null
Emit $OC::Bne_Un $lblFalse | Out-Null
Emit $OC::Ldsfld $fieldReq | Out-Null
Emit $OC::Ldc_I4_S ([sbyte]10) | Out-Null
Emit $OC::Beq $lblFalse | Out-Null
Emit $OC::Ldsfld $fieldReq | Out-Null
Emit $OC::Ldloc $vMax | Out-Null
Emit $OC::Ble $lblTrue | Out-Null
$il.Append($lblFalse)
Emit $OC::Ldc_I4_0 | Out-Null
Emit $OC::Br $lblSet | Out-Null
$il.Append($lblTrue)
Emit $OC::Ldc_I4_1 | Out-Null
$il.Append($lblSet)
Emit $OC::Stloc $vFlag | Out-Null
$lblApplyEnd = $il.Create($OC::Nop)
Emit $OC::Ldloc $vFlag | Out-Null
Emit $OC::Brfalse $lblApplyEnd | Out-Null
Emit $OC::Ldarg_3 | Out-Null
Emit $OC::Ldsfld $fieldReq | Out-Null
Emit $OC::Stind_I4 | Out-Null
$il.Append($lblApplyEnd)
Emit $OC::Ldloca_S $vH | Out-Null
Emit $OC::Ldc_I4 ([int32]200) | Out-Null
Emit $OC::Ldc_I4_7 | Out-Null
Emit $OC::Call $refCtor | Out-Null
EmitLit '[Checkpoint] START_REQUEST type='
EmitFmtInt @($il.Create($OC::Ldarg_0))
EmitLit ' party='
EmitFmtInt @($il.Create($OC::Ldarg_1))
EmitLit ' useTicket='
EmitFmtInt @($il.Create($OC::Ldarg_2))
EmitLit ' requestedFloor='
EmitFmtInt @($il.Create($OC::Ldloc, $vReq))
EmitLit ' sentFloor='
EmitFmtInt @($il.Create($OC::Ldarg_3), $il.Create($OC::Ldind_I4))
EmitLit ' rewritten='
Emit $OC::Ldloca_S $vH | Out-Null
Emit $OC::Ldloc $vFlag | Out-Null
Emit $OC::Call $refBool | Out-Null
EmitLit ' cap='
EmitFmtInt @($il.Create($OC::Ldloc, $vMax))
Emit $OC::Ldloca_S $vH | Out-Null
Emit $OC::Call $refToStringClear | Out-Null
Emit $OC::Call $refWarn | Out-Null
Emit $OC::Ret | Out-Null
Write-Host 'step2 prefix rebuilt'

# ---------- 3. NetherRoute.CurrentNetherType ----------
$fCurType = New-Object Mono.Cecil.FieldDefinition('CurrentNetherType', [Mono.Cecil.FieldAttributes]22, $int32)
$nr.Fields.Add($fCurType)
$cctor = $nr.Methods | Where-Object { $_.Name -eq '.cctor' } | Select-Object -First 1
$retC = $cctor.Body.Instructions[$cctor.Body.Instructions.Count - 1]
if ($retC.OpCode -ne $OC::Ret) { throw 'cctor ret not last' }
$cil = $cctor.Body.GetILProcessor()
$cil.InsertBefore($retC, $cil.Create($OC::Ldc_I4_1))
$cil.InsertBefore($retC, $cil.Create($OC::Stsfld, $fCurType))
$onResp = $nr.Methods | Where-Object { $_.Name -eq 'OnResponse' } | Select-Object -First 1
$asLong = $nr.Methods | Where-Object { $_.Name -eq 'AsLong' } | Select-Object -First 1
$hitLv = 0
foreach ($i in $onResp.Body.Instructions) {
    if ($i.OpCode -eq $OC::Ldc_I4_S -and ([int]$i.Operand) -eq 100) { $i.OpCode = $OC::Ldc_I4; $i.Operand = [int32]150; $hitLv++ }
}
if ($hitLv -ne 1) { throw "maxLevel 100 hit=$hitLv" }
$insCodes = $null
foreach ($i in $onResp.Body.Instructions) { if ($i.OpCode -eq $OC::Ldstr -and "$($i.Operand)" -eq 'm_nether_code_ids') { $insCodes = $i } }
if (-not $insCodes) { throw 'm_nether_code_ids not found' }
$idx = $onResp.Body.Instructions.IndexOf($insCodes)
$insLdloc = $onResp.Body.Instructions[$idx - 1]
if ($insLdloc.OpCode.Name -notlike 'ldloc*') { throw "expected ldloc before m_nether_code_ids, got $($insLdloc.OpCode.Name)" }
$oil = $onResp.Body.GetILProcessor()
$iSkip = $oil.Create($OC::Nop); $iAfter = $oil.Create($OC::Nop)
$seq = @()
$seq += $oil.Create($OC::Ldloc, $insLdloc.Operand)
$seq += $oil.Create($OC::Ldstr, 'm_nether_id')
$seq += $oil.Create($OC::Call, $asLong)
$seq += $oil.Create($OC::Conv_I4)
$seq += $oil.Create($OC::Dup)
$seq += $oil.Create($OC::Ldc_I4_0)
$seq += $oil.Create($OC::Ble, $iSkip)
$seq += $oil.Create($OC::Stsfld, $fCurType)
$seq += $oil.Create($OC::Br, $iAfter)
foreach ($s in $seq) { $oil.InsertBefore($insLdloc, $s) }
$oil.InsertBefore($insLdloc, $iSkip)
$oil.InsertBefore($insLdloc, $oil.Create($OC::Pop))
$oil.InsertBefore($insLdloc, $iAfter)
# retarget branches that used to jump to the old anchor (skip maxLevel<=0 path) into the new block start
$retargeted = 0
foreach ($bi in $onResp.Body.Instructions) {
    if ($bi.Operand -is [Mono.Cecil.Cil.Instruction] -and [object]::ReferenceEquals($bi.Operand, $insLdloc)) {
        $bi.Operand = $seq[0]
        $retargeted++
    }
}
Write-Host "step3 nether type tracking ok (retargeted=$retargeted)"

# ---------- 3b. NetherAutoPather.GetNetherModel records NetherType whenever resolved ----------
$ap = $mod.GetType('AbyssSniff.Reroll.NetherAutoPather')
$gnm = $ap.Methods | Where-Object { $_.Name -eq 'GetNetherModel' } | Select-Object -First 1
$gi2 = @($gnm.Body.Instructions)
$ldRetNode = $null; $retInstr = $null
$last = $gi2[$gi2.Count - 1]
$prev = $gi2[$gi2.Count - 2]
if ($last.OpCode -eq $OC::Ret -and $prev.OpCode.Name -like 'ldloc*') { $ldRetNode = $prev; $retInstr = $last }
if (-not $ldRetNode) { throw 'GetNetherModel return block not found' }
$gil2 = $gnm.Body.GetILProcessor()
$gil2.InsertBefore($retInstr, $gil2.Create($OC::Dup))
$gil2.InsertBefore($retInstr, $gil2.Create($OC::Brfalse, $retInstr))
$gil2.InsertBefore($retInstr, $gil2.Create($OC::Dup))
$gil2.InsertBefore($retInstr, $gil2.Create($OC::Callvirt, $getNetherTypeDef))
$gil2.InsertBefore($retInstr, $gil2.Create($OC::Stsfld, $fCurType))
Write-Host 'step3b GetNetherModel records NetherType'

# ---------- 4. GetCurrentNetherTypeOrNether1 fallback ----------
$gi = @($gct.Body.Instructions)
$fb = $null; $fbRet = $null
for ($j = 0; $j -lt $gi.Count - 1; $j++) {
    if ($gi[$j].OpCode -eq $OC::Ldc_I4_1 -and $gi[$j + 1].OpCode -eq $OC::Ret) { $fb = $gi[$j]; $fbRet = $gi[$j + 1] }
}
if (-not $fb -or -not $fbRet) { throw 'fallback not found' }
$fb.OpCode = $OC::Ldsfld; $fb.Operand = $fCurType
$gil = $gct.Body.GetILProcessor()
$gil.InsertBefore($fbRet, $gil.Create($OC::Dup))
$gil.InsertBefore($fbRet, $gil.Create($OC::Brtrue, $fbRet))
$gil.InsertBefore($fbRet, $gil.Create($OC::Pop))
$gil.InsertBefore($fbRet, $gil.Create($OC::Ldc_I4_1))
Write-Host 'step4 fallback ok'

# ---------- 5. NetherRule.nether_type property ----------
$fNT = New-Object Mono.Cecil.FieldDefinition('<nether_type>k__BackingField', [Mono.Cecil.FieldAttributes]1, $int32)
$rule.Fields.Add($fNT)
$mat = [Mono.Cecil.MethodAttributes]2182
$getM = New-Object Mono.Cecil.MethodDefinition('get_nether_type', $mat, $int32)
$getIl = $getM.Body.GetILProcessor()
$getIl.Append($getIl.Create($OC::Ldarg_0))
$getIl.Append($getIl.Create($OC::Ldfld, $fNT))
$getIl.Append($getIl.Create($OC::Ret))
$setM = New-Object Mono.Cecil.MethodDefinition('set_nether_type', $mat, $voidT)
$pv = New-Object Mono.Cecil.ParameterDefinition('value', [Mono.Cecil.ParameterAttributes]0, $int32)
$setM.Parameters.Add($pv)
$setIl = $setM.Body.GetILProcessor()
$setIl.Append($setIl.Create($OC::Ldarg_0))
$setIl.Append($setIl.Create($OC::Ldarg_1))
$setIl.Append($setIl.Create($OC::Stfld, $fNT))
$setIl.Append($setIl.Create($OC::Ret))
$rule.Methods.Add($getM); $rule.Methods.Add($setM)
$prop = New-Object Mono.Cecil.PropertyDefinition('nether_type', [Mono.Cecil.PropertyAttributes]0, $int32)
$prop.GetMethod = $getM; $prop.SetMethod = $setM
$rule.Properties.Add($prop)
Write-Host 'step5 NetherRule property ok'

# ---------- 6. FindNetherRule filter ----------
$fnr = $da.Methods | Where-Object { $_.Name -eq 'FindNetherRule' } | Select-Object -First 1
$insCallMin = $null
foreach ($i in $fnr.Body.Instructions) {
    if ($i.OpCode -eq $OC::Callvirt -and $i.Operand -is [Mono.Cecil.MethodReference] -and $i.Operand.Name -eq 'get_floor_min') { $insCallMin = $i }
}
if (-not $insCallMin) { throw 'get_floor_min call not found' }
$idxMin = $fnr.Body.Instructions.IndexOf($insCallMin)
$insCheck = $fnr.Body.Instructions[$idxMin - 2]
if ($insCheck.OpCode -ne $OC::Ldarg_0) { throw "unexpected check start: $($insCheck.OpCode.Name)" }
$lblLoop = $null
for ($j = $idxMin + 1; $j -lt $fnr.Body.Instructions.Count; $j++) {
    $in = $fnr.Body.Instructions[$j]
    if ($in.OpCode.Name -like 'ldloca*' -and $in.Operand -is [Mono.Cecil.Cil.VariableDefinition] -and $in.Operand.Index -eq 0) { $lblLoop = $in; break }
}
if (-not $lblLoop) { throw 'loop target not found' }
$fil = $fnr.Body.GetILProcessor()
$ruleLocal = $fnr.Body.Variables[1]
$seq2 = @()
$seq2 += $fil.Create($OC::Ldloc, $ruleLocal)
$seq2 += $fil.Create($OC::Callvirt, $getM)
$seq2 += $fil.Create($OC::Brfalse, $insCheck)
$seq2 += $fil.Create($OC::Ldloc, $ruleLocal)
$seq2 += $fil.Create($OC::Callvirt, $getM)
$seq2 += $fil.Create($OC::Ldsfld, $fCurType)
$seq2 += $fil.Create($OC::Beq, $insCheck)
$seq2 += $fil.Create($OC::Br, $lblLoop)
foreach ($s in $seq2) { $fil.InsertBefore($insCheck, $s) }
Write-Host 'step6 FindNetherRule ok'

$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage5 written'
