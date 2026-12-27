//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RetroCommander.Core.Abstractions;
using RetroCommander.Core.Services;
using RetroIO.Storage.Core;

namespace RetroCommander.Cli
{
    // The partition commands. They change the same draft as the partition window (PartitionDraft), one change a command.
    internal sealed partial class CliApp
    {
        private const string PartitionUsage = "partition list DISK | add DISK | set DISK NAME | format DISK NAME | remove DISK NAME";

        private async Task PartitionAsync(GlobalOptions o)
        {
            string what = o.Words.Count > 1 ? o.Words[1] : string.Empty;
            bool named = what is "set" or "format" or "remove";
            if (!named && what is not ("list" or "add") || o.Words.Count != (named ? 4 : 3))
            {
                throw new CliException(PartitionUsage, usage: true);
            }

            DiskTarget target = DiskTarget.Parse(o.Words[2]);
            IFileSystemPanel panel = await target.OpenAsync(o, write: what != "list");
            try
            {
                PartitionDraft draft = PartitionDraft.Open(panel)
                    ?? throw new CliException(o.Words[2] + " has no partition table that can be shown or changed here");
                if (what == "list")
                {
                    ListPartitions(draft);
                    return;
                }

                string? whyNot = PartitionDraft.WhyNot(panel);
                if (whyNot != null)
                {
                    throw new CliException(whyNot);
                }

                DraftPartition partition = what == "add"
                    ? AddPartition(draft, o)
                    : draft.Find(o.Words[3]) ?? throw new CliException("there is no partition " + o.Words[3] + "; see: partition list");
                string name = draft.NameOf(partition);
                switch (what)
                {
                    case "remove":
                        draft.Remove(partition);
                        break;
                    case "format":
                        partition.Format = true;
                        break;
                    case "set" when o.Value("--size") is { } size:
                        draft.Resize(partition, SizeOf(size));
                        break;
                }

                if (what != "remove")
                {
                    ApplySettings(draft, partition, o);
                }

                if (o.Value("--size") != null && draft.HasOneSize(partition) && partition.Size != SizeOf(o.Value("--size")!))
                {
                    throw new CliException("a partition of this type is always " + draft.InUnit(partition.Size) + " " + draft.Unit);
                }

                if (o.Flags.Contains("--unformatted"))
                {
                    partition.Format = false;
                }

                WritePartitions(draft, o);
                _out.WriteLine(what switch { "add" => "added ", "remove" => "removed ", "format" => "formatted ", _ => "changed " } + (what == "add" ? draft.NameOf(partition) : name));
            }
            finally
            {
                target.Close(panel);
            }
        }

        private void ListPartitions(PartitionDraft draft)
        {
            _out.WriteLine(draft.Table.Name);
            foreach (DraftPiece piece in draft.Pieces())
            {
                string size = draft.InUnit(piece.Size).PadLeft(9) + " " + draft.Unit + "  ";
                if (piece.Partition == null)
                {
                    _out.WriteLine(size + (piece.IsFree ? "(free)" : "(in use by files that are in no partition)"));
                    continue;
                }

                List<string> settings = new List<string>();
                foreach (OptionDescription setting in draft.Table.Settings)
                {
                    if (setting.Id != draft.Table.NameSetting)
                    {
                        settings.Add(setting.Id + "=" + piece.Partition.Setting(setting.Id));
                    }
                }

                _out.WriteLine(size + draft.NameOf(piece.Partition) + "  " + string.Join(" ", settings) + (piece.Partition.HasFileSystem ? string.Empty : "  (not formatted)"));
            }

            if (draft.Table.WhyNotChangeable.Length > 0)
            {
                _out.WriteLine(draft.Table.WhyNotChangeable);
            }

            _out.WriteLine();
            _out.WriteLine("Settings of a partition:");
            WriteOptions(draft.Table.Settings);
            _out.WriteLine("When it is formatted:");
            WriteOptions(draft.Table.FormatOptions);
        }

        // Without --size the largest free piece is filled; with it, the first piece that is large enough is used.
        private static DraftPartition AddPartition(PartitionDraft draft, GlobalOptions o)
        {
            List<DraftPiece> free = draft.Pieces().Where(static p => p.IsFree).ToList();
            DraftPiece? largest = free.MaxBy(static p => p.Size);
            if (largest == null)
            {
                throw new CliException("there is no free room on the disk");
            }

            if (o.Value("--size") is not { } typed)
            {
                return draft.Add(largest, largest.Size);
            }

            long size = SizeOf(typed);
            DraftPiece piece = free.Find(p => p.Size >= size)
                ?? throw new CliException("the largest free piece is " + draft.InUnit(largest.Size) + " " + draft.Unit);
            return draft.Add(piece, size);
        }

        private static long SizeOf(string typed)
            => PartitionDraft.ParseSize(typed, "MB") ?? throw new CliException("--size is a number of MB, or a number with KB behind it, got '" + typed + "'", usage: true);

        private static void ApplySettings(PartitionDraft draft, DraftPartition partition, GlobalOptions o)
        {
            List<OptionDescription> known = new List<OptionDescription>(draft.Table.Settings);
            known.AddRange(draft.Table.FormatOptions);
            foreach (KeyValuePair<string, string> given in OptionValues(known, "a partition", o))
            {
                if (draft.Table.Settings.Any(s => s.Id == given.Key))
                {
                    draft.Set(partition, given.Key, given.Value);
                }
                else
                {
                    partition.FormatValues[given.Key] = given.Value;
                }
            }

            // A disk name that is given but never used would be lost without a word.
            if (partition.FormatValues.Count > 0 && !partition.Format)
            {
                throw new CliException(string.Join(", ", partition.FormatValues.Keys) + " is only used when the partition is formatted: partition format", usage: true);
            }
        }

        private void WritePartitions(PartitionDraft draft, GlobalOptions o)
        {
            if (!draft.IsChanged)
            {
                throw new CliException("nothing to change");
            }

            IReadOnlyList<string> problems = draft.Problems();
            if (problems.Count > 0)
            {
                throw new CliException(string.Join(Environment.NewLine, problems));
            }

            IReadOnlyList<string> lost = draft.LosesFiles();
            if (lost.Count > 0 && !o.Flags.Contains("--yes"))
            {
                throw new CliException("everything in " + string.Join(", ", lost) + " would be lost; add --yes to do it");
            }

            IReadOnlyList<string> moved = draft.MovesFiles();
            if (moved.Count > 0)
            {
                _out.WriteLine("moving " + string.Join(", ", moved) + " with their files to close the gap; do not stop this");
            }

            IReadOnlyList<string> renamed = draft.ChangesNames();
            for (int i = 0; i < renamed.Count; i++)
            {
                _out.WriteLine(renamed[i] + " gets another name, and the files stay in it: this disk names its partitions by their place");
            }

            IReadOnlyList<string> left = draft.Write();
            if (left.Count > 0)
            {
                _out.WriteLine("not formatted, because this kind of partition cannot be formatted here: " + string.Join(", ", left));
            }
        }
    }
}
