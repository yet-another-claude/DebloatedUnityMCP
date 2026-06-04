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
using UnityEditor;
using UnityEngine;

namespace com.IvanMurzak.Unity.MCP.Editor.Utils
{
    /// <summary>
    /// Team-shared settings for the Unity-MCP update checker, persisted under
    /// <c>ProjectSettings/UnityMCP-UpdateSettings.asset</c>.
    /// </summary>
    /// <remarks>
    /// Uses Unity's <see cref="ScriptableSingleton{T}"/> + <see cref="FilePathAttribute"/> pattern
    /// for project-scoped editor settings. The asset file is plain YAML, diff-friendly, and
    /// lives in the folder teams commit to VCS — so flipping <see cref="DisableUpdateNotificationsForTeam"/>
    /// once and committing the resulting asset disables the update popup for every team member
    /// who pulls that commit.
    ///
    /// This complements (does not replace) the per-user "Do not show again" flag stored via
    /// <see cref="EditorPrefs"/>. Precedence is enforced in
    /// <see cref="UpdateChecker.ShouldCheckForUpdates"/>: the project flag short-circuits
    /// the check before the per-user flag is consulted.
    ///
    /// See <see href="https://github.com/IvanMurzak/Unity-MCP/issues/768"/>.
    /// </remarks>
    /// <remarks>
    /// <see cref="FilePathAttribute.Location.ProjectFolder"/> resolves the relative path against
    /// the Unity project root (the folder that contains <c>Assets/</c>, <c>Packages/</c>, and
    /// <c>ProjectSettings/</c>) — NOT against <c>Assets/</c>. That places the asset alongside
    /// other team-shared editor settings such as <c>ProjectSettings/EditorSettings.asset</c>.
    /// </remarks>
    [FilePath(UnityMcpUpdateProjectSettings.AssetFilePath, FilePathAttribute.Location.ProjectFolder)]
    internal sealed class UnityMcpUpdateProjectSettings : ScriptableSingleton<UnityMcpUpdateProjectSettings>
    {
        internal const string AssetFilePath = "ProjectSettings/UnityMCP-UpdateSettings.asset";

        /// <summary>
        /// Pre-rebrand ("AI Game Developer") asset path. Migrated to <see cref="AssetFilePath"/>
        /// by <see cref="MigrateLegacyAsset"/> on domain reload.
        /// </summary>
        internal const string LegacyAssetFilePath = "ProjectSettings/AI-Game-Developer-UpdateSettings.asset";

        [SerializeField] private bool disableUpdateNotificationsForTeam;

        /// <summary>
        /// One-time migration: renames the legacy (pre-"UnityMCP" rebrand) settings asset so an
        /// existing team-wide opt-out survives the file name change. Runs on every domain reload
        /// via <see cref="InitializeOnLoadMethodAttribute"/> — before the lazily-created singleton
        /// is first accessed by <see cref="UpdateChecker"/> — but only moves the file when the
        /// legacy asset exists and the new one does not. Resolves paths against the project root
        /// (via <see cref="Application.dataPath"/>) instead of the process working directory.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void MigrateLegacyAsset()
        {
            try
            {
                var projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath)!;
                var legacyPath = System.IO.Path.Combine(projectRoot, LegacyAssetFilePath);
                var currentPath = System.IO.Path.Combine(projectRoot, AssetFilePath);
                if (System.IO.File.Exists(legacyPath) && !System.IO.File.Exists(currentPath))
                    System.IO.File.Move(legacyPath, currentPath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[UnityMCP] Failed to migrate legacy update settings asset: {e.Message}");
            }
        }

        /// <summary>
        /// When <c>true</c>, the update popup is suppressed for every team member who has this
        /// asset in their checkout — regardless of any per-user <see cref="EditorPrefs"/> state.
        /// </summary>
        /// <remarks>
        /// Setter persists immediately via <see cref="ScriptableSingleton{T}.Save"/> with
        /// <c>saveAsText: true</c> so the resulting asset is YAML (diff-friendly).
        /// </remarks>
        public bool DisableUpdateNotificationsForTeam
        {
            get => disableUpdateNotificationsForTeam;
            set
            {
                if (disableUpdateNotificationsForTeam == value)
                    return;
                disableUpdateNotificationsForTeam = value;
                Save(true);
            }
        }
    }
}
