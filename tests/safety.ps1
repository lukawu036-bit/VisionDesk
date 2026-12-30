# Run with pwsh.exe -NoProfile -File tests\safety.ps1
# Check known WinForms API entry points. This is a source regression test.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$rules = [ordered]@{
    'session or power control' = '\b(?:LockWorkStation|WTSDisconnectSession|WTSLogoffSession|ExitWindowsEx|InitiateSystemShutdown(?:Ex)?[AW]?|InitiateShutdown[AW]?|SetSuspendState|SetSystemPowerState|SetThreadExecutionState|PowerSetActiveScheme|SC_MONITORPOWER|SC_SCREENSAVE)\b'
    'synthetic input' = '\b(?:SendInput|BlockInput|mouse_event|keybd_event|SendKeys\s*\.\s*Send(?:Wait)?|SetPhysicalCursorPos|SetCursorPos[AW]|ClipCursor)\s*\(|\bCursor\s*\.\s*Position\s*=(?!=)'
    'shell or process execution' = '\b(?:Process\s*\.\s*Start|ProcessStartInfo|ShellExecute(?:Ex)?[AW]?|WinExec|CreateProcess[AW]?|CreateProcessAsUser[AW]?|PowerShell\s*\.\s*Create|InvokeCommand\s*\.\s*InvokeScript)\s*\(|\bWScript\.Shell\b'
    'system or network changes' = '\b(?:RegSetValue(?:Ex)?[AW]?|Registry\s*\.\s*SetValue|ChangeServiceConfig2?[AW]?|ControlService|SetIfEntry2?|SetIpInterfaceEntry|WNetCancelConnection2?[AW]?|NetDisableUserAccount|RasHangUp[AW]?|Disable-NetAdapter|Set-NetFirewallRule|Set-NetConnectionProfile)\b'
    'automatic media controls' = '\b(?:SetMute|SetMasterVolumeLevel(?:Scalar)?|waveOutSetVolume|APPCOMMAND_VOLUME_MUTE|APPCOMMAND_MEDIA_PLAY_PAUSE)\b'
}

# Match a method or if-block, including nested blocks. Exclude quoted literals
# before using it so braces in UI text cannot change the scope of the test.
$block = '\{(?:[^{}]|(?<level>\{)|(?<-level>\}))*(?(level)(?!))\}'
function Test-DeskSource([string] $name, [string] $raw) {
    $source = $raw -replace '(?s:/\*.*?\*/)|(?m:^\s*//.*$)', ''
    # The only allowed external launch is an explicit guide reference button.
    if ($name -eq 'GuideLink.cs') {
        if (!$source.Contains('result.Scheme!=Uri.UriSchemeHttps') -or !$source.Contains('Uri valid=Check(text);') -or
            !$source.Contains('if(valid==null)return false;')) {return 'missing HTTPS validation'}
        $source = $source.Replace('Process.Start(valid.AbsoluteUri)', 'UserRequestedHttpsLink')
    }
    foreach ($rule in $rules.GetEnumerator()) {
        if ($source -match $rule.Value) { return "$($rule.Key) ($($Matches[0]))" }
    }
    $code = $source -replace '@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|''(?:\\.|[^''\\])*''|//[^\n]*', '""'

    # Accept only the native declaration and the single guarded move in Jump.
    if ($name -eq 'DesktopSignals.cs') {
        $code = $code -replace 'private\s+static\s+extern\s+bool\s+SetCursorPos\s*\([^)]*\);', ''
        $jump = [regex]::Match($code, '\bbool\s+Jump\s*\(\s*int\s+index\s*\)\s*' + $block)
        if ($jump.Value -notmatch 'screens\.Length\s*<\s*2[^;]*\|\|\s*IsRemote\(\)\s*\)\s*return false;' -or
            [regex]::Matches($jump.Value, '\bSetCursorPos\s*\(').Count -ne 1 -or
            $jump.Value -notmatch 'return false;[^{}]*return\s+SetCursorPos\s*\(') {
            return 'missing multi-display or local-session guard'
        }
        $code = $code.Replace($jump.Value, '')
    }
    if ($code -match '\bSetCursorPos\s*\(') { return 'cursor move outside Jump' }
    if ($code -match '\bDesktopSignals\s*\.\s*Jump\s*\(') {
        $wnd = [regex]::Match($code, '\bvoid\s+WndProc\s*\([^)]*\)\s*' + $block)
        $hot = [regex]::Match($wnd.Value, '\bif\s*\(\s*\w+\.Msg\s*==\s*(?:WM_HOTKEY|0x0?312|786)\b[^{};]*\)\s*' + $block)
        if ($hot.Success -and $hot.Value -notmatch '^[^{]*\|\|') {
            $code = $code.Replace($wnd.Value, $wnd.Value.Remove($hot.Index, $hot.Length))
        }
    }
    if ($code -match '\bDesktopSignals\s*\.\s*Jump\s*\(') { return 'Jump outside WM_HOTKEY' }
}

# Keep the test sensitive to regressions even when no prohibited APIs are present.
foreach ($sample in @('LockWorkStation();','Application.SetSuspendState(state,false,false);',
    'SendKeys.SendWait(input);','Process.Start(cmd);','SetIfEntry(row);',
    'SetCursorPos(1,2);','DesktopSignals.Jump(1);',
    'void WndProc(ref Message m){if(m.Msg==WM_HOTKEY){} DesktopSignals.Jump(0);}',
    'void WndProc(ref Message m){if(m.Msg==WM_HOTKEY || away){DesktopSignals.Jump(0);}}')) {
    if (-not (Test-DeskSource 'Host.cs' $sample)) { throw "Safety test missed literal sample $sample" }
}
$hotkeySample = 'void WndProc(ref Message m){ if (m.Msg == WM_HOTKEY && enabled) { DesktopSignals.Jump(0); } }'
if (Test-DeskSource 'Host.cs' $hotkeySample) { throw 'Rejected an explicit hotkey' }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -File -Filter '*.cs')
if (-not ($sources.Name -contains 'DesktopSignals.cs')) { throw 'Missing desktop guard source' }
foreach ($file in $sources) {
    $failure = Test-DeskSource $file.Name ([IO.File]::ReadAllText($file.FullName))
    if ($failure) { throw "$($file.Name) failed the remote-use safety check: $failure" }
}
Write-Output "PASS: reviewed $($sources.Count) WinForms sources for prohibited controls and unguarded cursor moves."
