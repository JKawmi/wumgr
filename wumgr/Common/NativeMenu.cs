using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The title bar (system) menu of a window only takes native menus. This builds a native copy of
// ToolStrip menu items and passes a click on the copy on to the original item.
class NativeMenu
{
    private const uint MF_STRING = 0x0000;
    private const uint MF_GRAYED = 0x0001;
    private const uint MF_CHECKED = 0x0008;
    private const uint MF_POPUP = 0x0010;
    private const uint MF_SEPARATOR = 0x0800;

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);
    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    private readonly int mFirstId;
    private int mNextId;
    private readonly Dictionary<int, ToolStripMenuItem> mCommands = new Dictionary<int, ToolStripMenuItem>();

    public IntPtr Handle { get; private set; }

    // command ids are handed out from firstId on, in steps of 16: the system uses the low four bits of WM_SYSCOMMAND
    public NativeMenu(int firstId)
    {
        mFirstId = firstId;
    }

    // replaces the native menu with a new copy of the items
    public IntPtr Build(ToolStripItemCollection items)
    {
        Destroy();
        mNextId = mFirstId;
        Handle = BuildPopup(items);
        return Handle;
    }

    private IntPtr BuildPopup(ToolStripItemCollection items)
    {
        IntPtr menu = CreatePopupMenu();
        foreach (ToolStripItem item in items)
        {
            if (item is ToolStripSeparator)
            {
                AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
                continue;
            }
            ToolStripMenuItem menuItem = item as ToolStripMenuItem;
            if (menuItem == null || !menuItem.Available)
                continue;

            uint flags = (menuItem.Checked ? MF_CHECKED : 0) | (menuItem.Enabled ? 0 : MF_GRAYED);
            if (menuItem.DropDownItems.Count > 0)
                AppendMenu(menu, MF_POPUP | flags, (UIntPtr)(ulong)BuildPopup(menuItem.DropDownItems).ToInt64(), menuItem.Text);
            else
            {
                int id = mNextId;
                mNextId += 16;
                mCommands[id] = menuItem;
                AppendMenu(menu, MF_STRING | flags, (UIntPtr)(uint)id, menuItem.Text);
            }
        }
        return menu;
    }

    // true when the command belongs to this menu; then the original item was clicked
    public bool Invoke(int id)
    {
        ToolStripMenuItem item;
        if (!mCommands.TryGetValue(id, out item))
            return false;
        item.PerformClick();
        return true;
    }

    // destroys the native menu, with its submenus; the caller has to take it out of the system menu first
    public void Destroy()
    {
        if (Handle != IntPtr.Zero)
            DestroyMenu(Handle);
        Handle = IntPtr.Zero;
        mCommands.Clear();
    }
}
