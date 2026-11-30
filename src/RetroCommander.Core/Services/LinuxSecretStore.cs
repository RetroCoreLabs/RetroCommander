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
/// The Linux keyring (the freedesktop Secret Service, such as GNOME Keyring or KWallet), through
/// libsecret.
/// </summary>
/// <remarks>
/// <para><b>How it is called</b></para>
/// libsecret's functions with a fixed argument list (secret_password_storev_sync,
/// secret_password_lookupv_sync, secret_password_clearv_sync), which take the item's attributes
/// as a GLib hash table. The variadic forms are not used, since .NET cannot call those safely.
/// Each item has the schema <c>io.github.retrocorelabs.RetroCommander</c> and one attribute,
/// <c>key</c>, the key RetroCommander gives it.
/// <para><b>When there is no keyring</b></para>
/// No library, no D-Bus session, no keyring running, or a locked keyring that cannot ask the user
/// (no screen) all make a write fail; the caller then keeps the password in the encrypted file.
/// A failure is never a crash.
/// </remarks>
[SupportedOSPlatform("linux")]
public sealed class LinuxSecretStore : ISecretStore
{
    private const string Secret = "libsecret-1.so.0";
    private const string Glib = "libglib-2.0.so.0";
    private const string SchemaName = "io.github.retrocorelabs.RetroCommander";
    private const string Attribute = "key";

    // The schema, built once in unmanaged memory as libsecret's SecretSchema struct lays it out on
    // a 64-bit machine: the name pointer (8 bytes), the flags (4, then 4 of padding), 32 attributes
    // of a name pointer and a type (16 bytes each), then reserved fields. All zero except the first
    // attribute, so the attribute list ends after it.
    private static readonly IntPtr s_schema = MakeSchema();

    /// <inheritdoc/>
    public string Name => "Linux keyring";

    /// <summary>
    /// Tells whether libsecret is installed.
    /// </summary>
    /// <returns>
    /// True when it can be loaded.
    /// </returns>
    public static bool IsLibraryThere()
    {
        if (!NativeLibrary.TryLoad(Secret, out IntPtr handle))
            return false;

        NativeLibrary.Free(handle);
        return true;
    }

    /// <inheritdoc/>
    public bool TryWrite(string key, string secret)
    {
        try
        {
            using Attributes a = new Attributes(key);
            bool ok = secret_password_storev_sync(s_schema, a.Table, IntPtr.Zero, "RetroCommander " + key, secret, IntPtr.Zero, out IntPtr error);
            return !Failed(error) && ok;
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public bool TryRead(string key, out string secret)
    {
        secret = string.Empty;
        try
        {
            using Attributes a = new Attributes(key);
            IntPtr found = secret_password_lookupv_sync(s_schema, a.Table, IntPtr.Zero, out IntPtr error);
            if (Failed(error) || found == IntPtr.Zero)
                return false;

            secret = Marshal.PtrToStringUTF8(found) ?? string.Empty;
            secret_password_free(found);
            return true;
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public bool Delete(string key)
    {
        try
        {
            using Attributes a = new Attributes(key);
            bool removed = secret_password_clearv_sync(s_schema, a.Table, IntPtr.Zero, out IntPtr error);
            return !Failed(error) && removed;
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static IntPtr MakeSchema()
    {
        IntPtr schema = Marshal.AllocHGlobal(1024);
        for (int i = 0; i < 1024; i++)
            Marshal.WriteByte(schema, i, 0);

        Marshal.WriteIntPtr(schema, 0, Utf8(SchemaName));
        Marshal.WriteInt32(schema, 8, 0);                   // SECRET_SCHEMA_NONE
        Marshal.WriteIntPtr(schema, 16, Utf8(Attribute));   // attributes[0].name
        Marshal.WriteInt32(schema, 24, 0);                  // attributes[0].type: a string
        return schema;
    }

    // A NUL-ended UTF-8 copy in unmanaged memory. The schema's copies are kept for the program's
    // life; the attribute copies are freed with their table.
    private static IntPtr Utf8(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        IntPtr p = Marshal.AllocHGlobal(bytes.Length + 1);
        Marshal.Copy(bytes, 0, p, bytes.Length);
        Marshal.WriteByte(p, bytes.Length, 0);
        return p;
    }

    // True when libsecret set an error; the error is freed.
    private static bool Failed(IntPtr error)
    {
        if (error == IntPtr.Zero)
            return false;

        g_error_free(error);
        return true;
    }

    [DllImport(Secret)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool secret_password_storev_sync(IntPtr schema, IntPtr attributes, IntPtr collection,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string label, [MarshalAs(UnmanagedType.LPUTF8Str)] string password,
        IntPtr cancellable, out IntPtr error);

    [DllImport(Secret)]
    private static extern IntPtr secret_password_lookupv_sync(IntPtr schema, IntPtr attributes, IntPtr cancellable, out IntPtr error);

    [DllImport(Secret)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool secret_password_clearv_sync(IntPtr schema, IntPtr attributes, IntPtr cancellable, out IntPtr error);

    [DllImport(Secret)]
    private static extern void secret_password_free(IntPtr password);

    [DllImport(Glib)]
    private static extern IntPtr g_hash_table_new(IntPtr hash, IntPtr equal);

    [DllImport(Glib)]
    private static extern int g_hash_table_insert(IntPtr table, IntPtr key, IntPtr value);

    [DllImport(Glib)]
    private static extern void g_hash_table_unref(IntPtr table);

    [DllImport(Glib)]
    private static extern void g_error_free(IntPtr error);

    // The item's attributes as the GLib hash table libsecret takes: { "key": the key }. The table
    // and its strings are freed when it is disposed.
    private sealed class Attributes : IDisposable
    {
        private readonly IntPtr _name;
        private readonly IntPtr _value;
        private readonly IntPtr _glib;

        public Attributes(string key)
        {
            _glib = NativeLibrary.Load(Glib);
            Table = g_hash_table_new(NativeLibrary.GetExport(_glib, "g_str_hash"), NativeLibrary.GetExport(_glib, "g_str_equal"));
            _name = Utf8(Attribute);
            _value = Utf8(key);
            g_hash_table_insert(Table, _name, _value);
        }

        public IntPtr Table { get; }

        public void Dispose()
        {
            g_hash_table_unref(Table);
            Marshal.FreeHGlobal(_name);
            Marshal.FreeHGlobal(_value);
            NativeLibrary.Free(_glib);
        }
    }
}
