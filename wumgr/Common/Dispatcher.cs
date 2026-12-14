using System;
using System.Windows.Forms;

// Runs code on the thread that created it, in place of WPF's Dispatcher, which is not part of
// Windows Forms on .NET. Like that one it works through a hidden window, so it needs the
// creating thread to run a message loop (Application.Run).
public sealed class Dispatcher
{
    [ThreadStatic]
    private static Dispatcher sCurrent;

    private readonly Control mControl;

    private Dispatcher()
    {
        mControl = new Control();
        mControl.CreateControl();
        IntPtr handle = mControl.Handle; // the window has to exist on this thread
    }

    // the dispatcher of the calling thread, created on first use
    public static Dispatcher CurrentDispatcher
    {
        get
        {
            if (sCurrent == null)
                sCurrent = new Dispatcher();
            return sCurrent;
        }
    }

    // runs the action on the dispatcher's thread and waits for it; right away when already on it
    public void Invoke(Action action)
    {
        if (mControl.InvokeRequired)
            mControl.Invoke(action);
        else
            action();
    }

    // queues the action on the dispatcher's thread
    public void BeginInvoke(Action action)
    {
        mControl.BeginInvoke(action);
    }
}
