//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
// RetroCommander - Dual-pane file manager for retro disk images
//

// The copy window for a copy out of a file system that stores text with parity: the box starts in
// the state it is given (the user's last choice), Copy closes with the box's state, Cancel with
// null; and the status bar shows RetroIO's parity note.

using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NUnit.Framework;
using RetroCommander.Core.Abstractions;

namespace RetroCommander.Desktop.Tests
{
    [TestFixture]
    public class CopyOutDialogTests
    {
        [AvaloniaTest]
        public void TheBox_StartsInTheGivenState_AndIsLabelledForTheUser()
        {
            CopyOutDialog off = new CopyOutDialog("A:SYMB", "/host", stripParity: false);
            CopyOutDialog on = new CopyOutDialog("A:SYMB", "/host", stripParity: true);

            Assert.That(off.StripParityCheck.IsChecked, Is.False);
            Assert.That(on.StripParityCheck.IsChecked, Is.True);
            Assert.That(off.StripParityCheck.Content, Is.EqualTo("Strip parity from text files (readable on the PC)"));
        }

        [AvaloniaTest]
        public void Copy_ClosesWithTheTickedBox()
        {
            Window owner = new Window();
            owner.Show();
            CopyOutDialog dialog = new CopyOutDialog("2 items", "/host", stripParity: false);
            Task<bool?> shown = dialog.ShowDialog<bool?>(owner);

            dialog.StripParityCheck.IsChecked = true;
            dialog.CopyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            Assert.That(shown.IsCompleted, Is.True);
            Assert.That(shown.Result, Is.True);
            owner.Close();
        }

        [AvaloniaTest]
        public void Cancel_ClosesWithNull()
        {
            Window owner = new Window();
            owner.Show();
            CopyOutDialog dialog = new CopyOutDialog("A:SYMB", "/host", stripParity: true);
            Task<bool?> shown = dialog.ShowDialog<bool?>(owner);

            dialog.CancelButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            Assert.That(shown.IsCompleted, Is.True);
            Assert.That(shown.Result, Is.Null);
            owner.Close();
        }

        [Test]
        public void FormatBatchStatus_SeveralFailed_GivesTheFirstReasonWithItsFile()
        {
            BatchOperationResult result = new BatchOperationResult { SucceededCount = 1 };
            result.FailedNames.Add("A.DAT");
            result.ErrorMessages.Add("the disk is full");
            result.FailedNames.Add("B.DAT");
            result.ErrorMessages.Add("the name is too long");

            string text = MainWindow.FormatBatchStatus("Copied", result, Array.Empty<IFileSystemEntry>());

            Assert.That(text, Is.EqualTo("\u26A0 Copied 1 of 3 (2 failed: A.DAT, B.DAT). A.DAT: the disk is full"));
        }

        [Test]
        public void TheParityNote_IsShownInTheStatus()
        {
            BatchOperationResult none = new BatchOperationResult();
            BatchOperationResult one = new BatchOperationResult();
            one.ParityNotes.Add("Not every byte of /X:DATA has even parity");
            BatchOperationResult two = new BatchOperationResult();
            two.ParityNotes.Add("first");
            two.ParityNotes.Add("second");

            Assert.That(MainWindow.FormatParityNotes(none), Is.Empty);
            Assert.That(MainWindow.FormatParityNotes(one), Does.Contain("/X:DATA"));
            Assert.That(MainWindow.FormatParityNotes(two), Does.Contain("2 files").And.Contain("first"));
        }
    }
}
