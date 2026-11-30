# Plan

**Next:** FTP and FTPS once RetroIO fixes B6; the Linux keyring for kept passwords.

## Outstanding

- **A safe place for a kept password, Linux and Mac (Ronny, 2026-11-30):** on Windows a kept
  password now goes to the Windows Credential Manager (`WindowsCredentialStore`). On Linux and Mac
  it still goes to the encrypted file, which is not safe and is said so. To do: the Linux keyring
  through libsecret (loaded only when it is there; no D-Bus session or no keyring falls back to the
  file), tested on the Linux test machine, and the Mac keychain through Security.framework, which
  needs a Mac to test on.

The rule (Ronny, 2026-11-29): RetroCommander hard-codes nothing RetroIO knows. Formats, servers,
options and file properties come from RetroIO metadata; when that is not enough, RetroIO gets more.
The RetroIO session builds the RetroIO side and says when each part is pushed.

- **File servers still to prove:** FTP and FTPS have explicit tests against vsftpd on the Linux
  test machine (`FtpServerTests`); they fail on RetroIO's FTP listing (BUGS.md B6), queued in RetroIO. SFTP is proved against the Linux
  test machine on the network, as user test1 (`SftpServerTests`, explicit; the password comes
  from the environment). TNFS is tested against RetroIO's own server. Econet saves, deletes,
  renames and makes folders in RetroIO (attributes not yet); untested here, and RetroIO has an
  open bug where its listing mixes up folders and small files.
- **COSMOS, what is left:** works in the Open window, through the shared link settings and the
  per-machine login, and is proved against D100 over its HDLC line 2 (TCP 10362), as system 19999
  (`CosmosD100Tests`, explicit; about 4 minutes). D100's HDLC line 1 (TCP 10364) is set up for another use (Ronny,
  2026-11-30); line 2 is the one to use. Not offered by RetroIO
  yet: HDLC over a serial port, and Ethernet straight on a network adapter; its Ethernet over UDP
  and TCP has never run against a machine. A file kept in several versions (NAME:TYPE;N) has not
  been read on a machine. The CLI has no way yet to give the shared link settings.
- **Properties of a folder on this computer** are still listed as the panel gives them, with no
  editor, until RetroIO makes the local folder a file source.
- **.xat side files** stay the rule for every copy in or out of a format whose files carry
  properties of their own.
- B4 in `BUGS.md`: the suspected cause (a whole blank disk made in memory) is removed and measured;
  open until the original failure is understood.

## Not planned

- Dynamic and differencing VHD, VHDX, and other emulators' own disk formats.
- The naming rules in `.editorconfig` are warnings and suggestions that `dotnet format` does not
  rewrite. Renames are a separate decision.
- About 50 made-up drive-letter strings in tests stay. `eng/check-paths.ps1` guards the real ones.
- `VolumeProviderFactory` takes a cache manager and keeps it, but no code path asks it for a file yet.
  Hooking the cache into remote mounts is new work, not a leftover.
