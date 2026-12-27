$ErrorActionPreference = 'Stop'
[System.Reflection.Assembly]::LoadFrom('E:\XQS\dotabyss_x_cl\BepInEx\core\Mono.Cecil.dll') | Out-Null
$sd = 'C:\Users\sjl\AppData\Local\Deepseek Harness EAC\dpx\dsh-environments\eac-beta\tmp\stage13'
New-Item -ItemType Directory -Force $sd | Out-Null
Copy-Item 'E:\XQS\dotabyss_x_cl\BepInEx\plugins\AbyssSniff\AbyssSniff.dll' "$sd\AbyssSniff.dll" -Force
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.InMemory = $true
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$sd\AbyssSniff.dll", $rp)
$mod = $asm.MainModule
$ap = $mod.GetType('AbyssSniff.Reroll.AutoPlayer')
if (-not $ap) { throw 'AutoPlayer not found' }
$m = $ap.Methods | Where-Object { $_.Name -eq 'ScreenHasText' -and $_.Parameters.Count -eq 1 } | Select-Object -First 1
if (-not $m) { throw 'ScreenHasText not found' }
$mask = [int][Mono.Cecil.MethodAttributes]::MemberAccessMask
$cur = [int]$m.Attributes
$newAttrs = (($cur -band (-bnot $mask)) -bor [int][Mono.Cecil.MethodAttributes]::Assembly)
$m.Attributes = [Mono.Cecil.MethodAttributes]$newAttrs
Write-Host ("stage13: ScreenHasText accessibility {0} -> {1}" -f $cur, $newAttrs)
$asm.Write("$sd\AbyssSniff.dll")
Write-Host 'stage13 written'
