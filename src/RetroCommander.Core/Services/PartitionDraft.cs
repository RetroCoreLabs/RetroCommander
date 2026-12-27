//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Providers;
using RetroIO.Storage.Core;

namespace RetroCommander.Core.Services
{
    /// <summary>
    /// The changes somebody makes to the partitions of a disk, before they are written.
    /// </summary>
    /// <remarks>
    /// The partition window and the command line both work on this. What a table can hold, its settings and its rules come
    /// from RetroIO's <see cref="IPartitionEditor"/>, so no kind of table is named here.
    /// </remarks>
    public sealed class PartitionDraft
    {
        private const long Kilobyte = 1024;
        private const long Megabyte = 1024 * 1024;

        private readonly IPartitionEditor _editor;
        private readonly List<DraftPartition> _partitions = new List<DraftPartition>();

        // What the disk calls its partitions, by number. Only filled for a table whose partitions have no name setting.
        private readonly Dictionary<int, string> _namesByNumber = new Dictionary<int, string>();

        private PartitionDraft(IPartitionEditor editor, PartitionTableDescription table)
        {
            _editor = editor;
            Table = table;
            Load();
        }

        /// <summary>
        /// Gets the table as it is on the disk.
        /// </summary>
        public PartitionTableDescription Table { get; private set; }

        /// <summary>
        /// Gets the unit sizes are shown and typed in, <c>KB</c> or <c>MB</c>.
        /// </summary>
        /// <remarks>
        /// Decimals of a MB are too coarse for a table with small steps: a 1581 partition grows by 10 KB. A step of 64 KB, as on an
        /// Atari disk, is 0.0625 MB and still shows whole.
        /// </remarks>
        public string Unit => UnitBytes == Kilobyte ? "KB" : "MB";

        private long UnitBytes => Table.Step < 64 * Kilobyte ? Kilobyte : Megabyte;

        /// <summary>
        /// Gets the partitions as they are to be, in the order of the table.
        /// </summary>
        public IReadOnlyList<DraftPartition> Partitions => _partitions;

        /// <summary>
        /// Gets a value indicating whether there is something to write.
        /// </summary>
        public bool IsChanged => TableIsChanged || _partitions.Exists(static p => p.Format);

        private bool TableIsChanged
        {
            get
            {
                int onDisk = Table.Pieces.Count(static p => p.Number > 0);
                return _partitions.Count != onDisk || _partitions.Exists(static p => p.IsChanged);
            }
        }

        /// <summary>
        /// Says why the partitions of the disk in a pane cannot be shown and changed.
        /// </summary>
        /// <param name="panel">
        /// The pane. It may be anywhere on the disk.
        /// </param>
        /// <returns>
        /// The reason, or <c>null</c> when they can.
        /// </returns>
        public static string? WhyNot(IFileSystemPanel panel)
        {
            if (panel is not DriverAdapterFileSystemPanel { Driver: IPartitionEditor } disk)
            {
                return "Cannot change partitions: this is not a disk with a partition table that can be changed";
            }

            if (panel.IsReadOnly)
            {
                return "Cannot change partitions: filesystem is read-only";
            }

            // The table belongs to the whole disk, so the first level is asked and not the folder shown.
            return (disk.Driver.CapabilitiesAt("/") & DriverCapabilities.ChangePartitions) != 0
                ? null
                : "Cannot change partitions: this disk has no partition table that can be changed";
        }

        /// <summary>
        /// Reads the partitions of the disk in a pane.
        /// </summary>
        /// <param name="panel">
        /// The pane.
        /// </param>
        /// <returns>
        /// The draft, without changes, or <c>null</c> when the disk has no partition table that RetroIO can edit.
        /// </returns>
        public static PartitionDraft? Open(IFileSystemPanel panel)
        {
            return panel is DriverAdapterFileSystemPanel { Driver: IPartitionEditor editor } && editor.ReadPartitionTable() is { } table
                ? new PartitionDraft(editor, table)
                : null;
        }

        /// <summary>
        /// Gives the partitions, the free room between them and the room other things take, such as files beside the partitions.
        /// </summary>
        /// <returns>
        /// The pieces in the order they have on the disk.
        /// </returns>
        public IReadOnlyList<DraftPiece> Pieces()
        {
            List<DraftPiece> pieces = new List<DraftPiece>();
            long at = Table.FirstByte;
            IEnumerable<DraftPiece> used = _partitions.Select(static p => new DraftPiece(p.Start, p.Size, p))
                .Concat(Table.Pieces.Where(static p => p.IsTaken).Select(static p => new DraftPiece(p.Start, p.Size, null) { IsTaken = true }));
            foreach (DraftPiece piece in used.OrderBy(static p => p.Start))
            {
                AddFree(pieces, at, piece.Start);
                pieces.Add(piece);
                at = Math.Max(at, piece.Start + piece.Size);
            }

            AddFree(pieces, at, Table.EndByte);
            return pieces;
        }

        /// <summary>
        /// Adds a partition at the start of a free piece.
        /// </summary>
        /// <param name="piece">
        /// The free piece.
        /// </param>
        /// <param name="size">
        /// The size in bytes. It is made to fit the table: rounded down, never more than the piece, and the nearest one that the
        /// type of a new partition can have.
        /// </param>
        /// <returns>
        /// The new partition, which is formatted when the changes are written.
        /// </returns>
        public DraftPartition Add(DraftPiece piece, long size)
        {
            if (!piece.IsFree)
            {
                throw new ArgumentException("this is not free room", nameof(piece));
            }

            DraftPartition added = new DraftPartition(null, piece.Start, 0) { Format = true };
            for (int i = 0; i < Table.Settings.Count; i++)
            {
                added.Settings[Table.Settings[i].Id] = Table.Settings[i].Default;
            }

            if (HasNameSetting)
            {
                added.Settings[Table.NameSetting] = FreeName(added.Settings[Table.NameSetting]);
            }

            added.Size = Nearest(added, Math.Min(size, piece.Size));
            _partitions.Add(added);
            return added;
        }

        /// <summary>
        /// Takes a partition out.
        /// </summary>
        /// <param name="partition">
        /// The partition.
        /// </param>
        public void Remove(DraftPartition partition) => _partitions.Remove(partition);

        /// <summary>
        /// Gives a partition another size, from the same start.
        /// </summary>
        /// <param name="partition">
        /// The partition.
        /// </param>
        /// <param name="size">
        /// The size in bytes; rounded down to what the table can hold.
        /// </param>
        /// <remarks>
        /// A partition of another size has to be formatted, so that is switched on with it.
        /// </remarks>
        public void Resize(DraftPartition partition, long size)
        {
            bool lost = IsLost(partition);
            PartitionSizeRule? rule = RuleOf(partition);
            partition.Size = rule == null ? Rounded(size) : HasOneSize(partition) ? rule.Minimum : size / rule.Step * rule.Step;
            FormatWhenLost(partition, lost);
        }

        /// <summary>
        /// Says whether the type of a partition has only one size, such as a 1541 partition of a CMD hard disk.
        /// </summary>
        /// <param name="partition">
        /// The partition.
        /// </param>
        /// <returns>
        /// <c>true</c> when the size cannot be chosen.
        /// </returns>
        public bool HasOneSize(DraftPartition partition) => RuleOf(partition) is { } rule && rule.Minimum == rule.Maximum;

        /// <summary>
        /// Gives a setting of a partition another value. Its size changes with it when the value allows only other sizes.
        /// </summary>
        /// <param name="partition">
        /// The partition.
        /// </param>
        /// <param name="id">
        /// The id of one of the table's settings.
        /// </param>
        /// <param name="value">
        /// The value.
        /// </param>
        public void Set(DraftPartition partition, string id, string value)
        {
            if (partition.Setting(id) == value)
            {
                return;
            }

            bool lost = IsLost(partition);
            partition.Settings[id] = value;
            if (Table.SizeRules.Any(r => r.Setting == id))
            {
                // Another type can have other sizes, so the size goes along with it.
                partition.Size = Nearest(partition, partition.Size);
            }

            FormatWhenLost(partition, lost);
        }

        /// <summary>
        /// Gives a partition's name, as the table's own name setting has it.
        /// </summary>
        /// <remarks>
        /// Some tables have no such setting: an Atari ST gives its partitions letters by their place on the disk. The name is then the
        /// one the partition has on the disk now, and a new one is called <c>New partition</c> until it is written.
        /// </remarks>
        /// <param name="partition">
        /// The partition.
        /// </param>
        /// <returns>
        /// The name.
        /// </returns>
        public string NameOf(DraftPartition partition)
        {
            if (HasNameSetting)
            {
                return partition.Setting(Table.NameSetting);
            }

            if (partition.WrittenNumber > 0 || !partition.IsNew)
            {
                return NameOnDisk(partition.WrittenNumber > 0 ? partition.WrittenNumber : partition.Number);
            }

            int place = _partitions.Where(static p => p.IsNew).TakeWhile(p => p != partition).Count();
            return place == 0 ? "New partition" : "New partition " + (place + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Finds a partition by its name.
        /// </summary>
        /// <param name="name">
        /// The name, in capital or small letters.
        /// </param>
        /// <returns>
        /// The partition, or <c>null</c>.
        /// </returns>
        public DraftPartition? Find(string name) => _partitions.Find(p => string.Equals(NameOf(p), name, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Says what is wrong with the changes. Nothing is written.
        /// </summary>
        /// <returns>
        /// The messages, each with the name of its partition; none when the changes can be written.
        /// </returns>
        public IReadOnlyList<string> Problems()
        {
            List<string> problems = new List<string>();
            if (Table.WhyNotChangeable.Length > 0 && TableIsChanged)
            {
                problems.Add(Table.WhyNotChangeable);
                return problems;
            }

            foreach (PartitionProblem problem in _editor.CheckPartitions(Plan()).Problems)
            {
                problems.Add(problem.Index < 0 ? problem.Message : NameOf(_partitions[problem.Index]) + ": " + problem.Message);
            }

            foreach (DraftPartition partition in _partitions)
            {
                for (int i = 0; partition.Format && i < Table.FormatOptions.Count; i++)
                {
                    OptionDescription option = Table.FormatOptions[i];
                    string? wrong = partition.FormatValues.TryGetValue(option.Id, out string? value) ? option.Check(value) : null;
                    if (wrong != null)
                    {
                        problems.Add(NameOf(partition) + ": " + wrong);
                    }
                }
            }

            return problems;
        }

        /// <summary>
        /// Gives the partitions that lose what is in them when the changes are written.
        /// </summary>
        /// <returns>
        /// Their names as they are on the disk now, in the order of the table.
        /// </returns>
        public IReadOnlyList<string> LosesFiles()
        {
            IReadOnlyList<int> lost = _editor.CheckPartitions(Plan()).LosesFiles;
            List<string> names = new List<string>();
            foreach (PartitionPiece piece in Table.Pieces)
            {
                bool formatted = piece.HasFileSystem && _partitions.Exists(p => p.Format && p.Number == piece.Number);
                if (piece.Number > 0 && (formatted || lost.Contains(piece.Number)))
                {
                    names.Add(NameOnDisk(piece));
                }
            }

            return names;
        }

        /// <summary>
        /// Gives the partitions that are moved with their files when the changes are written, because the table keeps no gaps.
        /// </summary>
        /// <remarks>
        /// When writing breaks off, for example by a power cut, the partition that is being moved can be damaged.
        /// </remarks>
        /// <returns>
        /// Their names as they are on the disk now, in the order of the table.
        /// </returns>
        public IReadOnlyList<string> MovesFiles()
        {
            IReadOnlyList<int> moved = _editor.CheckPartitions(Plan()).MovesFiles;
            return Table.Pieces.Where(p => p.Number > 0 && moved.Contains(p.Number)).Select(NameOnDisk).ToList();
        }

        /// <summary>
        /// Gives the partitions that stay but get another name when the changes are written, because the table names them by their
        /// place on the disk.
        /// </summary>
        /// <returns>
        /// Their names as they are on the disk now, in the order of the table; none while there is a problem.
        /// </returns>
        public IReadOnlyList<string> ChangesNames()
        {
            List<string> names = new List<string>();
            if (HasNameSetting)
            {
                return names;
            }

            PartitionCheck check = _editor.CheckPartitions(Plan());
            for (int i = 0; check.Problems.Count == 0 && i < _partitions.Count; i++)
            {
                if (!_partitions[i].IsNew && check.Numbers[i] != _partitions[i].Number)
                {
                    names.Add(NameOf(_partitions[i]));
                }
            }

            return names;
        }

        /// <summary>
        /// Writes the changes and formats the partitions that are marked for it.
        /// </summary>
        /// <param name="progress">
        /// Gets the part that is done, from 0 to 1, when files are moved; it is not called otherwise.
        /// </param>
        /// <returns>
        /// The names of the partitions that were to be formatted but are of a kind that cannot be formatted here.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <see cref="Problems"/> has something. Nothing was written.
        /// </exception>
        public IReadOnlyList<string> Write(IProgress<double>? progress = null)
        {
            IReadOnlyList<string> problems = Problems();
            if (problems.Count > 0)
            {
                throw new ArgumentException(problems[0]);
            }

            // Writing can give the partitions other numbers; the check knows them.
            bool rewritten = TableIsChanged;
            IReadOnlyList<int> numbers = rewritten ? _editor.CheckPartitions(Plan()).Numbers : _partitions.ConvertAll(static p => p.Number);
            List<(int Number, DraftPartition Partition)> format = new List<(int, DraftPartition)>();
            for (int i = 0; i < _partitions.Count; i++)
            {
                if (_partitions[i].Format)
                {
                    format.Add((numbers[i], _partitions[i]));
                }
            }

            List<string> left = new List<string>();
            try
            {
                if (rewritten)
                {
                    _editor.WritePartitions(Plan(), progress);
                }

                PartitionTableDescription now = ReadAgain();
                ReadNames();
                for (int i = 0; i < _partitions.Count; i++)
                {
                    _partitions[i].WrittenNumber = numbers[i];
                }

                foreach ((int number, DraftPartition partition) in format)
                {
                    if (now.Pieces.Any(p => p.Number == number && p.CanFormat))
                    {
                        _editor.FormatPartition(number, partition.FormatValues);
                    }
                    else
                    {
                        left.Add(NameOf(partition));
                    }
                }
            }
            finally
            {
                // Also after an error: the draft then shows what is on the disk.
                Table = ReadAgain();
                Load();
            }

            return left;
        }

        /// <summary>
        /// Shows a size in the unit of this disk, for reading and for typing in again.
        /// </summary>
        /// <param name="bytes">
        /// The size in bytes.
        /// </param>
        /// <returns>
        /// The number without the unit, with a point and at most two decimals, or four when the steps of the table need them.
        /// </returns>
        public string InUnit(long bytes) => ((decimal)bytes / UnitBytes).ToString(Table.Step < 256 * Kilobyte ? "0.####" : "0.##", CultureInfo.InvariantCulture);

        /// <summary>
        /// Reads a typed size.
        /// </summary>
        /// <param name="text">
        /// The number, with a point or a comma for decimals. KB or MB may follow it.
        /// </param>
        /// <param name="unit">
        /// The unit of a number without one, <c>KB</c> or <c>MB</c>.
        /// </param>
        /// <returns>
        /// The size in bytes, or <c>null</c> when it is not a size.
        /// </returns>
        public static long? ParseSize(string text, string unit)
        {
            string number = text.Trim();
            foreach (string named in new[] { "KB", "MB" })
            {
                if (number.EndsWith(named, StringComparison.OrdinalIgnoreCase))
                {
                    unit = named;
                    number = number.Substring(0, number.Length - named.Length).TrimEnd();
                }
            }

            long factor = unit == "KB" ? Kilobyte : Megabyte;
            bool good = decimal.TryParse(number.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal size);
            return good && size > 0 && size <= long.MaxValue / factor ? (long)(size * factor) : null;
        }

        private PartitionTableDescription ReadAgain()
            => _editor.ReadPartitionTable() ?? throw new System.IO.IOException("The partition table cannot be read any more");

        private bool HasNameSetting => Table.NameSetting.Length > 0;

        private string NameOnDisk(PartitionPiece piece) => HasNameSetting ? piece.Settings[Table.NameSetting] : NameOnDisk(piece.Number);

        private string NameOnDisk(int number) => _namesByNumber.TryGetValue(number, out string? name) ? name : number.ToString(CultureInfo.InvariantCulture);

        // The first level of the disk lists every partition, also one that is not formatted, with its number in the table.
        private void ReadNames()
        {
            _namesByNumber.Clear();
            if (HasNameSetting || _editor is not IFileSystemDriver driver)
            {
                return;
            }

            DirectoryEntry[] entries = driver.ListDirectory("/");
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].Metadata?.Properties.TryGetValue("PartitionNumber", out object? number) == true && number is int known)
                {
                    _namesByNumber[known] = entries[i].Name;
                }
            }
        }

        private void Load()
        {
            ReadNames();
            _partitions.Clear();
            foreach (PartitionPiece piece in Table.Pieces.Where(static p => p.Number > 0).OrderBy(static p => p.Number))
            {
                _partitions.Add(new DraftPartition(piece, piece.Start, piece.Size));
            }
        }

        private PartitionPlan Plan() => new PartitionPlan
        {
            Version = Table.Version,
            Partitions = _partitions.ConvertAll(static p => new PlannedPartition { Number = p.Number, Start = p.Start, Size = p.Size, Settings = p.Settings }),
        };

        // Free room that is too small to hold a step of the table cannot be used, so it is not shown.
        private void AddFree(List<DraftPiece> pieces, long from, long to)
        {
            from = (from + Table.Step - 1) / Table.Step * Table.Step;
            to = Rounded(to);
            if (to > from)
            {
                pieces.Add(new DraftPiece(from, to - from, null)); // neither a partition nor taken: free
            }
        }

        private long Rounded(long bytes) => bytes / Table.Step * Table.Step;

        // The sizes that go with the type of a partition, or null when the table's own step and smallest size say it all.
        private PartitionSizeRule? RuleOf(DraftPartition partition) => Table.SizeRules.FirstOrDefault(r => partition.Setting(r.Setting) == r.Value);

        private long Nearest(DraftPartition partition, long size)
            => RuleOf(partition) is { } rule ? Math.Clamp(size / rule.Step * rule.Step, rule.Minimum, rule.Maximum) : Rounded(size);

        // Whether what is on the disk now cannot be read any more in the partition as it is to be.
        private bool IsLost(DraftPartition partition)
            => partition.IsNew || partition.IsElsewhere
                || Table.SettingsThatLoseFiles.Any(id => partition.Settings.TryGetValue(id, out string? value) && value != partition.OnDisk(id));

        // Formatting goes on when the files get lost by a change and off when the change is taken back. Any other change leaves
        // it as the user set it.
        private void FormatWhenLost(DraftPartition partition, bool wasLost)
        {
            bool isLost = IsLost(partition);
            if (isLost != wasLost)
            {
                partition.Format = isLost;
            }
        }

        // RetroIO's default is a name that is free on the disk; the draft may have used it already: DH1, DH2 and so on.
        private string FreeName(string wanted)
        {
            string letters = wanted.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            string name = wanted;
            for (int i = 0; Find(name) != null || Table.NamesInUse.Contains(name, StringComparer.OrdinalIgnoreCase); i++)
            {
                name = letters + i.ToString(CultureInfo.InvariantCulture);
            }

            return name;
        }
    }

    /// <summary>
    /// A partition as it is to be.
    /// </summary>
    public sealed class DraftPartition
    {
        private readonly PartitionPiece? _onDisk;

        internal DraftPartition(PartitionPiece? onDisk, long start, long size)
        {
            _onDisk = onDisk;
            Start = start;
            Size = size;
        }

        /// <summary>
        /// Gets the first byte.
        /// </summary>
        public long Start { get; }

        /// <summary>
        /// Gets the size in bytes.
        /// </summary>
        public long Size { get; internal set; }

        /// <summary>
        /// Gets or sets a value indicating whether an empty file system is made in it when the changes are written.
        /// </summary>
        public bool Format { get; set; }

        /// <summary>
        /// Gets the values for <see cref="PartitionTableDescription.FormatOptions"/>; a missing one takes its default.
        /// </summary>
        public Dictionary<string, string> FormatValues { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Gets a value indicating whether it is not on the disk yet.
        /// </summary>
        public bool IsNew => _onDisk == null;

        /// <summary>
        /// Gets a value indicating whether it holds a file system now.
        /// </summary>
        public bool HasFileSystem => _onDisk is { HasFileSystem: true };

        /// <summary>
        /// Gets the place in the table on the disk, from 1; 0 for a new partition.
        /// </summary>
        internal int Number => _onDisk?.Number ?? 0;

        /// <summary>
        /// Gets or sets the place in the table after writing, from 1; 0 before that.
        /// </summary>
        internal int WrittenNumber { get; set; }

        /// <summary>
        /// Gets the settings that were given here. One that is missing stays as it is on the disk.
        /// </summary>
        internal Dictionary<string, string> Settings { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        internal bool IsElsewhere => _onDisk != null && (_onDisk.Start != Start || _onDisk.Size != Size);

        internal bool IsChanged => IsNew || IsElsewhere || Settings.Any(s => s.Value != OnDisk(s.Key));

        /// <summary>
        /// Gives a setting as it is to be.
        /// </summary>
        /// <param name="id">
        /// The id of the setting.
        /// </param>
        /// <returns>
        /// The value.
        /// </returns>
        public string Setting(string id) => Settings.TryGetValue(id, out string? value) ? value : OnDisk(id);

        internal string OnDisk(string id) => _onDisk != null && _onDisk.Settings.TryGetValue(id, out string? value) ? value : string.Empty;
    }

    /// <summary>
    /// A partition, free room, or room that something else takes.
    /// </summary>
    /// <param name="Start">
    /// The first byte.
    /// </param>
    /// <param name="Size">
    /// The size in bytes.
    /// </param>
    /// <param name="Partition">
    /// The partition, or <c>null</c>.
    /// </param>
    public sealed record DraftPiece(long Start, long Size, DraftPartition? Partition)
    {
        /// <summary>
        /// Gets a value indicating whether the room is in use without being a partition, such as by files beside the partitions.
        /// </summary>
        public bool IsTaken { get; init; }

        /// <summary>
        /// Gets a value indicating whether a partition can be made here.
        /// </summary>
        public bool IsFree => Partition == null && !IsTaken;
    }
}
