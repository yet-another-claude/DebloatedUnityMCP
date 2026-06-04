/*
┌──────────────────────────────────────────────────────────────────┐
│  Author: Ivan Murzak (https://github.com/IvanMurzak)             │
│  Repository: GitHub (https://github.com/IvanMurzak/Unity-MCP)    │
│  Copyright (c) 2025 Ivan Murzak                                  │
│  Licensed under the Apache License, Version 2.0.                 │
│  See the LICENSE file in the project root for more information.  │
└──────────────────────────────────────────────────────────────────┘
*/

#nullable enable
using UnityEngine;

namespace com.IvanMurzak.Unity.MCP.Editor.Utils
{
    // Minimal in-repo replacements for the `Extensions.Unity.PlayerPrefsEx` package,
    // which was removed as a dependency so the plugin installs with zero scoped-registry
    // requirements. The key encoding ("{TypeName}:{key}") and value encoding (bool as
    // int 0/1) intentionally match the original library, so values saved by earlier
    // plugin versions are still found after the migration.

    /// <summary>A named <see cref="PlayerPrefs"/>-backed bool with a default value.</summary>
    public struct PlayerPrefsBool
    {
        public string Key { get; }
        public string InternalKey { get; }
        public bool DefaultValue { get; }

        public bool Value
        {
            get => PlayerPrefs.GetInt(InternalKey, DefaultValue ? 1 : 0) == 1;
            set => PlayerPrefs.SetInt(InternalKey, value ? 1 : 0);
        }

        public PlayerPrefsBool(string key, bool defaultValue = false)
        {
            Key = key;
            InternalKey = $"Boolean:{key}";
            DefaultValue = defaultValue;
        }
    }

    /// <summary>A named <see cref="PlayerPrefs"/>-backed string with a default value.</summary>
    public struct PlayerPrefsString
    {
        public string Key { get; }
        public string InternalKey { get; }
        public string DefaultValue { get; }

        public string Value
        {
            get => PlayerPrefs.GetString(InternalKey, DefaultValue);
            set => PlayerPrefs.SetString(InternalKey, value);
        }

        public PlayerPrefsString(string key, string defaultValue = "")
        {
            Key = key;
            InternalKey = $"String:{key}";
            DefaultValue = defaultValue;
        }
    }

    /// <summary>A named <see cref="PlayerPrefs"/>-backed int with a default value.</summary>
    public struct PlayerPrefsInt
    {
        public string Key { get; }
        public string InternalKey { get; }
        public int DefaultValue { get; }

        public int Value
        {
            get => PlayerPrefs.GetInt(InternalKey, DefaultValue);
            set => PlayerPrefs.SetInt(InternalKey, value);
        }

        public PlayerPrefsInt(string key, int defaultValue = 0)
        {
            Key = key;
            InternalKey = $"Int32:{key}";
            DefaultValue = defaultValue;
        }
    }
}
