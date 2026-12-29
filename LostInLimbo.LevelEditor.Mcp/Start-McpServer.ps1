<#
.SYNOPSIS
  Builds the MCP server and runs a copy of it. Claude Code starts the server with this (see .mcp.json).
.DESCRIPTION
  Windows locks the files of a running program. Each session of Claude Code therefore runs its own copy, so that no running server
  keeps another session from building a changed one.
  stdout belongs to the protocol: this script writes only to stderr, and the server gets stdin, stdout and stderr as they are.
.PARAMETER OutputRoot
  Folder for the build and the copies.
#>
param([string] $OutputRoot = (Join-Path $PSScriptRoot '..\Bin\McpServer'))

$ErrorActionPreference = 'Stop'
$name = 'LostInLimbo.LevelEditor.Mcp'
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
$copies = Join-Path $OutputRoot 'run'

# Builds and copies one at a time: sessions often start together. The wait is shorter than the time Claude Code gives a server to start.
$lock = New-Object Threading.Mutex($false, "Local\$name.Start")
$isOwned = $false
try {
  try { $isOwned = $lock.WaitOne(25000) }
  catch [Threading.AbandonedMutexException] { $isOwned = $true } # The one before was killed; the build repairs what it left.
  if (-not $isOwned) { throw 'Another session is still building the MCP server. Try again with /mcp.' }

  # The build gets no stdin: what is in there is for the server. It leaves no processes behind that would hold on to our streams.
  $ErrorActionPreference = 'Continue' # Else Windows PowerShell takes the first line of stderr for an error of this script.
  $output = $null | & dotnet build (Join-Path $PSScriptRoot "$name.csproj") --artifacts-path $OutputRoot --verbosity quiet --nologo -nodeReuse:false 2>&1
  $buildExitCode = $LASTEXITCODE
  $ErrorActionPreference = 'Stop'
  if ($buildExitCode -ne 0) {
    $output | ForEach-Object { [Console]::Error.WriteLine("$_") }
    throw 'The MCP server could not be built.'
  }

  # Removes copies that no longer run. Windows refuses to delete the .exe of a running one, which then stays whole.
  New-Item -ItemType Directory -Force $copies | Out-Null
  foreach ($old in Get-ChildItem -LiteralPath $copies -Directory) {
    try {
      $exe = Join-Path $old.FullName "$name.exe"
      if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe -Force }
      Remove-Item -LiteralPath $old.FullName -Recurse -Force
    }
    catch { } # Still running, or just ending: the next start tries again.
  }

  $copy = Join-Path $copies ([Guid]::NewGuid().ToString('N'))
  Copy-Item -LiteralPath (Join-Path $OutputRoot "bin\$name\debug") -Destination $copy -Recurse

  # Without redirection the server inherits our streams, so PowerShell never touches the protocol.
  $start = New-Object Diagnostics.ProcessStartInfo (Join-Path $copy "$name.exe")
  $start.UseShellExecute = $false
  $start.WorkingDirectory = (Get-Location).ProviderPath
  $server = [Diagnostics.Process]::Start($start)
}
catch {
  [Console]::Error.WriteLine($_.Exception.Message)
  exit 1
}
finally {
  if ($isOwned) { $lock.ReleaseMutex() }
  $lock.Dispose()
}

$server.WaitForExit()
exit $server.ExitCode
