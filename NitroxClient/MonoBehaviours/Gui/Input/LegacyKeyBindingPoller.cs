#if BELOWZERO
using System;
using System.Collections.Generic;
using NitroxClient.MonoBehaviours.Gui.Input.KeyBindings;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Gui.Input;

/// <summary>
///     Below Zero still uses the legacy GameInput (no Unity Input System), so Nitrox key bindings can't be registered as game actions.
///     Polls the default key of each <see cref="KeyBinding" /> instead. The keys can't be rebound from the options menu yet.
/// </summary>
public sealed class LegacyKeyBindingPoller : MonoBehaviour
{
    private readonly List<(KeyCode Key, KeyBinding Binding)> bindings = [];

    private void Awake()
    {
        foreach (KeyBinding keyBinding in KeyBindingManager.KeyBindings)
        {
            if (TryGetKeyCode(keyBinding.DefaultKeyboardKey, out KeyCode keyCode))
            {
                bindings.Add((keyCode, keyBinding));
            }
            else
            {
                Log.Warn($"Unable to map Nitrox key binding '{keyBinding.ButtonLabel}' with key '{keyBinding.DefaultKeyboardKey}' to a Below Zero key");
            }
        }
    }

    private void Update()
    {
        if (!Multiplayer.Joined)
        {
            return;
        }
        foreach ((KeyCode key, KeyBinding binding) in bindings)
        {
            if (!UnityEngine.Input.GetKeyDown(key))
            {
                continue;
            }
            try
            {
                binding.Execute();
            }
            catch (Exception ex)
            {
                Log.Error(ex, $"Error while executing key binding '{binding.ButtonLabel}'");
            }
        }
    }

    /// <summary>
    ///     Maps an Input System control path (see <see cref="KeyBinding.DefaultKeyboardKey" />) to a legacy <see cref="KeyCode" />.
    /// </summary>
    internal static bool TryGetKeyCode(string inputSystemPath, out KeyCode keyCode)
    {
        keyCode = KeyCode.None;
        if (string.IsNullOrWhiteSpace(inputSystemPath))
        {
            return false;
        }

        switch (inputSystemPath)
        {
            case "<Mouse>/leftButton":
                keyCode = KeyCode.Mouse0;
                return true;
            case "<Mouse>/rightButton":
                keyCode = KeyCode.Mouse1;
                return true;
            case "<Mouse>/middleButton":
                keyCode = KeyCode.Mouse2;
                return true;
        }

        string keyName = inputSystemPath.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase) ? inputSystemPath.Substring("<Keyboard>/".Length) : inputSystemPath;
        if (keyName.StartsWith("<", StringComparison.Ordinal))
        {
            return false;
        }
        try
        {
            keyCode = (KeyCode)Enum.Parse(typeof(KeyCode), keyName, true);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
#endif
