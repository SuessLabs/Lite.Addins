
using System;
using Lite.Addins;

namespace TextEditor
{
  public class ToolButtonNode: ToolbarNode
  {
    [NodeAttribute ("icon")]
    string _icon = null;

    [NodeAttribute ("commandType")]
    string _commandType = null;

    public override Gtk.ToolItem GetToolItem ()
    {
      Gtk.ToolButton but = new Gtk.ToolButton (_icon);
      but.Clicked += OnClicked;
      return but;
    }

    void OnClicked (object s, EventArgs a)
    {
      ICommand command = (ICommand) Addin.CreateInstance (_commandType);
      command.Run ();
    }
  }
}
