//
// AddinInstallDialog.cs
//
// Author:
//  Damian Suess
//  Lluis Sanchez Gual <lluis@novell.com>
//
// Copyright (c) 2026 Xeno Innovations, LLC (https://xenoinnovations.com)
// Copyright (c) 2011 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.

using System;
using System.Threading;
using System.Collections.Specialized;
using Gtk;

namespace Lite.Addins.GuiGtk3;

internal class InstallMonitor : IProgressStatus, IDisposable
{
  private Label _progressLabel;
  private ProgressBar _progressBar;
  private StringCollection _errors = new StringCollection();
  private StringCollection _warnings = new StringCollection();
  private bool _canceled;
  private bool _done;
  private string _mainOperation;

  public InstallMonitor(Label progressLabel, ProgressBar progressBar, string mainOperation)
  {
    _progressLabel = progressLabel;
    _progressBar = progressBar;
    _mainOperation = mainOperation;
  }

  public InstallMonitor()
  {
  }

  public void SetMessage(string msg)
  {
    _progressLabel?.Markup = "<b>" + GLib.Markup.EscapeText(_mainOperation) + "</b>\n" + GLib.Markup.EscapeText(msg);
    RunPendingEvents();
  }

  public void SetProgress(double progress)
  {
    _progressBar?.Fraction = progress;
    RunPendingEvents();
  }

  public void Log(string msg)
  {
    Console.WriteLine(msg);
  }

  public void ReportWarning(string message)
  {
    _warnings.Add(message);
  }

  public void ReportError(string message, Exception exception)
  {
    _errors.Add(message);
  }

  public bool IsCanceled => _canceled;

  public StringCollection Errors => _errors;

  public StringCollection Warnings => _warnings;

  public bool Success => _errors.Count == 0;

  public void Cancel()
  {
    _canceled = true;
  }

  public int LogLevel => 1;

  public void Dispose()
  {
    _done = true;
  }

  public void WaitForCompleted()
  {
    while (!_done)
    {
      RunPendingEvents();
      Thread.Sleep(50);
    }
  }

  private void RunPendingEvents()
  {
    while (Gtk.Application.EventsPending())
      Gtk.Application.RunIteration();
  }
}
