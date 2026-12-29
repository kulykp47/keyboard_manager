using KeyboardManager.Core.Models;

namespace KeyboardManager.Core.Engine;

public readonly record struct RawKeyEvent(
    uint VkCode,
    uint ScanCode,
    bool IsExtended,
    bool IsKeyDown,
    bool IsOwnInjected);

public readonly record struct ObservedKeyEvent(
    KeyCode Key,
    uint VkCode,
    uint ScanCode,
    bool IsExtended,
    bool IsKeyDown,
    RemapRule? AppliedRule);

/// <summary>
/// Platform abstraction for dispatching remapped key events and built-in commands.
/// In production on Windows this executes asynchronously off the WH_KEYBOARD_LL thread via SendInput / Win32 APIs.
/// </summary>
public interface IKeyActionDispatcher
{
    void DispatchKeyDown(KeyCode key);
    void DispatchKeyUp(KeyCode key);
    void DispatchCommand(CommandAction command);
}

/// <summary>
/// Deterministic, thread-safe core decision engine for WH_KEYBOARD_LL events.
/// Handles swap-safe remapping, hold tracking, stuck-key release, capture mode, and the emergency Ctrl+Alt+F12 toggle.
/// </summary>
public sealed class RemapEngine
{
    private readonly IKeyActionDispatcher _dispatcher;
    private readonly object _syncRoot = new();

    private Dictionary<KeyCode, RemapRule> _activeRulesBySource = new();
    private readonly HashSet<KeyCode> _physicalHeldKeys = [];
    private readonly Dictionary<KeyCode, KeyCode> _activeRemappedKeyHolds = new();
    private readonly HashSet<KeyCode> _activeSwallowedHolds = [];

    private bool _isGloballyDisabled;
    private bool _isTemporarilyPaused;
    private bool _isCaptureMode;

    public RemapEngine(IKeyActionDispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public event Action<ObservedKeyEvent>? PhysicalKeyObserved;
    public event Action<KeyCode>? KeyCaptured;
    public event Action<bool>? GlobalDisableChanged;

    public bool IsGloballyDisabled
    {
        get
        {
            lock (_syncRoot)
            {
                return _isGloballyDisabled;
            }
        }
    }

    public bool IsTemporarilyPaused
    {
        get
        {
            lock (_syncRoot)
            {
                return _isTemporarilyPaused;
            }
        }
    }

    public int ActiveRuleCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _activeRulesBySource.Count;
            }
        }
    }

    public bool IsCaptureMode
    {
        get
        {
            lock (_syncRoot)
            {
                return _isCaptureMode;
            }
        }
    }

    public void SetRules(IEnumerable<RemapRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        List<KeyCode> keysToRelease;
        lock (_syncRoot)
        {
            keysToRelease = CollectAndClearRemappedHoldsLocked();

            var nextMap = new Dictionary<KeyCode, RemapRule>();
            foreach (var rule in rules)
            {
                if (rule is null || !rule.IsEnabled || !rule.IsConfigured)
                {
                    continue;
                }

                // First enabled valid rule wins for a given source key
                if (!nextMap.ContainsKey(rule.SourceKey))
                {
                    nextMap[rule.SourceKey] = rule.Clone();
                }
            }

            _activeRulesBySource = nextMap;
        }

        ReleaseKeys(keysToRelease);
    }

    public void SetGlobalDisable(bool disabled)
    {
        List<KeyCode>? keysToRelease = null;
        bool changed;

        lock (_syncRoot)
        {
            changed = _isGloballyDisabled != disabled;
            _isGloballyDisabled = disabled;

            if (disabled)
            {
                keysToRelease = CollectAndClearRemappedHoldsLocked();
                _activeSwallowedHolds.Clear();
            }
        }

        if (keysToRelease is { Count: > 0 })
        {
            ReleaseKeys(keysToRelease);
        }

        if (changed)
        {
            GlobalDisableChanged?.Invoke(disabled);
        }
    }

    /// <summary>
    /// Temporarily pauses remapping (e.g. while SettingsUI is on the Keyboard Tester tab)
    /// without altering the persisted <see cref="IsGloballyDisabled"/> preference.
    /// </summary>
    public void SetTemporaryPause(bool paused)
    {
        List<KeyCode>? keysToRelease = null;

        lock (_syncRoot)
        {
            if (_isTemporarilyPaused == paused)
            {
                return;
            }

            _isTemporarilyPaused = paused;
            if (paused)
            {
                keysToRelease = CollectAndClearRemappedHoldsLocked();
                _activeSwallowedHolds.Clear();
            }
        }

        if (keysToRelease is { Count: > 0 })
        {
            ReleaseKeys(keysToRelease);
        }
    }

    public void SetCaptureMode(bool enabled)
    {
        List<KeyCode>? keysToRelease = null;

        lock (_syncRoot)
        {
            if (_isCaptureMode == enabled)
            {
                return;
            }

            _isCaptureMode = enabled;
            if (enabled)
            {
                keysToRelease = CollectAndClearRemappedHoldsLocked();
                _activeSwallowedHolds.Clear();
            }
        }

        if (keysToRelease is { Count: > 0 })
        {
            ReleaseKeys(keysToRelease);
        }
    }

    /// <summary>
    /// Releases all currently pressed injected target keys (call on shutdown or hook reset).
    /// </summary>
    public void ReleaseAllHeldRemaps()
    {
        List<KeyCode> keysToRelease;
        lock (_syncRoot)
        {
            keysToRelease = CollectAndClearRemappedHoldsLocked();
            _activeSwallowedHolds.Clear();
            _physicalHeldKeys.Clear();
        }

        ReleaseKeys(keysToRelease);
    }

    /// <summary>
    /// Processes a single WH_KEYBOARD_LL hook event.
    /// Returns <c>true</c> if the original event should be swallowed (not forwarded to CallNextHookEx).
    /// </summary>
    public bool ProcessHookEvent(RawKeyEvent rawEvent)
    {
        // Never intercept our own SendInput injections -> prevents infinite loops when swapping keys (e.g. Tab <-> Shift).
        if (rawEvent.IsOwnInjected)
        {
            return false;
        }

        var key = KeyCatalog.FromHookEvent(rawEvent.VkCode, rawEvent.ScanCode, rawEvent.IsExtended);
        if (key == KeyCode.None)
        {
            return false;
        }

        bool swallow = false;
        bool fireCaptured = false;
        bool? newGlobalDisableState = null;
        KeyCode? dispatchKeyDown = null;
        KeyCode? dispatchKeyUp = null;
        CommandAction? dispatchCommand = null;
        List<KeyCode>? keysToReleaseOnEmergencyToggle = null;
        RemapRule? appliedRule = null;

        lock (_syncRoot)
        {
            bool wasAlreadyDown = _physicalHeldKeys.Contains(key);
            if (rawEvent.IsKeyDown)
            {
                _physicalHeldKeys.Add(key);
            }
            else
            {
                _physicalHeldKeys.Remove(key);
            }

            // 1) Capture mode (used by "Press the desired key" modal dialog)
            if (_isCaptureMode)
            {
                swallow = true;
                // Trigger on KeyDown, or on KeyUp for keys like PrintScreen that may only fire KeyUp in some setups
                if (rawEvent.IsKeyDown || key == KeyCode.PrintScreen)
                {
                    fireCaptured = true;
                }
            }
            else
            {
                // 2) Emergency Global Disable hotkey: Ctrl + Alt + F12
                // Evaluated against physical keys BEFORE remapping so users can always recover even if keys were disabled.
                bool ctrlHeld = _physicalHeldKeys.Contains(KeyCode.LCtrl) || _physicalHeldKeys.Contains(KeyCode.RCtrl);
                bool altHeld = _physicalHeldKeys.Contains(KeyCode.LAlt) || _physicalHeldKeys.Contains(KeyCode.RAlt);

                if (!_isTemporarilyPaused && rawEvent.IsKeyDown && !wasAlreadyDown && key == KeyCode.F12 && ctrlHeld && altHeld)
                {
                    _isGloballyDisabled = !_isGloballyDisabled;
                    newGlobalDisableState = _isGloballyDisabled;
                    keysToReleaseOnEmergencyToggle = CollectAndClearRemappedHoldsLocked();
                    _activeSwallowedHolds.Add(key);
                    swallow = true;
                }
                else if (!rawEvent.IsKeyDown)
                {
                    // On KeyUp, ALWAYS unwind any active remap/swallow started on KeyDown so no key ever gets stuck.
                    if (_activeRemappedKeyHolds.Remove(key, out var heldTarget))
                    {
                        dispatchKeyUp = heldTarget;
                        swallow = true;
                    }
                    else if (_activeSwallowedHolds.Remove(key))
                    {
                        swallow = true;
                    }
                }
                else if (!_isGloballyDisabled && !_isTemporarilyPaused && _activeRulesBySource.TryGetValue(key, out var rule))
                {
                    appliedRule = rule;

                    switch (rule.TargetType)
                    {
                        case RemapTargetType.Disable:
                            _activeSwallowedHolds.Add(key);
                            swallow = true;
                            break;

                        case RemapTargetType.Key:
                            _activeRemappedKeyHolds[key] = rule.TargetKey;
                            dispatchKeyDown = rule.TargetKey;
                            swallow = true;
                            break;

                        case RemapTargetType.Command when rule.Command == CommandAction.VirtualFunctionKey:
                            // F13..F24 act as genuine holdable virtual keys so games/apps can bind them
                            _activeRemappedKeyHolds[key] = rule.TargetKey;
                            dispatchKeyDown = rule.TargetKey;
                            swallow = true;
                            break;

                        case RemapTargetType.Command:
                            _activeSwallowedHolds.Add(key);
                            if (!wasAlreadyDown || CommandCatalog.AllowsAutoRepeat(rule.Command))
                            {
                                dispatchCommand = rule.Command;
                            }
                            swallow = true;
                            break;
                    }
                }
            }
        }

        // Dispatch side effects OUTSIDE the lock to avoid deadlocks or lock contention
        if (keysToReleaseOnEmergencyToggle is { Count: > 0 })
        {
            ReleaseKeys(keysToReleaseOnEmergencyToggle);
        }

        if (dispatchKeyDown.HasValue)
        {
            _dispatcher.DispatchKeyDown(dispatchKeyDown.Value);
        }

        if (dispatchKeyUp.HasValue)
        {
            _dispatcher.DispatchKeyUp(dispatchKeyUp.Value);
        }

        if (dispatchCommand.HasValue)
        {
            _dispatcher.DispatchCommand(dispatchCommand.Value);
        }

        if (newGlobalDisableState.HasValue)
        {
            GlobalDisableChanged?.Invoke(newGlobalDisableState.Value);
        }

        if (fireCaptured)
        {
            KeyCaptured?.Invoke(key);
        }

        PhysicalKeyObserved?.Invoke(new ObservedKeyEvent(
            key,
            rawEvent.VkCode,
            rawEvent.ScanCode,
            rawEvent.IsExtended,
            rawEvent.IsKeyDown,
            appliedRule));

        return swallow;
    }

    private List<KeyCode> CollectAndClearRemappedHoldsLocked()
    {
        if (_activeRemappedKeyHolds.Count == 0)
        {
            return [];
        }

        var targets = new List<KeyCode>(_activeRemappedKeyHolds.Values);
        _activeRemappedKeyHolds.Clear();
        return targets;
    }

    private void ReleaseKeys(List<KeyCode> keys)
    {
        foreach (var target in keys)
        {
            _dispatcher.DispatchKeyUp(target);
        }
    }
}
