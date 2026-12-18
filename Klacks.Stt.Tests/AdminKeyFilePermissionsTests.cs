// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Klacks.Stt.Tests;

[TestFixture]
public class AdminKeyFilePermissionsTests
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    [TestCase(OwnerReadWrite)]
    [TestCase(UnixFileMode.UserRead)]
    [TestCase(OwnerReadWrite | UnixFileMode.UserExecute)]
    public void An_owner_only_mode_is_private(UnixFileMode mode)
    {
        AdminKeyFilePermissions.IsPrivate(mode).ShouldBeTrue();
    }

    [TestCase(OwnerReadWrite | UnixFileMode.GroupRead)]
    [TestCase(OwnerReadWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead)]
    [TestCase(OwnerReadWrite | UnixFileMode.OtherRead)]
    [TestCase(OwnerReadWrite | UnixFileMode.GroupWrite)]
    [TestCase(OwnerReadWrite | UnixFileMode.OtherWrite)]
    [TestCase(OwnerReadWrite | UnixFileMode.OtherExecute)]
    public void Any_group_or_other_permission_is_not_private(UnixFileMode mode)
    {
        AdminKeyFilePermissions.IsPrivate(mode).ShouldBeFalse();
    }

    [TestCase(WellKnownSidType.BuiltinUsersSid, FileSystemRights.Read)]
    [TestCase(WellKnownSidType.WorldSid, FileSystemRights.ReadData)]
    [TestCase(WellKnownSidType.AuthenticatedUserSid, FileSystemRights.ReadAndExecute)]
    [TestCase(WellKnownSidType.BuiltinUsersSid, FileSystemRights.Write)]
    [TestCase(WellKnownSidType.WorldSid, FileSystemRights.FullControl)]
    [Platform("Win")]
    [SupportedOSPlatform("windows")]
    public void An_allow_rule_for_a_broad_group_is_refused(WellKnownSidType group, FileSystemRights rights)
    {
        AdminKeyFilePermissions.IsBroadGrant(Rule(group, rights, AccessControlType.Allow)).ShouldBeTrue();
    }

    [TestCase(WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl, AccessControlType.Allow)]
    [TestCase(WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl, AccessControlType.Allow)]
    [TestCase(WellKnownSidType.BuiltinUsersSid, FileSystemRights.Read, AccessControlType.Deny)]
    [TestCase(WellKnownSidType.BuiltinUsersSid, FileSystemRights.ReadAttributes, AccessControlType.Allow)]
    [TestCase(WellKnownSidType.WorldSid, FileSystemRights.ReadPermissions, AccessControlType.Allow)]
    [Platform("Win")]
    [SupportedOSPlatform("windows")]
    public void Admins_system_denies_and_metadata_rights_are_accepted(
        WellKnownSidType group, FileSystemRights rights, AccessControlType type)
    {
        AdminKeyFilePermissions.IsBroadGrant(Rule(group, rights, type)).ShouldBeFalse();
    }

    [SupportedOSPlatform("windows")]
    private static FileSystemAccessRule Rule(WellKnownSidType group, FileSystemRights rights, AccessControlType type) =>
        new(new SecurityIdentifier(group, null), rights, type);
}
