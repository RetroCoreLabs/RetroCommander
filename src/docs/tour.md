# The tour

One short recording for each kind of disk and server RetroCommander opens. Back to the [front page](https://github.com/RetroCoreLabs/RetroCommander#readme).

Every picture here is the real program, opening real disk images. Each tour starts with both panes in the same folder, opens the disk image (the Mount window shows what was found on it), walks through it, then copies a file out to a folder and one back onto the disk.

## Norsk Data ND-100 (SINTRAN III)

The list of users on the disc, SYSTEM and its files, then NOTIS, the word processing system.

![RetroCommander opening a Norsk Data ND-100 SINTRAN disc: the disc's details, the list of users, into SYSTEM and down its files, then into NOTIS, the word processing system; a file copied out to a folder on the right and a text file copied back onto the disc.](images/tour-sintran.gif)

## Commodore 64 and 128

D64 and D81 disks, the directory drawn the way the C64 draws it, PETSCII art and all.

![Six Commodore disks one after another, the names drawn in PETSCII in the pane and in the listing window: separator lines, block letters and logos made of graphics characters, light blue on dark blue. A file whose name a PC cannot use is copied out: RetroCommander says why and asks for a new name.](images/tour-c64.gif)

Copying is the same for every format: pick the files, press F5. A folder is copied to your PC with everything in it.

![Three programs on a Commodore 64 disk picked one by one in the left pane, copied with F5, and shown in the folder in the right pane.](images/demo.gif)

## TIKI-100 (CP/M)

An 8 MB hard disk: user 0's files, then the user areas 1, 6 and 9 as folders, and a floppy beside it.

![A TIKI-100 hard disk scrolled through, its user areas USER1, USER6 and USER9 opened one after another, a file copied out and one copied in, and a TIKI-100 floppy opened in the right pane.](images/tour-tiki.gif)

## UNIX V7 filesystem

A 2.11BSD boot disk: /bin, /etc and /dev.

![A 2.11BSD disk: the root folder, /bin scrolled through, /etc and /dev, and a file from /bin copied out to a folder.](images/tour-unix.gif)

## Berkeley Fast File System

A Sun-2 disk with SunOS 3.2.

![A SunOS 3.2 disk: the partition picked in the Mount window, the root folder, /bin scrolled through, /etc and /dev, and a file from /bin copied out to a folder.](images/tour-ffs.gif)

## OS-9

NitrOS-9 for the Tandy Color Computer 3: CMDS, SYS and DEFS.

![A NitrOS-9 disk: the root folder, CMDS scrolled through, SYS and DEFS, and a file copied out and one copied in.](images/tour-os9.gif)

## IBM PC (FAT12)

An IBM PC-DOS 3.30 floppy.

![An IBM PC-DOS 3.30 floppy scrolled through, a file copied out and one copied in, then a TIKI-100 floppy opened beside it.](images/tour-pc.gif)

## PC/AT hard disk (FAT16)

A 68 MB disk with MS-DOS 6.22 and Windows 3.11. The Mount window finds the partition table and opens the first partition.

![A PC/AT hard disk: the Mount window with partition 0, FAT16, picked; then DOS and WINDOWS scrolled through, a file copied out and one copied in.](images/tour-pc-at.gif)

## PC/XT hard disk (FAT12)

A 32 MB XT-IDE disk in a .vhd file.

![A PC/XT hard disk in a .vhd file: two folders opened, a file copied out and one copied in.](images/tour-pc-xt.gif)

## File servers

F9 opens a server the same way as a disk: the kind picked in the Open window, its
settings filled in, the server's folders walked in the left pane, and a file copied to a folder on
this computer in the right pane.

A Norsk Data SINTRAN machine over COSMOS: the machines the link reaches are folders; here D100.

![The Open window with COSMOS picked and the user SYSTEM; the machines D100 to D200 as folders; D100's files scrolled through, and RONNY:TXT copied to an empty folder on the right as RONNY.TXT.](images/tour-cosmos.gif)

TNFS, the FujiNet project's public server:

![The Open window with TNFS picked, the server tnfs.fujinet.online and the UDP transport; its folders for many machines, then CBM, and sidtester.prg copied to an empty folder on the right.](images/tour-tnfs.gif)

FTP, FTP with TLS and SFTP, to a Linux machine:

![The Open window with FTP picked and host, user and password filled in; the server's root, then /etc scrolled through, and os-release copied to an empty folder on the right.](images/tour-ftp.gif)

![The same with FTPS: the Open window with "Accept any certificate" ticked for the server's own certificate, then /etc, and os-release copied.](images/tour-ftps.gif)

![The same with SFTP: the Open window with the server's host key filled in, then /etc, and os-release copied.](images/tour-sftp.gif)

## The windows

| | |
|---|---|
| ![A Commodore 64 D64 disk image open in the left pane, ten programs listed with their sizes and 132 KB free, and a folder of disk images in the right pane; dark theme.](images/c64-dark.png) | ![A Norsk Data SINTRAN disc (NDFS) open in the left pane at user RONNY, four files with their SINTRAN types PLNC, PROG and SYMB; light theme.](images/ndfs-light.png) |
| A Commodore 64 disk beside a folder | A Norsk Data SINTRAN disc, files by user |
| ![The New image window: a list of machines on the left, Norsk Data ND-100 chosen, and a 75 MB SINTRAN disc with its directory name, boot loader and size details; dark theme.](images/new-image-dark.png) | ![The Open window with a saved SFTP connection filled in: host, port, user, key file and host key check; light theme.](images/open-light.png) |
| New disk images for many machines | Saved connections to FTP, SFTP, TNFS and COSMOS servers |
