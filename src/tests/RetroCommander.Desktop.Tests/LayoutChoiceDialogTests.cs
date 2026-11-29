//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// The machine-choice window lists RetroIO's candidates for a disk several machines share, opens
// the disk with the one picked, keeps the choice, and shows RetroIO's refusal of a bad typed-in
// layout without closing.

using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using RetroCommander.Core.Services;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class LayoutChoiceDialogTests
    {
        private string _dir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "rc-layoutui-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, true);
        }

        [AvaloniaTest]
        public void EachCandidate_IsARow_AndThePickOpensTheDisk_AndIsKept()
        {
            string image = Blank("kaypro2");
            List<LayoutOffer> offers = LayoutChooser.Find(image);
            LayoutMemory memory = new LayoutMemory(Path.Combine(_dir, "layouts.json"));
            LayoutChoiceDialog dialog = new LayoutChoiceDialog(image, offers, LayoutChooser.CustomForms(), memory, readOnly: true);
            ListBox list = dialog.FindControl<ListBox>("LayoutList")!;

            Assert.That(list.Items.Count, Is.EqualTo(offers.Count));
            int last = offers.Count - 1;
            Assert.That((string)((ListBoxItem)list.Items[last]!).Content!, Does.Contain(offers[last].Candidate.Machine));

            list.SelectedIndex = last;
            dialog.OpenChoice();

            Assert.That(dialog.Panel, Is.Not.Null, dialog.FindControl<TextBlock>("StatusText")!.Text);
            dialog.Panel!.Dispose();
            Assert.That(memory.Get(image)!.LayoutId, Is.EqualTo(offers[last].Candidate.Id));
        }

        [AvaloniaTest]
        public void ATypedInLayoutRetroIORefuses_IsShown_AndNothingOpens()
        {
            string image = Blank("kaypro2");
            List<LayoutOffer> offers = LayoutChooser.Find(image);
            LayoutChoiceDialog dialog = new LayoutChoiceDialog(image, offers, LayoutChooser.CustomForms(), null, readOnly: true);
            Assert.That(offers[0].Provider.CustomLayoutOptions.Count, Is.GreaterThan(0), "RetroIO describes a typed-in layout");

            dialog.FindControl<CheckBox>("UseCustomCheck")!.IsChecked = true;
            // RetroIO's rule for this setting: a multiple of 4. The test names RetroIO's id; the
            // window does not.
            ((TextBox)dialog.CustomEditorFor("directory_entries")!).Text = "3";

            dialog.OpenChoice();

            Assert.That(dialog.Panel, Is.Null);
            Assert.That(dialog.FindControl<TextBlock>("StatusText")!.Text, Does.StartWith("Cannot open it that way"));
        }

        // No candidate: only the drivers' forms are shown, and a typed-in layout that matches the
        // disk opens it and is kept. The values are a Kaypro II's, as RetroIO's own test types them;
        // the test names them, the window does not.
        [AvaloniaTest]
        public void WithNoCandidate_TheTypedInLayout_OpensTheDisk_AndIsKept()
        {
            string image = Blank("kaypro2");
            List<CustomLayoutForm> forms = LayoutChooser.CustomForms();
            Assert.That(forms, Is.Not.Empty, "RetroIO offers a form for typing a layout in");
            LayoutMemory memory = new LayoutMemory(Path.Combine(_dir, "layouts.json"));
            LayoutChoiceDialog dialog = new LayoutChoiceDialog(image, new List<LayoutOffer>(), forms, memory, readOnly: true);

            Assert.That(dialog.FindControl<ListBox>("LayoutList")!.IsVisible, Is.False);
            Assert.That(dialog.FindControl<CheckBox>("UseCustomCheck")!.IsChecked, Is.True);

            Dictionary<string, string> kaypro = new()
            {
                ["sectors_per_track"] = "10", ["tracks"] = "40", ["reserved_tracks"] = "1",
                ["block_size"] = "1024", ["directory_entries"] = "64", ["skew"] = "1",
            };
            using (Dictionary<string, string>.Enumerator e = kaypro.GetEnumerator())
            {
                while (e.MoveNext())
                {
                    Set(dialog.CustomEditorFor(e.Current.Key), e.Current.Key, e.Current.Value);
                }
            }

            dialog.OpenChoice();

            Assert.That(dialog.Panel, Is.Not.Null, dialog.FindControl<TextBlock>("StatusText")!.Text);
            dialog.Panel!.Dispose();
            RememberedLayout kept = memory.Get(image)!;
            Assert.That(kept.LayoutId, Is.Null);
            Assert.That(kept.Custom!["directory_entries"], Is.EqualTo("64"));
            Assert.That(LayoutChooser.FindForm(forms, kept.FileSystemType), Is.Not.Null);
        }

        [Test]
        public void ChoiceWindowCode_NamesNoMachineOrFormat()
        {
            string dir = Path.GetDirectoryName(typeof(LayoutChoiceDialogTests).Assembly.Location)!;
            DirectoryInfo? d = new DirectoryInfo(dir);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "RetroCommander.Desktop", "LayoutChoiceDialog.axaml.cs")))
            {
                d = d.Parent;
            }

            Assert.That(d, Is.Not.Null, "the RetroCommander.Desktop source folder was not found above the test binary");
            string source = File.ReadAllText(Path.Combine(d!.FullName, "RetroCommander.Desktop", "LayoutChoiceDialog.axaml.cs"))
                + File.ReadAllText(Path.Combine(d.FullName, "RetroCommander.Desktop", "LayoutChoiceDialog.axaml"));
            string[] banned = { "cpm", "CPM", "CP/M", "kaypro", "Kaypro", "osborne", "tiki", "TIKI", "sector_size" };
            for (int i = 0; i < banned.Length; i++)
            {
                Assert.That(source, Does.Not.Contain(banned[i]), "the choice window names '" + banned[i] + "'");
            }
        }

        // Puts a value in an editor the way a user would: types it, or picks the list entry.
        private static void Set(Control? editor, string id, string value)
        {
            if (editor is TextBox box)
            {
                box.Text = value;
                return;
            }

            if (editor is ComboBox list)
            {
                for (int i = 0; i < list.Items.Count; i++)
                {
                    if ((list.Items[i] as ComboBoxItem)?.Tag as string == value)
                    {
                        list.SelectedIndex = i;
                        return;
                    }
                }

                Assert.Fail(id + " offers no " + value);
            }

            Assert.Fail(id + " has no editor");
        }

        private string Blank(string layoutId)
        {
            BlankImageChoice[] all = BlankImageCatalogue.List();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Layout.Id == layoutId)
                {
                    string path = Path.Combine(_dir, layoutId + all[i].Layout.Extension);
                    BlankImageCatalogue.Create(all[i], new Dictionary<string, string>(), path);
                    return path;
                }
            }

            Assert.Fail("RetroIO offers no blank disk " + layoutId);
            return string.Empty;
        }
    }
}
