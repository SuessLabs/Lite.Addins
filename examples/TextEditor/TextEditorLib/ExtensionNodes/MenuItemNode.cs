
using System;
using Lite.Addins;

namespace TextEditor
{
  [ExtensionNode ("MenuItem")]
  public class MenuItemNode: MenuNode
  {
    [NodeAttribute ("label")]
    string _label = null;

    [NodeAttribute ("icon")]
    string _icon = null;

    [NodeAttribute ("commandType")]
    string _commandType = null;

    internal static readonly Gtk.AccelGroup Accelerators = new Gtk.AccelGroup ();

    public override Gtk.MenuItem GetMenuItem ()
    {
      Gtk.MenuItem item;
      if (_icon != null)
      {
        var stock = Gtk.Stock.Lookup (_icon);
        item = new Gtk.MenuItem ();
        var row = new Gtk.Box (Gtk.Orientation.Horizontal, 6);
        var image = Gtk.Image.NewFromIconName (Lite.Addins.GtkWidgets.IconName (_icon), Gtk.IconSize.Menu);
        var label = new Gtk.AccelLabel (_label ?? stock.Label ?? _icon) {
          AccelWidget = item, UseUnderline = true, MnemonicWidget = item, Xalign = 0
        };
        row.PackStart (image, false, false, 0);
        row.PackStart (label, true, true, 0);
        item.Add (row);
        if (stock.Keyval != 0)
          item.AddAccelerator ("activate", Accelerators, stock.Keyval, stock.Modifier, Gtk.AccelFlags.Visible);
      }
      else
        item = new Gtk.MenuItem (_label);
      item.Activated += OnClicked;
      return item;
    }

    void OnClicked (object s, EventArgs a)
    {
      ICommand command = (ICommand) Addin.CreateInstance (_commandType);
      command.Run ();
    }
  }
}
