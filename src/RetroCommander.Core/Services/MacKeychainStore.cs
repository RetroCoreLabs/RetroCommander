//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace RetroCommander.Core.Services;

/// <summary>
/// The Mac keychain, as generic passwords of the user's default keychain, through
/// Security.framework.
/// </summary>
/// <remarks>
/// <para><b>How it is called</b></para>
/// The generic-password calls with a fixed argument list (SecKeychainAddGenericPassword,
/// SecKeychainFindGenericPassword, SecKeychainItemModifyAttributesAndData, SecKeychainItemDelete).
/// Apple marks them as old in favour of SecItemAdd and friends, but they still work and need no
/// CoreFoundation dictionaries built by hand. Each item has the service <c>RetroCommander</c>
/// and the account set to the key RetroCommander gives it; Keychain Access shows them under
/// that name.
/// <para><b>Not yet proved</b></para>
/// No Mac has run this yet (PLAN.md). A failure of any call makes a write give false, and the
/// caller then keeps the password in the encrypted file. A failure is never a crash.
/// </remarks>
[SupportedOSPlatform("macos")]
public sealed class MacKeychainStore : ISecretStore
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string Service = "RetroCommander";
    private const int Ok = 0;               // errSecSuccess
    private const int NotFound = -25300;    // errSecItemNotFound

    /// <inheritdoc/>
    public string Name => "Mac keychain";

    /// <summary>
    /// Tells whether Security.framework can be loaded.
    /// </summary>
    /// <returns>
    /// True when it can.
    /// </returns>
    public static bool IsLibraryThere()
    {
        if (!NativeLibrary.TryLoad(Security, out IntPtr handle))
            return false;

        NativeLibrary.Free(handle);
        return true;
    }

    /// <inheritdoc/>
    public bool TryWrite(string key, string secret)
    {
        byte[] service = Encoding.UTF8.GetBytes(Service);
        byte[] account = Encoding.UTF8.GetBytes(key);
        byte[] data = Encoding.UTF8.GetBytes(secret);
        try
        {
            int status = SecKeychainFindGenericPassword(IntPtr.Zero, (uint)service.Length, service, (uint)account.Length, account,
                IntPtr.Zero, IntPtr.Zero, out IntPtr item);
            if (status == Ok)
            {
                // One is kept already: change its password in place.
                try
                {
                    return SecKeychainItemModifyAttributesAndData(item, IntPtr.Zero, (uint)data.Length, data) == Ok;
                }
                finally
                {
                    CFRelease(item);
                }
            }

            if (status != NotFound)
                return false;

            status = SecKeychainAddGenericPassword(IntPtr.Zero, (uint)service.Length, service, (uint)account.Length, account,
                (uint)data.Length, data, out IntPtr added);
            if (added != IntPtr.Zero)
                CFRelease(added);
            return status == Ok;
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
        {
            return false;
        }
        finally
        {
            Array.Clear(data);
        }
    }

    /// <inheritdoc/>
    public bool TryRead(string key, out string secret)
    {
        secret = string.Empty;
        byte[] service = Encoding.UTF8.GetBytes(Service);
        byte[] account = Encoding.UTF8.GetBytes(key);
        try
        {
            int status = SecKeychainFindGenericPasswordData(IntPtr.Zero, (uint)service.Length, service, (uint)account.Length, account,
                out uint length, out IntPtr data, IntPtr.Zero);
            if (status != Ok)
                return false;

            try
            {
                byte[] bytes = new byte[length];
                if (length > 0)
                    Marshal.Copy(data, bytes, 0, (int)length);
                secret = Encoding.UTF8.GetString(bytes);
                Array.Clear(bytes);
                return true;
            }
            finally
            {
                SecKeychainItemFreeContent(IntPtr.Zero, data);
            }
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public bool Delete(string key)
    {
        byte[] service = Encoding.UTF8.GetBytes(Service);
        byte[] account = Encoding.UTF8.GetBytes(key);
        try
        {
            int status = SecKeychainFindGenericPassword(IntPtr.Zero, (uint)service.Length, service, (uint)account.Length, account,
                IntPtr.Zero, IntPtr.Zero, out IntPtr item);
            if (status != Ok)
                return false;

            try
            {
                return SecKeychainItemDelete(item) == Ok;
            }
            finally
            {
                CFRelease(item);
            }
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport(Security)]
    private static extern int SecKeychainAddGenericPassword(IntPtr keychain, uint serviceNameLength, byte[] serviceName,
        uint accountNameLength, byte[] accountName, uint passwordLength, byte[] passwordData, out IntPtr itemRef);

    // The item only; the password length and data pointers are passed as null.
    [DllImport(Security)]
    private static extern int SecKeychainFindGenericPassword(IntPtr keychain, uint serviceNameLength, byte[] serviceName,
        uint accountNameLength, byte[] accountName, IntPtr passwordLength, IntPtr passwordData, out IntPtr itemRef);

    // The password only; the item pointer is passed as null.
    [DllImport(Security, EntryPoint = "SecKeychainFindGenericPassword")]
    private static extern int SecKeychainFindGenericPasswordData(IntPtr keychain, uint serviceNameLength, byte[] serviceName,
        uint accountNameLength, byte[] accountName, out uint passwordLength, out IntPtr passwordData, IntPtr itemRef);

    [DllImport(Security)]
    private static extern int SecKeychainItemModifyAttributesAndData(IntPtr itemRef, IntPtr attrList, uint length, byte[] data);

    [DllImport(Security)]
    private static extern int SecKeychainItemDelete(IntPtr itemRef);

    [DllImport(Security)]
    private static extern int SecKeychainItemFreeContent(IntPtr attrList, IntPtr data);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr cf);
}
