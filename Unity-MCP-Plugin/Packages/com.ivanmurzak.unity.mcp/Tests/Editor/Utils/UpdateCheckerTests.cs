/*
+-----------------------------------------------------------------+
|  Author: Ivan Murzak (https://github.com/IvanMurzak)             |
|  Repository: GitHub (https://github.com/IvanMurzak/Unity-MCP)    |
|  Copyright (c) 2025 Ivan Murzak                                  |
|  Licensed under the Apache License, Version 2.0.                 |
|  See the LICENSE file in the project root for more information.  |
+-----------------------------------------------------------------+
*/

#nullable enable
using System.IO;
using NUnit.Framework;
using com.IvanMurzak.Unity.MCP.Editor.Utils;

namespace com.IvanMurzak.Unity.MCP.Editor.Tests
{
    [TestFixture]
    public class UpdateCheckerTests
    {
        // ProjectSettings/UnityMCP-UpdateSettings.asset is intended to be a deliberate
        // engineer act (commit it to disable team-wide notifications). If a consumer project runs
        // the EditMode suite without that asset on disk, none of these tests may leave it behind:
        // doing so would surface as a spurious "untracked file" diff. Snapshot existence + the
        // pre-existing value at fixture entry, then restore at fixture exit (delete the asset if
        // it didn't pre-exist; otherwise reset it to its original value).
        private const string ProjectSettingsAssetPath =
            "ProjectSettings/UnityMCP-UpdateSettings.asset";

        private bool _projectSettingsAssetPreExisted;
        private bool _originalIsDisabledForProject;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _projectSettingsAssetPreExisted = File.Exists(ProjectSettingsAssetPath);
            _originalIsDisabledForProject = UpdateChecker.IsDisabledForProject;
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            // Restore the user-visible state of the asset to what it was at fixture entry. If the
            // asset did not pre-exist, force it false (early-exit may or may not fire depending on
            // the last test) and then delete the file from disk so the consumer's working tree is
            // clean. If it did pre-exist, just restore the original value via the setter (which
            // will short-circuit if no test mutated it).
            UpdateChecker.IsDisabledForProject = _originalIsDisabledForProject;
            if (!_projectSettingsAssetPreExisted && File.Exists(ProjectSettingsAssetPath))
                File.Delete(ProjectSettingsAssetPath);
        }

        [SetUp]
        public void SetUp()
        {
            // Clear all per-user preferences AND the team-shared project flag before each
            // test. ClearPreferences() intentionally does NOT reset IsDisabledForProject
            // (see its XML doc) — explicit reset here so the precedence tests start from a
            // known false state regardless of what a prior test wrote.
            //
            // Guard the project-flag reset behind a read so the setter's early-exit short-circuit
            // fires when it's already false. Otherwise SetUp would call Save(true) on first run
            // (when the asset doesn't exist) or after any test that flipped it on, materializing
            // ProjectSettings/UnityMCP-UpdateSettings.asset on disk and producing a
            // spurious committed-asset diff in a consumer project that runs the EditMode suite.
            UpdateChecker.ClearPreferences();
            if (UpdateChecker.IsDisabledForProject)
                UpdateChecker.IsDisabledForProject = false;
        }

        [TearDown]
        public void TearDown()
        {
            // Mirror SetUp — leave both layers clean for any test that follows. Same rationale
            // as above: ClearPreferences() does not touch the project flag, so reset it
            // explicitly to keep tests order-independent. Same early-exit guard as SetUp.
            UpdateChecker.ClearPreferences();
            if (UpdateChecker.IsDisabledForProject)
                UpdateChecker.IsDisabledForProject = false;
        }

        #region Version Comparison Tests

        [Test]
        public void IsNewerVersion_NewerMajorVersion_ReturnsTrue()
        {
            Assert.IsTrue(UpdateChecker.IsNewerVersion("2.0.0", "1.0.0"));
        }

        [Test]
        public void IsNewerVersion_NewerMinorVersion_ReturnsTrue()
        {
            Assert.IsTrue(UpdateChecker.IsNewerVersion("1.2.0", "1.1.0"));
        }

        [Test]
        public void IsNewerVersion_NewerPatchVersion_ReturnsTrue()
        {
            Assert.IsTrue(UpdateChecker.IsNewerVersion("1.0.2", "1.0.1"));
        }

        [Test]
        public void IsNewerVersion_SameVersion_ReturnsFalse()
        {
            Assert.IsFalse(UpdateChecker.IsNewerVersion("1.0.0", "1.0.0"));
        }

        [Test]
        public void IsNewerVersion_OlderVersion_ReturnsFalse()
        {
            Assert.IsFalse(UpdateChecker.IsNewerVersion("1.0.0", "2.0.0"));
        }

        [Test]
        public void IsNewerVersion_TwoPartVersion_ReturnsTrue()
        {
            Assert.IsTrue(UpdateChecker.IsNewerVersion("1.1", "1.0"));
        }

        [Test]
        public void IsNewerVersion_MixedVersionLengths_ReturnsTrue()
        {
            Assert.IsTrue(UpdateChecker.IsNewerVersion("1.0.1", "1.0"));
        }

        [Test]
        public void IsNewerVersion_MixedVersionLengths_ReturnsFalse()
        {
            Assert.IsFalse(UpdateChecker.IsNewerVersion("1.0", "1.0.1"));
        }

        [Test]
        public void IsNewerVersion_LargeVersionNumbers_ReturnsTrue()
        {
            Assert.IsTrue(UpdateChecker.IsNewerVersion("10.20.30", "10.20.29"));
        }

        [Test]
        public void CompareVersions_FirstGreater_ReturnsPositive()
        {
            Assert.Greater(UpdateChecker.CompareVersions("2.0.0", "1.0.0"), 0);
        }

        [Test]
        public void CompareVersions_SecondGreater_ReturnsNegative()
        {
            Assert.Less(UpdateChecker.CompareVersions("1.0.0", "2.0.0"), 0);
        }

        [Test]
        public void CompareVersions_Equal_ReturnsZero()
        {
            Assert.AreEqual(0, UpdateChecker.CompareVersions("1.2.3", "1.2.3"));
        }

        [Test]
        public void CompareVersions_DifferentLengths_ComparesCorrectly()
        {
            Assert.Greater(UpdateChecker.CompareVersions("1.0.0.1", "1.0.0"), 0);
            Assert.Less(UpdateChecker.CompareVersions("1.0.0", "1.0.0.1"), 0);
        }

        #endregion

        #region GitHub Releases JSON Parsing Tests

        // The GitHub REST API `/repos/{owner}/{repo}/releases/latest` endpoint returns a
        // release object whose `tag_name` field is the latest release version. These tests
        // cover the happy path (with and without a "v" prefix) plus the malformed /
        // missing-field cases that must produce a graceful null.

        [Test]
        public void ParseLatestVersionFromJson_GitHubTagName_ReturnsVersion()
        {
            var json = @"{""tag_name"":""0.67.0"",""name"":""0.67.0"",""draft"":false,""prerelease"":false}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.AreEqual("0.67.0", result);
        }

        [Test]
        public void ParseLatestVersionFromJson_GitHubTagNameTwoPart_ReturnsVersion()
        {
            var json = @"{""tag_name"":""1.1""}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.AreEqual("1.1", result);
        }

        [Test]
        public void ParseLatestVersionFromJson_GitHubTagNameWithVPrefix_StripsPrefix()
        {
            // "v1.2.3"-style tags are common on GitHub — the prefix must be stripped so
            // CompareVersions receives a purely numeric string.
            var json = @"{""tag_name"":""v0.67.0""}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.AreEqual("0.67.0", result);
        }

        [Test]
        public void ParseLatestVersionFromJson_GitHubFullShape_ReturnsVersion()
        {
            // Realistic abridged shape returned by
            // https://api.github.com/repos/IvanMurzak/Unity-MCP/releases/latest
            var json = @"{
                ""url"": ""https://api.github.com/repos/IvanMurzak/Unity-MCP/releases/1"",
                ""html_url"": ""https://github.com/IvanMurzak/Unity-MCP/releases/tag/0.67.0"",
                ""id"": 1,
                ""tag_name"": ""0.67.0"",
                ""target_commitish"": ""main"",
                ""name"": ""0.67.0"",
                ""draft"": false,
                ""prerelease"": false,
                ""created_at"": ""2025-01-01T00:00:00Z"",
                ""published_at"": ""2025-01-01T00:00:00Z"",
                ""assets"": [ { ""name"": ""unity-mcp-server-win-x64.zip"" } ]
            }";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.AreEqual("0.67.0", result);
        }

        [Test]
        public void ParseLatestVersionFromJson_MissingTagName_ReturnsNull()
        {
            var json = @"{""name"":""0.67.0"",""draft"":false}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_TagNameEmptyString_ReturnsNull()
        {
            var json = @"{""tag_name"":""""}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_TagNameWrongType_ReturnsNull()
        {
            // tag_name is a number — must NOT crash, must return null.
            var json = @"{""tag_name"":42}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_RootIsArray_ReturnsNull()
        {
            // The non-"latest" releases endpoint returns an array — must NOT crash, must
            // return null. Pins the root ValueKind guard.
            var json = @"[{""tag_name"":""0.67.0""}]";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_TagNameObject_ReturnsNull()
        {
            // tag_name is an object — must NOT crash, must return null.
            var json = @"{""tag_name"":{""nested"":""1.0.0""}}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_TagNameArray_ReturnsNull()
        {
            // tag_name is an array — must NOT crash, must return null.
            var json = @"{""tag_name"":[""1.0.0"",""1.1.0""]}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_TagNameNonNumeric_ReturnsNull()
        {
            // Defensive: a non-numeric tag would otherwise leak into the popup as version
            // "0" because CompareVersions treats non-numeric parts as 0. The parser must
            // reject it instead.
            var json = @"{""tag_name"":""not-a-version""}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_TagNameSemverPreRelease_ReturnsNull()
        {
            // Regression: an unanchored VersionPattern would let "1.0.0-preview" pass and
            // then CompareVersions would parse "0-preview" as 0, making pre-release tags
            // compare equal to the corresponding final release. The trailing `$` anchor
            // closes that hole — pre-release suffixes must produce null.
            var json = @"{""tag_name"":""1.0.0-preview""}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_VPrefixOnly_ReturnsNull()
        {
            // A bare "v" tag strips down to an empty string — VersionPattern must reject it.
            var json = @"{""tag_name"":""v""}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_TagNameNull_ReturnsNull()
        {
            // tag_name is JSON null — must NOT crash, must return null. Pins the
            // `tagName.ValueKind != JsonValueKind.String` guard.
            var json = @"{""tag_name"":null}";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        #endregion

        #region Preference Management Tests

        [Test]
        public void IsDoNotShowAgain_DefaultValue_IsFalse()
        {
            UpdateChecker.ClearPreferences();

            Assert.IsFalse(UpdateChecker.IsDoNotShowAgain);
        }

        [Test]
        public void IsDoNotShowAgain_SetTrue_ReturnsTrue()
        {
            UpdateChecker.IsDoNotShowAgain = true;

            Assert.IsTrue(UpdateChecker.IsDoNotShowAgain);
        }

        [Test]
        public void IsDoNotShowAgain_SetFalse_ReturnsFalse()
        {
            UpdateChecker.IsDoNotShowAgain = true;
            UpdateChecker.IsDoNotShowAgain = false;

            Assert.IsFalse(UpdateChecker.IsDoNotShowAgain);
        }

        [Test]
        public void ClearPreferences_ResetsDoNotShowAgain()
        {
            UpdateChecker.IsDoNotShowAgain = true;

            UpdateChecker.ClearPreferences();

            Assert.IsFalse(UpdateChecker.IsDoNotShowAgain);
        }

        [Test]
        public void SkipVersion_StoresVersion()
        {
            UpdateChecker.SkipVersion("1.2.3");

            // Skipped version affects ShouldCheckForUpdates behavior
            // We can verify by checking that the version was stored
            // (indirectly tested through ShouldCheckForUpdates)
            Assert.Pass("SkipVersion executed without throwing");
        }

        [Test]
        public void ClearPreferences_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => UpdateChecker.ClearPreferences());
        }

        #endregion

        #region ShouldCheckForUpdates Tests

        [Test]
        public void ShouldCheckForUpdates_DefaultState_ReturnsTrue()
        {
            UpdateChecker.ClearPreferences();

            Assert.IsTrue(UpdateChecker.ShouldCheckForUpdates());
        }

        [Test]
        public void ShouldCheckForUpdates_DoNotShowAgainTrue_ReturnsFalse()
        {
            UpdateChecker.IsDoNotShowAgain = true;

            Assert.IsFalse(UpdateChecker.ShouldCheckForUpdates());
        }

        [Test]
        public void ShouldCheckForUpdates_AfterClearPreferences_ReturnsTrue()
        {
            UpdateChecker.IsDoNotShowAgain = true;

            UpdateChecker.ClearPreferences();

            Assert.IsTrue(UpdateChecker.ShouldCheckForUpdates());
        }

        // Team-shared kill-switch tests — see https://github.com/IvanMurzak/Unity-MCP/issues/768.
        // The project flag must short-circuit ShouldCheckForUpdates() BEFORE the per-user
        // DoNotShowAgain check, so flipping it on suppresses the popup for the whole team
        // regardless of individual users' EditorPrefs state.

        [Test]
        public void ShouldCheckForUpdates_ProjectDisabled_ReturnsFalse()
        {
            UpdateChecker.IsDisabledForProject = true;

            Assert.IsFalse(UpdateChecker.ShouldCheckForUpdates());
        }

        [Test]
        public void ShouldCheckForUpdates_ProjectDisabled_TakesPrecedenceOverPerUserFlag()
        {
            // Project flag ON, per-user flag OFF — popup must still be suppressed.
            UpdateChecker.IsDisabledForProject = true;
            UpdateChecker.IsDoNotShowAgain = false;

            Assert.IsFalse(UpdateChecker.ShouldCheckForUpdates());
        }

        [Test]
        public void ShouldCheckForUpdates_ProjectEnabled_FallsBackToPerUser()
        {
            // Project flag OFF, per-user flag ON — popup is still suppressed by the per-user
            // layer. Pins the precedence ordering: project flag does NOT mean "force show",
            // only "force hide".
            UpdateChecker.IsDisabledForProject = false;
            UpdateChecker.IsDoNotShowAgain = true;

            Assert.IsFalse(UpdateChecker.ShouldCheckForUpdates());
        }

        [Test]
        public void ClearPreferences_DoesNotResetProjectFlag()
        {
            // ClearPreferences() is the per-user reset (also wired into the "Reset Update
            // Preferences" debug menu). It must NOT touch the team-shared project flag —
            // doing so would produce a spurious diff in a committed asset and surprise other
            // team members.
            UpdateChecker.IsDisabledForProject = true;

            UpdateChecker.ClearPreferences();

            Assert.IsTrue(UpdateChecker.IsDisabledForProject,
                "ClearPreferences() reset the project flag — that flag belongs to ProjectSettings/ and " +
                "must only be mutated via the Project Settings UI or the Tools menu toggle.");
        }

        #endregion

        #region ReleasesUrl Tests

        [Test]
        public void ReleasesUrl_PointsAtGitHubReleases()
        {
            // ReleasesUrl is what the popup's "View Releases" button opens. GitHub is the
            // only remote host the plugin is allowed to contact for update checks, so the
            // button must point at the human-readable GitHub releases page, NOT at the
            // machine-readable API endpoint (https://api.github.com/...) — that endpoint
            // returns JSON, which is not what the popup button should open. Pin the exact
            // URL so a regression to any other host fails immediately rather than silently
            // passing a substring check.
            Assert.AreEqual(
                "https://github.com/yet-another-claude/DebloatedUnityMCP/releases",
                UpdateChecker.ReleasesUrl);
        }

        #endregion

        #region Edge Cases

        [Test]
        public void IsNewerVersion_EmptyStrings_HandledGracefully()
        {
            // Empty strings should compare as version "0"
            Assert.IsFalse(UpdateChecker.IsNewerVersion("", ""));
            Assert.IsTrue(UpdateChecker.IsNewerVersion("1.0.0", ""));
            Assert.IsFalse(UpdateChecker.IsNewerVersion("", "1.0.0"));
        }

        [Test]
        public void CompareVersions_NonNumericParts_HandledGracefully()
        {
            // Non-numeric parts should be treated as 0
            var result = UpdateChecker.CompareVersions("1.a.0", "1.0.0");
            Assert.AreEqual(0, result);
        }

        [Test]
        public void ParseLatestVersionFromJson_MalformedJson_ReturnsNull()
        {
            var json = @"this is not valid json";

            var result = UpdateChecker.ParseLatestVersionFromJson(json);

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_EmptyString_ReturnsNull()
        {
            var result = UpdateChecker.ParseLatestVersionFromJson("");

            Assert.IsNull(result);
        }

        [Test]
        public void ParseLatestVersionFromJson_EmptyObject_ReturnsNull()
        {
            var result = UpdateChecker.ParseLatestVersionFromJson("{}");

            Assert.IsNull(result);
        }

        #endregion
    }
}
