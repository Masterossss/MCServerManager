param([ValidateSet("WiFi","Radmin")][string]$Mode="Radmin",[switch]$CheckOnly,[switch]$Panel)
$ErrorActionPreference="Stop"
trap {if($Panel){[IO.File]::WriteAllText((Join-Path $PSScriptRoot "panel-error.txt"),$_.Exception.Message,[Text.UTF8Encoding]::new($true))};break}
Set-Location -LiteralPath (Join-Path $PSScriptRoot "server")
$java=Join-Path $env:APPDATA ".minecraft\runtime\java-runtime-delta\bin\java.exe"
if (!(Test-Path -LiteralPath $java)) { throw "找不到 Minecraft 的 Java 21 运行库，请检查 $java" }
$aliasName=if($Mode -eq "WiFi"){"WLAN"}else{"Radmin VPN"}
$addr=@(Get-NetIPAddress -AddressFamily IPv4 -InterfaceAlias $aliasName -ErrorAction SilentlyContinue | Where-Object {$_.AddressState -eq 'Preferred' -and $_.IPAddress -notlike '169.254.*'})
if($addr.Count -ne 1 -or (Get-NetAdapter -Name $aliasName).Status -ne 'Up'){throw "请检查 $aliasName 是否已连接，必须有一个可用的 IPv4 地址。"}
$ip=$addr[0].IPAddress
if($Mode -eq 'WiFi' -and $ip -notmatch '^(10\.|192\.168\.|172\.(1[6-9]|2[0-9]|3[01])\.)'){throw "Wi-Fi 未取得内网地址。为避免暴露离线服，请使用 Radmin 模式。"}
if($Mode -eq 'Radmin' -and $ip -notmatch '^26\.'){throw "请检查 Radmin VPN 是否在线。"}
Write-Host ("本次使用 {0}    加入地址  {1}:25565" -f $aliasName,$ip) -ForegroundColor Cyan
Write-Host '这台电脑和朋友都用上面这个地址。Wi-Fi 地址可能随网络变化。'
if($CheckOnly){return}
if([System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains 25565){throw '端口 25565 正在使用。切换模式前请在原窗口输入 stop 并等待保存完成。'}
$lockPath=Join-Path $PSScriptRoot 'running.lock'
$guard=[IO.File]::Open($lockPath,'OpenOrCreate','ReadWrite','None')
try {
 $prop=(Resolve-Path -LiteralPath 'server.properties').Path
 $utf8=New-Object Text.UTF8Encoding($false)
 $s=[IO.File]::ReadAllText($prop,$utf8)
 if($s -notmatch '(?m)^server-ip='){throw 'server.properties 中没有 server-ip，已停止启动。'}
 $s=$s -replace '(?m)^server-ip=[^\r\n]*',("server-ip="+$ip)
 [IO.File]::WriteAllText($prop,$s,$utf8)
 $list=(Resolve-Path -LiteralPath 'whitelist.json').Path
 $players=@([IO.File]::ReadAllText($list,$utf8) | ConvertFrom-Json | ForEach-Object {if($_){$_}})
 Write-Host '离线模式无法验证身份，只和可信玩家联机。不要在公共群分享地址或给陌生人 OP。' -ForegroundColor Yellow
 if($players.Count){Write-Host ("当前白名单  "+($players.name -join "、"))}
 else {Write-Host '白名单为空。请先输入你自己的 PCL 游戏名。' -ForegroundColor Yellow}
 $names=if($Panel){""}else{Read-Host '添加游戏名，多个用空格或逗号分隔，保持大小写。无需添加直接回车'}
 $added=0
 foreach($n in ($names -split '[\s,，、]+')){
  if(!$n -or $players.name -ccontains $n){continue}
  if($n.Length -gt 16 -or $n -match '[\x00-\x20\x7F]'){throw "游戏名长度或字符不合适，请检查 $n"}
  $md5=[Security.Cryptography.MD5]::Create()
  try{$bytes=$md5.ComputeHash([Text.Encoding]::UTF8.GetBytes("OfflinePlayer:"+$n))}finally{$md5.Dispose()}
  $bytes[6]=($bytes[6] -band 15) -bor 48
  $bytes[8]=($bytes[8] -band 63) -bor 128
  $hex=[BitConverter]::ToString($bytes).Replace('-','').ToLowerInvariant()
  $players+=[pscustomobject]@{uuid=([Guid]::ParseExact($hex,'N')).ToString();name=$n}
  $added++
 }
 if($added){
  $tmp=$list+'.new'
  [IO.File]::WriteAllText($tmp,(ConvertTo-Json -InputObject $players -Depth 4),$utf8)
  [IO.File]::Replace($tmp,$list,$list+'.bak')
  Write-Host ("白名单  "+($players.name -join "、")) -ForegroundColor Green
 }
 if(!$players.Count){Write-Host '白名单仍为空，暂时无人能进入。可在开服后输入 whitelist add 游戏名。' -ForegroundColor Yellow}
 Write-Host '看到 Done 后再等约 15 秒加入。关服请在这里输入 stop，等待保存完成。' -ForegroundColor Green
 $host.UI.RawUI.WindowTitle="Cobblemon 6.1 | $aliasName | $ip"+":25565"
 & $java '@launch.args'
 if($LASTEXITCODE -ne 0){throw "服务端退出，代码 $LASTEXITCODE。请查看 server\logs\latest.log。"}
} finally {$guard.Dispose()}



