using System;
using wumgr;
using System.Collections.Generic;

// the text under the status of a download: "340.00 MB of 1.20 GB" and "5.30 MB/s, about 3 min left";
// the speed is averaged over the last 5 seconds, so it does not jump with every report
public class TransferMeter
{
    const long Window = 5000; // ms

    // (time in ms, bytes downloaded by then)
    private Queue<KeyValuePair<long, long>> mSamples = new Queue<KeyValuePair<long, long>>();
    private long mLastBytes = -1;

    public void Reset()
    {
        mSamples.Clear();
        mLastBytes = -1;
    }

    // bytes: downloaded so far, -1 when not known; total: -1 when not known; now: a time in ms, e.g. Environment.TickCount64
    public string Format(long bytes, long total, long now)
    {
        if (bytes < 0)
        {
            Reset();
            return "";
        }

        // a new download starts counting at 0 again
        if (bytes < mLastBytes)
            mSamples.Clear();
        mLastBytes = bytes;
        mSamples.Enqueue(new KeyValuePair<long, long>(now, bytes));
        while (mSamples.Count > 2 && now - mSamples.Peek().Key > Window)
            mSamples.Dequeue();

        string text = total > 0 ? Translate.fmt("lbl_prog_of", Size(bytes), Size(total)) : Size(bytes);

        KeyValuePair<long, long> first = mSamples.Peek();
        long ms = now - first.Key;
        if (ms >= 1000) // a speed from less than a second is mostly noise
        {
            double speed = (bytes - first.Value) * 1000.0 / ms;
            text += "\r\n" + Translate.fmt("lbl_prog_speed", Size((long)speed));
            if (total > bytes && speed > 0)
                text += ", " + Translate.fmt("lbl_prog_left", Duration((total - bytes) / speed));
        }
        return text;
    }

    public static string Size(long bytes)
    {
        return bytes > 0 ? FileOps.FormatSize(bytes) : "0 B";
    }

    public static string Duration(double seconds)
    {
        if (seconds < 60)
            return Translate.fmt("lbl_time_s", Math.Max(1, (int)Math.Ceiling(seconds)));
        int minutes = (int)Math.Ceiling(seconds / 60);
        if (minutes < 60)
            return Translate.fmt("lbl_time_min", minutes);
        return Translate.fmt("lbl_time_h", minutes / 60, minutes % 60);
    }
}
