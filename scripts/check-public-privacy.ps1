[CmdletBinding()]
param([string]$ArtifactsPath)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
[xml]$versions = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props')
$version = [string]$versions.Project.PropertyGroup.WechatDuokaiVersion
$script:issues = [Collections.Generic.List[string]]::new()
$script:checked = 0
# Retain only the exact demo images reviewed for previous releases.
$reviewedScreenshots = @{
    'docs/assets/v1.4.0-about-light-901x513.png' = '4240B8AADCCBF3C342FE423EF7FFBBE30206F0B7C3E76BCFCB0B4C63ADD41299'
    'docs/assets/v1.4.0-confirm-dark.png' = 'F7AFF7A21DF28DB50BA13570991DB137A79E2549EC9F00A84156B856309B8417'
    'docs/assets/v1.4.0-exit-confirm-light.png' = '6DA2981F4A44417EAE12EC1022CCB29637FF7E01C935AA6B40621B07AE06E103'
    'docs/assets/v1.4.0-installer-complete-light.png' = 'E81D07B5831C7EEC2E56D83DF035FA95DC2F1078F8825AA86044E8D9DFA49BF6'
    'docs/assets/v1.4.0-installer-light.png' = '38762407B29399F8CD04334F84C295C484C220B7E77839264620E15B716F60D6'
    'docs/assets/v1.4.0-launch-dark-901x513.png' = 'CBAAB8928529977B8D5247705E44FAABEB2B7B5D53B23DF460D0819737751361'
    'docs/assets/v1.4.0-launch-halloween-901x513.png' = '6211B3783B4E9EC649C0C07EDA131B7D583FD9486C7C580BCC7A107E4E5B052D'
    'docs/assets/v1.4.0-launch-halloween-light-901x513.png' = '3881DD48D1A1D66D3E8B3E4E50618B0DB69E4F5BAB18F7E24AFD1E9E40B48E28'
    'docs/assets/v1.4.0-launch-light-901x513.png' = '179C5F04DBA184A529992314A189B0F0142CA2BB27660D0AABD531321A2C9E13'
    'docs/assets/v1.4.0-main-dark-1920x1080.png' = '78B2BAEAF5B7CF174673148B1D8575CD340D1F11CB5D2F89E9279E1C8C3641FD'
    'docs/assets/v1.4.0-main-dark-901x513.png' = '842E288C7AED5E153FFE33AD8C1E34BAF48DA207447265A696DF922108323849'
    'docs/assets/v1.4.0-main-halloween-901x513.png' = '41BCD1E19F62FD6E5D9F65E9300FA64172392EF4743695A392A2F0911845FA2C'
    'docs/assets/v1.4.0-main-halloween-light-901x513.png' = '1AE4F39D3C2D135B716C46DF4E8787A3A4A035DB6C212A3C3FAD0D89FD62B74C'
    'docs/assets/v1.4.0-main-light-901x513.png' = 'C10B9A2A2B90704BE7B07ACE047B26C327BF99B5F4E17FC6E05E572B9BE92D39'
    'docs/assets/v1.4.0-main-ultrawide-light-3440x1392.png' = '93ECB0C0D789F22EE4B7FE7BDCCCA968376F9BB792FB1E7F93B5520B7B4F38D2'
    'docs/assets/v1.4.0-picker-folder-light.png' = '239D584A31B55332C8DF52A299A9D5A1967E9AAFA5A5491B90D1FC6D3957212F'
    'docs/assets/v1.4.0-settings-dark-901x513.png' = '8F4110FB292442E0C635094762452900248FA38CB6182EED27F6B81A96E16728'
    'docs/assets/v1.4.0-settings-light-901x513.png' = '49AB2ED51679D0FDF8E24C0E5BC2A6E555B3A485B73DC489D4D48EEDCC7A85CB'
    'docs/assets/v1.4.0-themes-dark-901x513.png' = '115B52466EE6D57C8F6687B1743F412129911BCF2B3B6A59083B843D126A40B3'
    'docs/assets/v1.4.0-themes-halloween-901x513.png' = '9162D6134FB872942B2E8CE9685D53BA8F73DB4E7875C80282E6CD9930591DCE'
    'docs/assets/v1.4.0-themes-halloween-light-901x513.png' = '76EBFDF4D80AC353457CE45E3AEAF92CA3A3D13622004C7F844C684BB380780C'
    'docs/assets/v1.4.0-uninstaller-light.png' = '022C64D199483903A1910DEAAFC146E36EF3A89421AFAF23EDE9DA920DD7F32F'
    'docs/assets/v1.3.1-about-light-901x513.png' = 'AFE751E5E72D8B55014DF9E90E04138B20A5F8E6F7A3810D192AF95C14027E72'
    'docs/assets/v1.3.1-confirm-dark.png' = '46B05085C64E730E80FB40D9EC890EA2F67CAC7C71E3D47D0B8501D7044ABAF3'
    'docs/assets/v1.3.1-exit-confirm-light.png' = '30AF2372D234444936623C2301A2BB66561AAE44543BFD26B00346F56CC2336A'
    'docs/assets/v1.3.1-installer-complete-light.png' = '431121B5D343DDD1166971FE995CCC522D3DB4DE21DEC1D7649D93EFDBF0CB96'
    'docs/assets/v1.3.1-installer-light.png' = '41E20A5DA968EBD7BD7461116463D1C6A135C501F694FE32D1979C1A5479B686'
    'docs/assets/v1.3.1-main-dark-1920x1080.png' = '78B2BAEAF5B7CF174673148B1D8575CD340D1F11CB5D2F89E9279E1C8C3641FD'
    'docs/assets/v1.3.1-main-dark-901x513.png' = '842E288C7AED5E153FFE33AD8C1E34BAF48DA207447265A696DF922108323849'
    'docs/assets/v1.3.1-main-halloween-901x513.png' = '41BCD1E19F62FD6E5D9F65E9300FA64172392EF4743695A392A2F0911845FA2C'
    'docs/assets/v1.3.1-main-halloween-light-901x513.png' = '1AE4F39D3C2D135B716C46DF4E8787A3A4A035DB6C212A3C3FAD0D89FD62B74C'
    'docs/assets/v1.3.1-main-light-901x513.png' = 'C10B9A2A2B90704BE7B07ACE047B26C327BF99B5F4E17FC6E05E572B9BE92D39'
    'docs/assets/v1.3.1-main-ultrawide-light-3440x1392.png' = '7DEF7ECF24F5FBE3600E94209392D32136B7E131B7BDD9CC37A14AA715E2A27D'
    'docs/assets/v1.3.1-picker-folder-light.png' = '239D584A31B55332C8DF52A299A9D5A1967E9AAFA5A5491B90D1FC6D3957212F'
    'docs/assets/v1.3.1-settings-dark-901x513.png' = 'F09E106E6A5DE8A2861D582BC78C1372DF9403AC112CF18550892FC8A3C0F5F7'
    'docs/assets/v1.3.1-settings-light-901x513.png' = '246622436BD7E2720C6FE465B301082A66B4C08E2931C4FDE1D7C598A570E470'
    'docs/assets/v1.3.1-themes-dark-901x513.png' = '29FEB1EBB2DC02D2F515943324AB643C91D588F4263A6F4B7ED11074658C31CA'
    'docs/assets/v1.3.1-themes-halloween-901x513.png' = '6181B3A18CACB112704243C2D2BF1C4AF75F483879840C30213565AE24F14100'
    'docs/assets/v1.3.1-themes-halloween-light-901x513.png' = '8450E2674CEE571E66BDEE540709DFA311BF665F47F8ADCFB0DA090B93235C54'
    'docs/assets/v1.3.1-uninstaller-light.png' = '022C64D199483903A1910DEAAFC146E36EF3A89421AFAF23EDE9DA920DD7F32F'
    'docs/assets/v1.3.0-about-light-901x513.png' = 'B6E297C37080C30653A12C9E8DE9DE35703875D1200E16E147A7E0801F2BDA86'
    'docs/assets/v1.3.0-confirm-dark.png' = '9B39BF4C98A9E46A49CB97B14A2E99B42EE0F24C8BC8594F961A39DDE3A776B2'
    'docs/assets/v1.3.0-exit-confirm-light.png' = '6F1D992BD71776715B031660C96E68AA7C0480E9651A8473C934B6BAE023F439'
    'docs/assets/v1.3.0-installer-complete-light.png' = '839180C3102B293D062A2E818D39D705FC09EEBCF34FE828BA4BBE8AD81147C2'
    'docs/assets/v1.3.0-installer-light.png' = 'EF780311A7615C706A775AB83C502F6EAB387C20F75099BD732F3F702CB7260F'
    'docs/assets/v1.3.0-main-dark-1920x1080.png' = 'B7BE29DD7ED59B28699130294D94578DEAA098DEA2D17EBCEF1D1AC4A3A960BC'
    'docs/assets/v1.3.0-main-dark-901x513.png' = 'C0EDB526421E77EDEA22DE28F08ECF6761263E8F899720D74060D4E1A6CC3EB9'
    'docs/assets/v1.3.0-main-halloween-901x513.png' = '41BCD1E19F62FD6E5D9F65E9300FA64172392EF4743695A392A2F0911845FA2C'
    'docs/assets/v1.3.0-main-halloween-light-901x513.png' = '88D78E2438D708C4CBF4F359F03020F90639FB7553C23EA3E2EA9C6AE1186AF9'
    'docs/assets/v1.3.0-main-light-901x513.png' = '364F59F67D00F3461BB2F8BE5535444B5773AAF8CE989B8CB4B5550F990D286C'
    'docs/assets/v1.3.0-main-ultrawide-light-3440x1392.png' = 'AF4C9ACBDDD236EEFA873EA0CB5CDB3E205BAED40A27A3ED343FDD96CA1AB52E'
    'docs/assets/v1.3.0-picker-folder-light.png' = '239D584A31B55332C8DF52A299A9D5A1967E9AAFA5A5491B90D1FC6D3957212F'
    'docs/assets/v1.3.0-settings-dark-901x513.png' = 'BD0EDCD67530210CE69B9D7A48F4A41B1DB51D89C5B9871D140FB09DCE2D2119'
    'docs/assets/v1.3.0-settings-light-901x513.png' = 'C43EEFEA77A23AC56C308C1D8E60A27F96BAFCA72FE4E607EBAE5E3924A65D73'
    'docs/assets/v1.3.0-themes-dark-901x513.png' = 'A1B7B1751CF5906A7B540AD13C56D12C08A8C1CF232E2D07113C752BEB31ADC6'
    'docs/assets/v1.3.0-themes-halloween-901x513.png' = 'C2B248DD77D061C5FA891E59C9B3BE9864BB2BE899B989550D57B28071F2B8CE'
    'docs/assets/v1.3.0-themes-halloween-light-901x513.png' = '4B5E930E78C78FAAB1667076A2005EA5B707FE9F6F324BF65C90E730FEE41937'
    'docs/assets/v1.3.0-uninstaller-light.png' = '972E4449C90D4C69FB594F252D1DD43AB5D2DC4876ED9062BD244468CEBDFEDE'
    'docs/assets/v1.2.3-main-dark-901x513.png' = '6F2F2AEFDB0A6299036893CC21EEB6C211EB21DC735CE79EA8726480A17C2D0F'
    'docs/assets/v1.2.3-main-light-901x513.png' = 'FE608637857F3EEBE86039483F5A804F8FDB34F10A055AC860DAE91A4441A42C'
    'docs/assets/v1.2.3-settings-dark-901x513.png' = 'B19812609E267F6EA53F08AE5580D583F12916D01E396E77E7062ACB209F5E85'
    'docs/assets/v1.2.3-settings-light-901x513.png' = '9BB4C653074ABEC78B3DA5BB3BAE4306833AEBB18A7A731294CF556BE8150D9F'
}
$privatePath = '(?i)\b[a-z]:\\(?:Users\\(?!Public\\|Default\\|runneradmin\\)|Acode\\|A IDM download path\\|中文安装地址\\|EnglishDownloadInstallPath\\|Visual Studio\\)'
$credential = '(?:gh[pousr]_[a-zA-Z0-9]{30,}|github_pat_[a-zA-Z0-9_]{50,}|AKIA[A-Z0-9]{16}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)'

function Test-PublicBytes([string]$name, [byte[]]$bytes) {
    $script:checked++
    if ($name -match '(?i)(^|/|\\)(\.env(?:\..*)?|settings\.ini(?:\.bak)?|theme\.ini|diagnostic-[^/\\]+\.txt)$|\.(?:pfx|p12|pem|suo|pdb|dmp)$') {
        $script:issues.Add("禁止发布的本地数据或密钥文件：$name")
    }
    if ($name -match '(?i)\.(png|ico|jpg|jpeg)$') { return }
    $texts = @([Text.Encoding]::UTF8.GetString($bytes))
    if ($name -match '(?i)\.(exe|dll)$') { $texts += [Text.Encoding]::Unicode.GetString($bytes) }
    foreach ($text in $texts) {
        $normalized = $text.Replace('\\', '\')
        if ([regex]::IsMatch($normalized, $privatePath)) { $script:issues.Add("未脱敏的本机路径：$name") }
        if ([regex]::IsMatch($text, $credential)) { $script:issues.Add("疑似访问凭据：$name") }
    }
}

$tracked = & git -c core.quotepath=false -C $root ls-files --cached --others --exclude-standard
if ($LASTEXITCODE -ne 0) { throw '无法枚举待发布源码。' }
foreach ($relative in $tracked) {
    $path = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    if ($relative -match '^docs/assets/v[0-9].*\.png$' -and
        $relative -notmatch '-logo-' -and -not $relative.StartsWith('docs/assets/v1.1.8-') -and
        -not $relative.StartsWith('docs/assets/v1.1.9-') -and
        -not $relative.StartsWith('docs/assets/v1.1.10-') -and
        -not $relative.StartsWith('docs/assets/v1.1.11-') -and
        -not $relative.StartsWith('docs/assets/v1.2.0-') -and
        -not $relative.StartsWith('docs/assets/v1.2.1-') -and
        -not $relative.StartsWith('docs/assets/v1.2.2-') -and
        -not ($reviewedScreenshots.ContainsKey($relative) -and (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $reviewedScreenshots[$relative]) -and
        -not $relative.StartsWith('docs/assets/v' + $version + '-')) {
        $script:issues.Add("旧的非演示界面图片不再进入当前发布树：$relative")
    }
    Test-PublicBytes $relative ([IO.File]::ReadAllBytes($path))
}

if ($ArtifactsPath) {
    Add-Type -AssemblyName System.IO.Compression
    $drop = (Resolve-Path -LiteralPath $ArtifactsPath).Path
    foreach ($file in Get-ChildItem -LiteralPath $drop -File -Recurse -Force) {
        $relative = $file.FullName.Substring($drop.Length).TrimStart('\', '/')
        if ($file.Extension -ne '.zip') {
            Test-PublicBytes ('artifact/' + $relative) ([IO.File]::ReadAllBytes($file.FullName))
            continue
        }
        $stream = [IO.File]::OpenRead($file.FullName)
        try {
            $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read)
            try {
                $total = 0L
                foreach ($entry in $zip.Entries) {
                    $total += $entry.Length
                    if ($entry.Length -gt 20MB -or $total -gt 150MB) { throw '发布 ZIP 超出扫描大小限制。' }
                    if ($entry.FullName.EndsWith('/')) { continue }
                    $input = $entry.Open()
                    $memory = [IO.MemoryStream]::new()
                    try { $input.CopyTo($memory); Test-PublicBytes ($relative + '::' + $entry.FullName) $memory.ToArray() }
                    finally { $input.Dispose(); $memory.Dispose() }
                }
            } finally { $zip.Dispose() }
        } finally { $stream.Dispose() }
    }
}
if ($script:issues.Count) {
    $script:issues | Sort-Object -Unique | ForEach-Object { Write-Host $_ }
    throw '公开资料隐私检查未通过；报告不输出实际凭据值。'
}
"公开资料隐私检查通过：$script:checked 个文件或 ZIP 条目。"
