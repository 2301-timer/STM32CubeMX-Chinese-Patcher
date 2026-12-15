[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$agentJar = Join-Path $projectRoot 'src\STM32CubeMX.ChinesePatcher\Resources\Payload\stm32cubemx-zh-agent.jar'
$temporaryRoot = [IO.Directory]::CreateTempSubdirectory('stm32cubemx-zh-agent-').FullName
$classes = Join-Path $temporaryRoot 'classes'
$stubs = Join-Path $temporaryRoot 'stubs'
$updatedJar = Join-Path $temporaryRoot 'stm32cubemx-zh-agent.jar'
$manifest = Join-Path $temporaryRoot 'MANIFEST.MF'

try {
    $stubSources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'agent\stubs') -Filter '*.java' -File -Recurse)
    $sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'agent\src') -Filter '*.java' -File -Recurse)
    if ($sources.Count -eq 0 -or $stubSources.Count -eq 0) {
        throw 'Agent 源文件或编译期存根缺失。'
    }

    & javac --release 21 -encoding UTF-8 -d $stubs @($stubSources.FullName)
    if ($LASTEXITCODE -ne 0) {
        throw "编译 ST 签名存根失败，退出码：$LASTEXITCODE"
    }
    & javac --release 21 -encoding UTF-8 -classpath $stubs -d $classes @($sources.FullName)
    if ($LASTEXITCODE -ne 0) {
        throw "Agent 编译失败，退出码：$LASTEXITCODE"
    }

    @(
        'Manifest-Version: 1.0'
        'Premain-Class: com.codex.cubemx.zh.CubeMxZhCompatibilityAgent'
        'Can-Redefine-Classes: false'
        'Can-Retransform-Classes: false'
        ''
    ) | Set-Content -LiteralPath $manifest -Encoding utf8NoBOM

    # 固定 ZIP 时间戳，仅打包 Agent，编译期存根不进入发布载荷。
    & jar --create --date=2000-01-01T00:00:00Z --file $updatedJar --manifest $manifest -C $classes com/codex/cubemx/zh
    if ($LASTEXITCODE -ne 0) {
        throw "Agent 打包失败，退出码：$LASTEXITCODE"
    }

    Copy-Item -LiteralPath $updatedJar -Destination $agentJar -Force
    Write-Host "Agent 已更新：$agentJar"
}
finally {
    if ([IO.Path]::GetDirectoryName($temporaryRoot) -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force
    }
}
