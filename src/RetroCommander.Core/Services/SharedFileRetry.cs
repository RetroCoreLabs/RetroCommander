//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.IO;
using System.Threading;

namespace RetroCommander.Core.Services;

/// <summary>
/// Opens and deletes files that another program may hold for a moment, trying again for a short
/// while before giving up.
/// </summary>
/// <remarks>
/// <para>
/// On Windows a file that was just written and closed is often opened for a moment by the virus
/// scanner or the search indexer. An open that wants no sharing (or a delete) then fails with
/// "The process cannot access the file ... because it is being used by another process": Windows
/// error 32 (sharing violation) or 33 (lock violation), in the low 16 bits of the HResult.
/// </para>
/// <para>
/// Only those two errors are tried again, every <see cref="RetryInterval"/> for up to
/// <see cref="RetryLimit"/>; after that the last error is passed on unchanged. A file that stays
/// held (by this program or another) still fails, just about two seconds later.
/// </para>
/// <para>
/// Seen as BUGS.md B12 (a test's open of an image it had just closed) and B15 (a tour's delete of
/// an image it had just closed). In the Auto mount mode the same error used to make a brand-new
/// image mount read-only without a word.
/// </para>
/// </remarks>
public static class SharedFileRetry
{
    /// <summary>
    /// The time between two tries.
    /// </summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(20);

    /// <summary>
    /// How long to keep trying before the error is passed on.
    /// </summary>
    public static readonly TimeSpan RetryLimit = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Opens a file, trying again while another program holds it.
    /// </summary>
    /// <param name="path">
    /// The file.
    /// </param>
    /// <param name="mode">
    /// How to open or create it.
    /// </param>
    /// <param name="access">
    /// Read, write or both.
    /// </param>
    /// <param name="share">
    /// What others may do with it while it is open.
    /// </param>
    /// <returns>
    /// The open file.
    /// </returns>
    /// <exception cref="IOException">
    /// Thrown as <see cref="FileStream"/> throws it: at once for any error but a sharing or lock
    /// violation, and for those once <see cref="RetryLimit"/> has passed.
    /// </exception>
    public static FileStream Open(string path, FileMode mode, FileAccess access, FileShare share)
    {
        long giveUpAt = Environment.TickCount64 + (long)RetryLimit.TotalMilliseconds;
        while (true)
        {
            try
            {
                return new FileStream(path, mode, access, share);
            }
            catch (IOException ex) when (IsHeldByAnother(ex) && Environment.TickCount64 < giveUpAt)
            {
                Thread.Sleep(RetryInterval);
            }
        }
    }

    /// <summary>
    /// Deletes a file, trying again while another program holds it.
    /// </summary>
    /// <param name="path">
    /// The file. A file that is not there is not an error, as for <see cref="File.Delete(string)"/>.
    /// </param>
    /// <exception cref="IOException">
    /// Thrown as <see cref="File.Delete(string)"/> throws it: at once for any error but a sharing or
    /// lock violation, and for those once <see cref="RetryLimit"/> has passed.
    /// </exception>
    public static void Delete(string path)
    {
        long giveUpAt = Environment.TickCount64 + (long)RetryLimit.TotalMilliseconds;
        while (true)
        {
            try
            {
                File.Delete(path);
                return;
            }
            catch (IOException ex) when (IsHeldByAnother(ex) && Environment.TickCount64 < giveUpAt)
            {
                Thread.Sleep(RetryInterval);
            }
        }
    }

    /// <summary>
    /// Deletes a folder and everything in it, each file with <see cref="Delete(string)"/>, so a file
    /// another program holds for a moment does not stop it.
    /// </summary>
    /// <param name="path">
    /// The folder. A folder that is not there is not an error.
    /// </param>
    public static void DeleteFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        string[] files = Directory.GetFiles(path, "*", SearchOption.AllDirectories);
        for (int i = 0; i < files.Length; i++)
        {
            Delete(files[i]);
        }

        Directory.Delete(path, recursive: true);
    }

    /// <summary>
    /// Says whether an error is Windows' sharing violation (32) or lock violation (33).
    /// </summary>
    /// <param name="ex">
    /// The error.
    /// </param>
    /// <returns>
    /// <see langword="true"/> for those two.
    /// </returns>
    public static bool IsHeldByAnother(IOException ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        int code = ex.HResult & 0xFFFF;
        return code == 32 || code == 33;
    }
}
