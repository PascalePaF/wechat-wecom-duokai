[CmdletBinding()]
param([string]$ArtifactsPath)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
[xml]$versions = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props')
$version = [string]$versions.Project.PropertyGroup.WechatDuokaiVersion
$script:issues = [Collections.Generic.List[string]]::new()
$script:checked = 0
# Retain only the exact demo images reviewed for the previous release.
$reviewedScreenshots = @{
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
