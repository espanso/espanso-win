<#
.SYNOPSIS
Checks search and forms with a real espanso: opens them over a text window,
sends keys, and checks the text that espanso inserts.

.DESCRIPTION
Run build-espanso.ps1 first. The test takes the focus and sends keys, so don't
use the computer while it runs. It stops at the first failure, because the next
keys could go to another app.

It has its own configuration, and doesn't touch other running espansos.

.PARAMETER Repeat
How many times to run all the tests. Focus problems don't happen every time.
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [ValidateSet('x64', 'ARM64')]
    [string]$Platform = ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64' ? 'ARM64' : 'x64'),
    [int]$Repeat = 1
)

$ErrorActionPreference = 'Stop'

$bin = Join-Path $PSScriptRoot "../src/Espanso.UI/bin/$Platform/$Configuration"
$exe = @(Get-ChildItem $bin -Recurse -Filter espanso.exe -ErrorAction Ignore)
if ($exe.Count -ne 1) { throw "expected one espanso.exe under $bin, found $($exe.Count): run build-espanso.ps1 first" }
$espanso = $exe[0].FullName
$ui = Join-Path $exe[0].DirectoryName 'espanso-ui.exe'
if (-not (Test-Path $ui)) { throw "the UI is not built: '$ui' doesn't exist" }

Add-Type -AssemblyName System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Windows.Forms.Primitives, System.Drawing.Primitives, System.ComponentModel.Primitives, System.Threading, System.Threading.Thread, System.Collections, System.Runtime.InteropServices, System.Diagnostics.Process, Microsoft.Win32.Primitives @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int Size, Flags;
        public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

    public static int ProcessOf(IntPtr window)
    {
        GetWindowThreadProcessId(window, out var id);
        return id;
    }

    public static bool IsInMenu(IntPtr window)
    {
        const int InMenuMode = 4;
        var info = new GuiThreadInfo { Size = Marshal.SizeOf<GuiThreadInfo>() };
        return GetGUIThreadInfo(GetWindowThreadProcessId(window, out _), ref info) && (info.Flags & InMenuMode) != 0;
    }

    public static void TapAlt()
    {
        keybd_event(0x12, 0, 0, UIntPtr.Zero);
        keybd_event(0x12, 0, 2, UIntPtr.Zero);
    }
}

/// The text window. It has its own thread, so that an open menu can't block the test.
public sealed class Target
{
    private readonly Form _form = new Form { Text = "espanso e2e target", Width = 500, Height = 200, TopMost = true };
    private readonly TextBox _box = new TextBox { Multiline = true, Dock = DockStyle.Fill };
    private readonly List<string> _events = new List<string>();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private volatile bool _closed;

    public Target()
    {
        var shown = new ManualResetEventSlim();
        _form.Controls.Add(_box);
        _form.Shown += (_, _) => { Handle = _form.Handle; shown.Set(); };
        var thread = new Thread(() => Application.Run(_form)) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        shown.Wait();
        new Thread(Watch) { IsBackground = true }.Start();
    }

    public IntPtr Handle { get; private set; }
    public string Text => (string)_form.Invoke(new Func<string>(() => _box.Text.Replace("\r\n", "\n")));

    public void Reset()
    {
        _form.Invoke(new Action(() => { _box.Text = ""; _box.Focus(); }));
        lock (_events) { _events.Clear(); _clock.Restart(); }
    }

    public void Close()
    {
        _closed = true;
        _form.Invoke(new Action(_form.Close));
    }

    /// Who had the focus, and when, since the last reset.
    public string Timeline() { lock (_events) { return string.Join("; ", _events); } }

    private void Watch()
    {
        var foreground = IntPtr.Zero;
        var menu = false;
        while (!_closed)
        {
            var newForeground = Native.GetForegroundWindow();
            var newMenu = Native.IsInMenu(Handle);
            if (newForeground != foreground) { Add("focus: " + Describe(newForeground)); }
            if (newMenu != menu) { Add("target menu: " + (newMenu ? "open" : "closed")); }
            foreground = newForeground;
            menu = newMenu;
            Thread.Sleep(2);
        }
    }

    private void Add(string text) { lock (_events) { _events.Add(_clock.ElapsedMilliseconds + "ms " + text); } }

    private string Describe(IntPtr window)
    {
        if (window == IntPtr.Zero) { return "none"; }
        if (window == Handle) { return "target"; }
        var id = Native.ProcessOf(window);
        try { using (var process = Process.GetProcessById(id)) { return process.ProcessName + " " + id; } }
        catch (ArgumentException) { return "exited process " + id; }
    }
}
'@

function Wait-Until([scriptblock]$Condition, [int]$Milliseconds = 8000) {
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    do {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 10
    } while ($clock.ElapsedMilliseconds -lt $Milliseconds)
    $false
}

function Get-OwnProcess([string]$Path) {
    Get-Process ([System.IO.Path]::GetFileNameWithoutExtension($Path)) -ErrorAction Ignore | Where-Object Path -eq $Path
}

function Test-TargetFocus { [Native]::GetForegroundWindow() -eq $target.Handle }

function Set-TargetFocus {
    foreach ($attempt in 1..5) {
        # Never press Alt when the window already has the focus: it would open its menu.
        if (Test-TargetFocus) { return }
        [Native]::TapAlt()
        $null = [Native]::SetForegroundWindow($target.Handle)
        if (Wait-Until { Test-TargetFocus } 500) { return }
    }
    throw 'could not give the focus to the target window'
}

# Waits for a new UI window to be ready for typing, and returns its process ID.
function Wait-Ui([string]$Name, [int]$Previous = 0) {
    $ready = Wait-Until {
        $script:uiId = [Native]::ProcessOf([Native]::GetForegroundWindow())
        if ($uiId -eq $Previous -or (Get-OwnProcess $ui).Id -notcontains $uiId) { return $false }
        try {
            $focused = [System.Windows.Automation.AutomationElement]::FocusedElement.Current
            $focused.ProcessId -eq $uiId -and $focused.ControlType -eq [System.Windows.Automation.ControlType]::Edit
        }
        catch { $false } # The element can disappear while it is read.
    }
    if (-not $ready) { throw "the $Name window didn't get the focus" }
    $uiId
}

function Send-Keys([int]$ProcessId, [string[]]$Keys) {
    foreach ($key in $Keys) {
        if ([Native]::ProcessOf([Native]::GetForegroundWindow()) -ne $ProcessId) { throw "the UI lost the focus before '$key'" }
        [System.Windows.Forms.SendKeys]::SendWait($key)
        Start-Sleep -Milliseconds 150 # Nothing outside the UI tells when it has handled the key.
    }
}

function Test-Case([string]$Name, [string]$Query, [string[]]$FormKeys, [string]$Expected, [switch]$CancelSearch) {
    try {
        $target.Reset()
        Set-TargetFocus
        Start-Process $espanso 'cmd', 'search' -WindowStyle Hidden
        $id = Wait-Ui 'search'
        Send-Keys $id $Query, ($CancelSearch ? '{ESC}' : '{ENTER}')
        if ($FormKeys) { Send-Keys (Wait-Ui 'form' $id) $FormKeys }

        if (-not (Wait-Until { -not (Get-OwnProcess $ui) })) { throw 'the UI is still open' }
        if ($Expected) { $null = Wait-Until { $target.Text -ceq $Expected } }
        else { Start-Sleep -Milliseconds 500 } # Nothing should be inserted.
        if ($target.Text -cne $Expected) { throw "expected '$Expected', found '$($target.Text)'" }
        if (-not (Wait-Until { Test-TargetFocus } 1000)) { throw "the target window didn't get the focus back" }
        if ([Native]::IsInMenu($target.Handle)) { throw 'the menu of the target window was left open' }
    }
    catch {
        throw "${Name}: $($_.Exception.Message)`n  $($target.Timeline())"
    }
    "ok: $Name"
}

if (Get-OwnProcess $espanso) { throw "espanso is already running from '$espanso': stop it first" }

$work = Join-Path ([System.IO.Path]::GetTempPath()) "espanso-e2e-$PID"
$config = Join-Path $work 'config'
$runtime = Join-Path $work 'runtime'
$null = New-Item -ItemType Directory "$config/config", "$config/match", "$runtime/kvs"
'true' | Set-Content "$runtime/kvs/has_displayed_welcome"
"search_shortcut: off`nshow_notifications: false" | Set-Content "$config/config/default.yml"
@'
matches:
  - trigger: ':e2eplain'
    label: 'plainmatch'
    replace: 'works'
  - trigger: ':e2esimple'
    label: 'simpleform'
    form: 'Hi [[name]], welcome'
  - trigger: ':e2efull'
    label: 'fullform'
    form: |-
      Name: [[name]]
      Topic: [[topic]]
      Notes: [[notes]]
      Tags: [[tags]]
    form_fields:
      topic:
        type: choice
        values: [Billing, Support, Sales]
        default: Billing
      notes:
        multiline: true
      tags:
        type: list
        values: [red, green, blue]
'@ | Set-Content "$config/match/base.yml"

$oldConfig, $oldRuntime = $env:ESPANSO_CONFIG_DIR, $env:ESPANSO_RUNTIME_DIR
$target = $null
try {
    $env:ESPANSO_CONFIG_DIR, $env:ESPANSO_RUNTIME_DIR = $config, $runtime
    Start-Process $espanso daemon -WindowStyle Hidden
    $log = Join-Path $runtime 'espanso.log'
    if (-not (Wait-Until { (Test-Path $log) -and (Select-String 'using Win32Clipboard' $log -Quiet) } 20000)) {
        throw "espanso didn't start:`n$(Get-Content $log -Raw -ErrorAction Ignore)"
    }

    $target = [Target]::new()
    # A new window is slow to handle its first key, and then Windows Forms mixes up the letters
    # that espanso sends right after it.
    Set-TargetFocus
    [System.Windows.Forms.SendKeys]::SendWait('x')
    if (-not (Wait-Until { $target.Text -eq 'x' })) { throw "the target window doesn't receive keys: $($target.Timeline())" }

    foreach ($run in 1..$Repeat) {
        if ($Repeat -gt 1) { "run $run of $Repeat" }
        Test-Case 'search inserts the match' 'plainmatch' -Expected 'works'
        Test-Case 'Esc in search inserts nothing' 'plainmatch' -CancelSearch
        Test-Case 'form with one field' 'simpleform' 'Ada', '{ENTER}' 'Hi Ada, welcome'
        Test-Case 'form with every type of field' 'fullform' `
            'Ada', '{TAB}', '{DOWN}', '{TAB}', 'one', '{ENTER}', 'two', '{TAB}', ' ', '^{ENTER}' `
            "Name: Ada`nTopic: Support`nNotes: one`ntwo`nTags: red"
        Test-Case 'Esc in a form inserts nothing' 'simpleform' 'Ada', '{ESC}'
    }
}
finally {
    $env:ESPANSO_CONFIG_DIR, $env:ESPANSO_RUNTIME_DIR = $oldConfig, $oldRuntime
    # Not 'espanso stop': when it times out, it kills every espanso, also the personal one.
    # The daemon restarts the worker, so stop them together.
    $left = @(Get-OwnProcess $espanso) + @(Get-OwnProcess $ui)
    $left | Where-Object { $_ } | Stop-Process -Force -ErrorAction Ignore
    $left | Where-Object { $_ } | Wait-Process -Timeout 10 -ErrorAction Ignore
    if ($target) { $target.Close() }
    Remove-Item $work -Recurse -Force -ErrorAction Ignore
}
