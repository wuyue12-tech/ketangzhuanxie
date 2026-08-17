param()

$ErrorActionPreference = "Stop"
$secretDirectory = Join-Path $env:LOCALAPPDATA "ClassroomOverlay\secrets"
$secretPath = Join-Path $secretDirectory "volcengine-api-key.bin"

Write-Host "请输入火山引擎新控制台生成的 API Key。"
Write-Host "输入内容不会显示，也不会写入项目或 Git。"
$secureKey = Read-Host "API Key" -AsSecureString
if ($secureKey.Length -eq 0) {
    throw "API Key 不能为空。"
}

$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureKey)
$clearBytes = $null
try {
    $clearText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    $clearBytes = [Text.Encoding]::UTF8.GetBytes($clearText)
    $encrypted = [Security.Cryptography.ProtectedData]::Protect(
        $clearBytes,
        $null,
        [Security.Cryptography.DataProtectionScope]::CurrentUser)

    New-Item -ItemType Directory -Path $secretDirectory -Force | Out-Null
    [IO.File]::WriteAllBytes($secretPath, $encrypted)
}
finally {
    if ($clearBytes) {
        [Array]::Clear($clearBytes, 0, $clearBytes.Length)
    }
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
}

Write-Host "配置完成：API Key 已用当前 Windows 账户的 DPAPI 加密保存。" -ForegroundColor Green
Write-Host "现在可启动课堂转写并点击“开始”；若程序已运行，请关闭后重新启动。"
