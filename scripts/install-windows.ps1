param(
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA "ClassroomOverlay"),
    [string]$ModelDirectory = "",
    [ValidateSet("Volcengine", "Local", "Mock")]
    [string]$Provider = "Volcengine",
    [switch]$NoStartup
)

$ErrorActionPreference = "Stop"

$runningProcess = Get-Process -Name "ClassroomOverlay.App" -ErrorAction SilentlyContinue
if ($runningProcess) {
    throw "课堂转写正在运行。请先点击右上角关闭按钮，再重新安装。"
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot "src\ClassroomOverlay.App\ClassroomOverlay.App.csproj"
$publishDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ("classroom-overlay-publish-" + [Guid]::NewGuid())

function New-AppShortcut {
    param(
        [Parameter(Mandatory = $true)][string]$ShortcutPath,
        [Parameter(Mandatory = $true)][string]$TargetPath,
        [string]$Arguments = ""
    )

    $shortcutDirectory = Split-Path -Parent $ShortcutPath
    New-Item -ItemType Directory -Path $shortcutDirectory -Force | Out-Null

    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($ShortcutPath)
    $shortcut.TargetPath = $TargetPath
    $shortcut.Arguments = $Arguments
    $shortcut.WorkingDirectory = Split-Path -Parent $TargetPath
    $shortcut.Description = "课堂实时语音转写"
    $shortcut.IconLocation = "$TargetPath,0"
    $shortcut.Save()
}

try {
    Write-Host "正在发布 Windows 可执行程序…"
    dotnet publish $projectPath `
        --configuration Release `
        --runtime win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        --output $publishDirectory

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish 失败，请检查 .NET 8 SDK 和构建错误。"
    }

    New-Item -ItemType Directory -Path $InstallDirectory -Force | Out-Null
    Copy-Item -Path (Join-Path $publishDirectory "*") -Destination $InstallDirectory -Recurse -Force

    $exePath = Join-Path $InstallDirectory "ClassroomOverlay.App.exe"
    if (-not (Test-Path $exePath)) {
        throw "发布完成后未找到 $exePath。"
    }

    $launchArguments = ""
    if ($Provider -eq "Volcengine") {
        $launchArguments = "--provider volcengine"
    }
    elseif ($Provider -eq "Local") {
        if ([string]::IsNullOrWhiteSpace($ModelDirectory)) {
            throw "选择 Local 时必须通过 -ModelDirectory 指定本地模型目录。"
        }
        $resolvedModelDirectory = (Resolve-Path $ModelDirectory).Path
        $launchArguments = "--model-dir `"$resolvedModelDirectory`""
    }

    $desktopDirectory = [Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)
    $startMenuDirectory = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
    $startupDirectory = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Startup"

    New-AppShortcut `
        -ShortcutPath (Join-Path $desktopDirectory "课堂转写.lnk") `
        -TargetPath $exePath `
        -Arguments $launchArguments

    New-AppShortcut `
        -ShortcutPath (Join-Path $startMenuDirectory "课堂转写.lnk") `
        -TargetPath $exePath `
        -Arguments $launchArguments

    $startupShortcut = Join-Path $startupDirectory "课堂转写.lnk"
    if ($NoStartup) {
        if (Test-Path $startupShortcut) {
            Remove-Item $startupShortcut -Force
        }
    }
    else {
        $startupArguments = "--start-hidden"
        if ($launchArguments) {
            $startupArguments = "$startupArguments $launchArguments"
        }

        New-AppShortcut `
            -ShortcutPath $startupShortcut `
            -TargetPath $exePath `
            -Arguments $startupArguments
    }

    if ($launchArguments) {
        Start-Process -FilePath $exePath -ArgumentList $launchArguments
    }
    else {
        Start-Process -FilePath $exePath
    }

    Write-Host ""
    Write-Host "安装完成：$exePath" -ForegroundColor Green
    Write-Host "已创建桌面和开始菜单快捷方式。"
    if (-not $NoStartup) {
        Write-Host "已设置登录后后台启动；以后按 Ctrl+Alt+O 即可唤醒。"
    }
    if ($Provider -eq "Mock") {
        Write-Host "当前未配置本地语音模型，程序将使用 Mock 演示。" -ForegroundColor Yellow
    }
    elseif ($Provider -eq "Volcengine") {
        Write-Host "首次使用请在软件中点击“API 设置”，输入火山引擎 API Key。" -ForegroundColor Yellow
    }
}
finally {
    if (Test-Path $publishDirectory) {
        Remove-Item $publishDirectory -Recurse -Force
    }
}
