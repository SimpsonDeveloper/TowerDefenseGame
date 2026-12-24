<#
Convert a film to H.264 with the encoder built into Windows.

  tools/to-mp4.ps1 in.avi out.mp4 [-Megabits 4]
#>
param([Parameter(Mandatory)][string]$In, [Parameter(Mandatory)][string]$Out, [double]$Megabits = 4)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
$null = [Windows.Media.Transcoding.MediaTranscoder, Windows.Media, ContentType = WindowsRuntime]
$null = [Windows.Media.MediaProperties.MediaEncodingProfile, Windows.Media, ContentType = WindowsRuntime]

# WinRT calls return their own kind of task, which PowerShell 5.1 can only wait for by reflection.
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
function Wait-For($operation, [Type]$result) {
    $method = ($asTask | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
    $method.MakeGenericMethod($result).Invoke($null, @($operation)).GetAwaiter().GetResult()
}
function Wait-Progress($action) {
    $method = ($asTask | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncActionWithProgress`1' })[0]
    $method.MakeGenericMethod([double]).Invoke($null, @($action)).GetAwaiter().GetResult() | Out-Null
}

$source = Wait-For ([Windows.Storage.StorageFile]::GetFileFromPathAsync((Resolve-Path $In).Path)) ([Windows.Storage.StorageFile])
[IO.File]::WriteAllBytes($Out, @())
$target = Wait-For ([Windows.Storage.StorageFile]::GetFileFromPathAsync((Resolve-Path $Out).Path)) ([Windows.Storage.StorageFile])

$quality = [Windows.Media.MediaProperties.VideoEncodingQuality]::HD720p
$encoding = [Windows.Media.MediaProperties.MediaEncodingProfile]::CreateMp4($quality)
$encoding.Video.Bitrate = [uint32]($Megabits * 1e6)
$encoding.Video.FrameRate.Numerator = 30
$encoding.Video.FrameRate.Denominator = 1

$transcoder = New-Object Windows.Media.Transcoding.MediaTranscoder
$job = Wait-For ($transcoder.PrepareFileTranscodeAsync($source, $target, $encoding)) ([Windows.Media.Transcoding.PrepareTranscodeResult])
if (-not $job.CanTranscode) { Remove-Item $Out; throw "Windows cannot convert this film: $($job.FailureReason)" }
Wait-Progress ($job.TranscodeAsync())
