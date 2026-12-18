// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Decides whether the admin key file is private to the service account. Unix: no permission bit for group or others (0600 or
/// 0400). Windows: no allow rule that grants read, write or control rights to a broad group (Everyone, Users, Authenticated
/// Users, Interactive, Network, Guests, Anonymous); groups are compared by SID, never by their localised names.
/// </summary>
/// <param name="mode">The Unix permission bits of the open file</param>
/// <param name="rule">One access rule of the open file, inherited or explicit</param>
namespace Klacks.Stt.Infrastructure;

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

public static class AdminKeyFilePermissions
{
    private const UnixFileMode GroupAndOther =
        UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
        | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

    private const long GenericAll = 0x10000000;
    private const long GenericWrite = 0x40000000;
    private const long GenericRead = 0x80000000;

    [SupportedOSPlatform("windows")]
    private const long SensitiveRights =
        (long)(FileSystemRights.ReadData | FileSystemRights.WriteData | FileSystemRights.AppendData
            | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership)
        | GenericAll | GenericWrite | GenericRead;

    [SupportedOSPlatform("windows")]
    private static readonly WellKnownSidType[] BroadGroups =
    [
        WellKnownSidType.WorldSid,
        WellKnownSidType.BuiltinUsersSid,
        WellKnownSidType.AuthenticatedUserSid,
        WellKnownSidType.InteractiveSid,
        WellKnownSidType.NetworkSid,
        WellKnownSidType.BuiltinGuestsSid,
        WellKnownSidType.AnonymousSid,
    ];

    internal static bool IsPrivate(UnixFileMode mode) => (mode & GroupAndOther) == 0;

    [SupportedOSPlatform("windows")]
    internal static bool IsBroadGrant(FileSystemAccessRule rule) =>
        rule.AccessControlType == AccessControlType.Allow
        && ((long)(uint)rule.FileSystemRights & SensitiveRights) != 0
        && rule.IdentityReference is SecurityIdentifier sid
        && BroadGroups.Any(sid.IsWellKnown);

    [SupportedOSPlatform("windows")]
    internal static bool IsPrivate(FileSecurity security) =>
        !security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .OfType<FileSystemAccessRule>()
            .Any(IsBroadGrant);
}
