using KeyboardManager.Core.Engine;
using KeyboardManager.Core.Models;
using Xunit;

namespace KeyboardManager.Tests;

public sealed class RemapEngineTests
{
    private sealed class RecordingDispatcher : IKeyActionDispatcher
    {
        public List<string> Events { get; } = [];

        public void DispatchKeyDown(KeyCode key) => Events.Add($"Down:{key}");
        public void DispatchKeyUp(KeyCode key) => Events.Add($"Up:{key}");
        public void DispatchCommand(CommandAction command) => Events.Add($"Cmd:{command}");
    }

    private static RawKeyEvent Raw(KeyCode key, bool isDown, bool isOwnInjected = false)
    {
        var (vk, isExt) = KeyCatalog.ToWin32Key(key);
        return new RawKeyEvent(vk, 0, isExt, isDown, isOwnInjected);
    }

    [Fact]
    public void SimpleKeyRemap_SwallowsSourceAndInjectsTargetDownAndUp()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule
            {
                SourceKey = KeyCode.Tab,
                TargetType = RemapTargetType.Key,
                TargetKey = KeyCode.LShift
            }
        ]);

        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: false)));

        Assert.Equal(["Down:LShift", "Up:LShift"], dispatcher.Events);
    }

    [Fact]
    public void BidirectionalKeySwap_DoesNotLoopOnOwnInjectedEvents()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule { SourceKey = KeyCode.Tab, TargetType = RemapTargetType.Key, TargetKey = KeyCode.LShift },
            new RemapRule { SourceKey = KeyCode.LShift, TargetType = RemapTargetType.Key, TargetKey = KeyCode.Tab }
        ]);

        // Physical Tab -> injects LShift
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        // Injected LShift arrives back at WH_KEYBOARD_LL -> must NOT be swallowed or re-remapped!
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.LShift, isDown: true, isOwnInjected: true)));

        // Physical LShift -> injects Tab
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.LShift, isDown: true)));
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true, isOwnInjected: true)));

        Assert.Equal(["Down:LShift", "Down:Tab"], dispatcher.Events);
    }

    [Fact]
    public void DisableTarget_SwallowsKeyCompletelyWithoutDispatching()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule { SourceKey = KeyCode.CapsLock, TargetType = RemapTargetType.Disable }
        ]);

        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: true)));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: true))); // auto-repeat
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: false)));

        Assert.Empty(dispatcher.Events);
    }

    [Fact]
    public void VirtualFunctionKeyCommand_ActsAsHoldableF13Key()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule
            {
                SourceKey = KeyCode.CapsLock,
                TargetType = RemapTargetType.Command,
                Command = CommandAction.VirtualFunctionKey,
                TargetKey = KeyCode.F13
            }
        ]);

        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: true)));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: false)));

        Assert.Equal(["Down:F13", "Up:F13"], dispatcher.Events);
    }

    [Fact]
    public void OneShotCommand_IgnoresAutoRepeatWhileRepeatableCommandRepeats()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule { SourceKey = KeyCode.CapsLock, TargetType = RemapTargetType.Command, Command = CommandAction.SwitchLanguage },
            new RemapRule { SourceKey = KeyCode.F9, TargetType = RemapTargetType.Command, Command = CommandAction.VolumeUp }
        ]);

        // Hold CapsLock (initial + 2 auto-repeats + release) -> executes once
        engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: true));
        engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: true));
        engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: true));
        engine.ProcessHookEvent(Raw(KeyCode.CapsLock, isDown: false));

        // Hold F9 (initial + 2 auto-repeats + release) -> executes 3 times
        engine.ProcessHookEvent(Raw(KeyCode.F9, isDown: true));
        engine.ProcessHookEvent(Raw(KeyCode.F9, isDown: true));
        engine.ProcessHookEvent(Raw(KeyCode.F9, isDown: true));
        engine.ProcessHookEvent(Raw(KeyCode.F9, isDown: false));

        Assert.Equal(
            ["Cmd:SwitchLanguage", "Cmd:VolumeUp", "Cmd:VolumeUp", "Cmd:VolumeUp"],
            dispatcher.Events);
    }

    [Fact]
    public void GlobalDisable_ReleasesHeldRemappedKeysAndPausesWithoutDeletingRules()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule { SourceKey = KeyCode.Tab, TargetType = RemapTargetType.Key, TargetKey = KeyCode.LShift }
        ]);

        // Press Tab -> LShift down
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        Assert.Equal(["Down:LShift"], dispatcher.Events);

        // Toggle global disable while Tab is held -> LShift MUST be released immediately
        engine.SetGlobalDisable(true);
        Assert.Equal(["Down:LShift", "Up:LShift"], dispatcher.Events);

        // Release Tab -> passes through normally
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: false)));

        // New Tab press while globally disabled -> passes through
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: false)));

        // Re-enable -> original rules still intact and work immediately!
        engine.SetGlobalDisable(false);
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: false)));
        Assert.Equal(["Down:LShift", "Up:LShift", "Down:LShift", "Up:LShift"], dispatcher.Events);
    }

    [Fact]
    public void EmergencyHotkey_CtrlAltF12_WorksEvenWhenAllThreeKeysAreDisabled()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule { SourceKey = KeyCode.LCtrl, TargetType = RemapTargetType.Disable },
            new RemapRule { SourceKey = KeyCode.LAlt, TargetType = RemapTargetType.Disable },
            new RemapRule { SourceKey = KeyCode.F12, TargetType = RemapTargetType.Disable }
        ]);

        var toggleHistory = new List<bool>();
        engine.GlobalDisableChanged += state => toggleHistory.Add(state);

        // Press physical Ctrl + Alt + F12 (plus auto-repeat of F12)
        engine.ProcessHookEvent(Raw(KeyCode.LCtrl, isDown: true));
        engine.ProcessHookEvent(Raw(KeyCode.LAlt, isDown: true));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.F12, isDown: true)));
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.F12, isDown: true))); // auto-repeat does not re-toggle
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.F12, isDown: false)));

        Assert.True(engine.IsGloballyDisabled);
        Assert.Equal([true], toggleHistory);

        // Pressing F12 again while still holding Ctrl+Alt toggles back to active
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.F12, isDown: true)));
        Assert.False(engine.IsGloballyDisabled);
        Assert.Equal([true, false], toggleHistory);
    }

    [Fact]
    public void CaptureMode_SwallowsAllKeysAndReportsLastPressedKey()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule { SourceKey = KeyCode.Tab, TargetType = RemapTargetType.Key, TargetKey = KeyCode.A }
        ]);

        var captured = new List<KeyCode>();
        engine.KeyCaptured += k => captured.Add(k);
        engine.SetCaptureMode(true);

        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: false)));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.LWin, isDown: true)));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.LWin, isDown: false)));
        // PrintScreen KeyUp fallback capture
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.PrintScreen, isDown: false)));

        Assert.Empty(dispatcher.Events);
        Assert.Equal([KeyCode.Tab, KeyCode.LWin, KeyCode.PrintScreen], captured);
    }

    [Fact]
    public void KeyCatalog_DisambiguatesExtendedAndNumLockOffKeys()
    {
        Assert.Equal(KeyCode.Enter, KeyCatalog.FromHookEvent(0x0D, 0x1C, isExtended: false));
        Assert.Equal(KeyCode.NumpadEnter, KeyCatalog.FromHookEvent(0x0D, 0x1C, isExtended: true));

        Assert.Equal(KeyCode.Home, KeyCatalog.FromHookEvent(0x24, 0x47, isExtended: true));
        Assert.Equal(KeyCode.NumPad7, KeyCatalog.FromHookEvent(0x24, 0x47, isExtended: false));

        Assert.Equal(KeyCode.Delete, KeyCatalog.FromHookEvent(0x2E, 0x53, isExtended: true));
        Assert.Equal(KeyCode.Decimal, KeyCatalog.FromHookEvent(0x2E, 0x53, isExtended: false));

        var (vk, isExt) = KeyCatalog.ToWin32Key(KeyCode.NumpadEnter);
        Assert.Equal((ushort)0x0D, vk);
        Assert.True(isExt);
    }

    [Fact]
    public void TemporaryPause_PausesRemapsAndReleasesHeldKeysWithoutChangingGlobalDisable()
    {
        var dispatcher = new RecordingDispatcher();
        var engine = new RemapEngine(dispatcher);
        engine.SetRules([
            new RemapRule { SourceKey = KeyCode.Tab, TargetType = RemapTargetType.Key, TargetKey = KeyCode.LShift }
        ]);

        // Hold Tab -> injects LShift
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        Assert.Equal(["Down:LShift"], dispatcher.Events);

        // SettingsUI enables temporary pause (Tester tab active) -> LShift released, GlobalDisable stays false
        engine.SetTemporaryPause(true);
        Assert.False(engine.IsGloballyDisabled);
        Assert.True(engine.IsTemporarilyPaused);
        Assert.Equal(["Down:LShift", "Up:LShift"], dispatcher.Events);

        // Physical keys pass through untouched while temporarily paused
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: false)));
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        Assert.False(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: false)));

        // SettingsUI closes or leaves Tester tab -> remapping resumes immediately
        engine.SetTemporaryPause(false);
        Assert.False(engine.IsTemporarilyPaused);
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: true)));
        Assert.True(engine.ProcessHookEvent(Raw(KeyCode.Tab, isDown: false)));
        Assert.Equal(["Down:LShift", "Up:LShift", "Down:LShift", "Up:LShift"], dispatcher.Events);
    }
}
