// SPDX-License-Identifier: Apache-2.0
using Gtk;

namespace Lite.Addins;

internal static class GtkWidgets
{
  internal static Requisition PreferredSize(Widget widget)
  {
    widget.GetPreferredSize(out _, out var natural);
    return natural;
  }

  internal static Gdk.RGBA ThemeColor(Widget widget, string name)
  {
    var style = widget.StyleContext;
    return style.LookupColor(name, out var color) ? color : style.GetColor(StateFlags.Normal);
  }

  // Attach styles to individual widgets so the host application is unaffected.
  internal static void Background(Widget widget, string color)
  {
    var context = widget.StyleContext;
    const string marker = "lite-addins-background";
    if (context.HasClass(marker))
      return;

    using var provider = new CssProvider();
    provider.LoadFromData("." + marker + " { background-color: " + color + "; }");
    context.AddProvider(provider, 600);
    context.AddClass(marker);
  }

  // Older add-in manifests supply stock IDs. Accept theme names as well.
  internal static string IconName(string id) => id switch
  {
    "gtk-new" => "document-new",
    "gtk-open" => "document-open",
    "gtk-save" => "document-save",
    "gtk-quit" => "application-exit",
    "gtk-cut" => "edit-cut",
    "gtk-copy" => "edit-copy",
    "gtk-paste" => "edit-paste",
    "gtk-execute" => "system-run",
    "gtk-close" => "window-close",
    "gtk-find" => "edit-find",
    "gtk-clear" => "edit-clear",
    "gtk-missing-image" => "image-missing",
    "gtk-dialog-error" => "dialog-error",
    "gtk-dialog-warning" => "dialog-warning",
    "gtk-refresh" => "view-refresh",
    _ => id
  };
}
