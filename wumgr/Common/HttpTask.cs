using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;


// downloads one file into a folder, reporting progress and the result on the thread that created the task
class HttpTask
{
    const int BUFFER_SIZE = 81920;

    // one client for all downloads, so connections to the same server are reused
    private static readonly HttpClient sClient = new HttpClient(new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(30),
        AutomaticDecompression = DecompressionMethods.None,
    })
    {
        Timeout = Timeout.InfiniteTimeSpan, // large updates take long; a stalled connection is caught by ReadTimeout below
    };
    internal static TimeSpan ReadTimeout = TimeSpan.FromMinutes(2); // settable for tests

    private Dispatcher mDispatcher;
    private CancellationTokenSource mCancel;
    private string mUrl;
    private string mDlPath;
    private string mDlName;
    private long mLength = -1;
    private long mOffset = -1;
    private bool Canceled = false;
    private DateTime lastTime;
    private int mOldPercent = -1;
    private long mLastProgress = 0; // Environment.TickCount64 of the last progress report

    public string DlPath { get { return mDlPath; } }
    public string DlName { get { return mDlName; } }

    public HttpTask(string Url, string DlPath, string DlName = null, bool Update = false)
    {
        mUrl = Url;
        mDlPath = DlPath;
        mDlName = DlName;
        mDispatcher = Dispatcher.CurrentDispatcher;
    }

    public bool Start()
    {
        Canceled = false;
        Uri uri;
        if (!Uri.TryCreate(mUrl, UriKind.Absolute, out uri))
        {
            Console.WriteLine("Invalid download url: {0}", mUrl);
            return false;
        }
        mCancel = new CancellationTokenSource();
        mOffset = 0;
        Task.Run(() => RunAsync(uri, mCancel.Token));
        return true;
    }

    public void Cancel()
    {
        Canceled = true;
        mCancel?.Cancel();
    }

    private async Task RunAsync(Uri uri, CancellationToken cancel)
    {
        int Success = 0;
        int ErrCode = 0;
        Exception Error = null;
        try
        {
            using (HttpResponseMessage response = await sClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancel))
            {
                Uri finalUri = response.RequestMessage?.RequestUri ?? uri; // after redirects
                Console.WriteLine("The server at {0} returned {1}", finalUri, response.StatusCode);

                if (mDlName == null)
                    mDlName = Path.GetFileName(finalUri.AbsolutePath);

                if (!response.IsSuccessStatusCode)
                {
                    // the server refused, but a file from an earlier download can still be used
                    if (File.Exists(mDlPath + @"\" + mDlName))
                        Success = 2;
                    else
                    {
                        ErrCode = -2;
                        Error = new HttpRequestException(string.Format("The server returned {0} {1}", (int)response.StatusCode, response.ReasonPhrase), null, response.StatusCode);
                    }
                }
                else
                {
                    mLength = response.Content.Headers.ContentLength ?? -1;
                    lastTime = response.Content.Headers.LastModified?.LocalDateTime ?? DateTime.Now;
                    string cdName = response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName;
                    if (!string.IsNullOrEmpty(cdName) && mDlName == Path.GetFileName(finalUri.AbsolutePath))
                        mDlName = Path.GetFileName(cdName.Trim('"'));

                    FileInfo testInfo = new FileInfo(mDlPath + @"\" + mDlName);
                    if (testInfo.Exists && testInfo.LastWriteTime == lastTime && testInfo.Length == mLength)
                        Success = 2; // already downloaded
                    else
                    {
                        if (!Directory.Exists(mDlPath))
                            Directory.CreateDirectory(mDlPath);
                        if (mDlName.Length == 0 || mDlName[0] == '?')
                            mDlName = GetNextTempFile(mDlPath, "Download");

                        ErrCode = -3; // from here on, a failure is a failed transfer
                        using (Stream input = await response.Content.ReadAsStreamAsync(cancel))
                        using (FileStream output = new FileStream(mDlPath + @"\" + mDlName + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None, BUFFER_SIZE, true))
                            await CopyAsync(input, output, cancel);
                        ErrCode = 0;
                        Success = 1;
                    }
                }
            }
        }
        catch (Exception e)
        {
            if (ErrCode == 0)
                ErrCode = -2;
            if (!Canceled)
            {
                Error = e;
                Console.WriteLine("Download exception: {0}", e.Message);
            }
        }

        mDispatcher.Invoke(new Action(() => {
            Finish(Success, ErrCode, Error);
        }));
    }

    private async Task CopyAsync(Stream input, Stream output, CancellationToken cancel)
    {
        byte[] buffer = new byte[BUFFER_SIZE];
        while (true)
        {
            int read;
            // each read gets its own time limit, so a connection that stops sending does not hang forever
            using (CancellationTokenSource readCancel = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                readCancel.CancelAfter(ReadTimeout);
                try
                {
                    read = await input.ReadAsync(buffer, 0, buffer.Length, readCancel.Token);
                }
                catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
                {
                    throw new TimeoutException("The server stopped sending data");
                }
            }
            if (read == 0)
                return;

            await output.WriteAsync(buffer, 0, read, cancel);
            mOffset += read;

            // reported when the percent changes, and at least every 250 ms for the download speed
            int Percent = mLength > 0 ? (int)(100 * mOffset / mLength) : -1;
            long now = Environment.TickCount64;
            if (Percent != mOldPercent || now - mLastProgress >= 250)
            {
                mOldPercent = Percent;
                mLastProgress = now;
                long bytes = mOffset, length = mLength;
                // waits for the window, so no progress arrives after Finished (UpdateDownloader clears its list there)
                mDispatcher.Invoke(new Action(() => {
                    Progress?.Invoke(this, new ProgressEventArgs(Percent, bytes, length));
                }));
            }
        }
    }

    private void Finish(int Success, int ErrCode, Exception Error = null)
    {
        mCancel?.Dispose();
        mCancel = null;

        if (Success == 1)
        {
            try
            {
                if (File.Exists(mDlPath + @"\" + mDlName))
                    File.Delete(mDlPath + @"\" + mDlName);
                File.Move(mDlPath + @"\" + mDlName + ".tmp", mDlPath + @"\" + mDlName);
            }
            catch
            {
                AppLog.Line("Failed to rename download {0}", mDlPath + @"\" + mDlName + ".tmp");
                mDlName += ".tmp";
            }

            try { File.SetLastWriteTime(mDlPath + @"\" + mDlName, lastTime); } catch { } // set last mod time
        }
        else if (Success == 2)
        {
            AppLog.Line("File already downloaded {0}", mDlPath + @"\" + mDlName);
        }
        else
        {
            try { File.Delete(mDlPath + @"\" + mDlName + ".tmp"); } catch { } // delete partial file
            AppLog.Line("Failed to download file {0}", mDlPath + @"\" + mDlName);
        }

        Finished?.Invoke(this, new FinishedEventArgs(Success > 0 ? 0 : Canceled ? -1 : ErrCode, Error));
    }

    static public string GetNextTempFile(string path, string baseName)
    {
        for (int i = 0; i < 10000; i++)
        {
            if (!File.Exists(path + @"\" + baseName + "_" + i + ".tmp"))
                return baseName + "_" + i;
        }
        return baseName;
    }

    public class FinishedEventArgs : EventArgs
    {
        public FinishedEventArgs(int ErrCode = 0, Exception Error = null)
        {
            this.ErrCode = ErrCode;
            this.Error = Error;
        }
        public string GetError()
        {
            if (Error != null)
                return Error.ToString();
            switch(ErrCode)
            {
                case 0: return "Ok";
                case -1: return "Canceled";
                default: return ErrCode.ToString();
            }
        }
        public bool Success { get { return ErrCode == 0; } }
        public bool Cancelled { get { return ErrCode == -1; } }

        public int ErrCode = 0;
        public Exception Error = null;
    }
    public event EventHandler<FinishedEventArgs> Finished;

    public class ProgressEventArgs : EventArgs
    {
        public ProgressEventArgs(int Percent, long Bytes = -1, long Length = -1)
        {
            this.Percent = Percent;
            this.Bytes = Bytes;
            this.Length = Length;
        }
        public int Percent = 0;
        public long Bytes = -1; // downloaded so far, of this file
        public long Length = -1; // the file's size, -1 when the server did not send it
    }
    public event EventHandler<ProgressEventArgs> Progress;
}
