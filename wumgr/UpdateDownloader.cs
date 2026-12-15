using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace wumgr
{
    class UpdateDownloader
    {
        public struct Task {
            public string Url;
            public string Path;
            public string FileName;
            public bool Failed;
            public string KB;
        }

        private List<Task> mDownloads = null;
        private List<MsUpdate> mUpdates = null;
        private int mCurrentTask = 0;
        private bool Canceled = false;
        private HttpTask mCurTask = null;
        private string mInfo = "";
        private long mDoneBytes = 0; // the files downloaded before the current one, for the progress
        private long mLastBytes = 0; // of the current file

        public UpdateDownloader()
        {
        }

        public bool Download(List<Task> Downloads, List<MsUpdate> Updates = null)
        {
            if (mDownloads != null)
                return false;

            Canceled = false;
            mDownloads = Downloads;
            mCurrentTask = 0;
            mInfo = "";
            mDoneBytes = 0;
            mUpdates = Updates;

            DownloadNextFile();
            return true;
        }

        public bool IsBusy()
        {
            return (mDownloads != null);
        }

        public void CancelOperations()
        {
            if(mCurTask != null)
                mCurTask.Cancel();
        }

        private void DownloadNextFile()
        {
            while (!Canceled && mDownloads.Count > mCurrentTask)
            {
                Task Download = mDownloads[mCurrentTask];

                if (mUpdates != null)
                {
                    foreach (MsUpdate update in mUpdates)
                    {
                        if (update.KB.Equals(Download.KB))
                        {
                            mInfo = update.Title;
                            break;
                        }
                    }
                }

                mCurTask = new HttpTask(Download.Url, Download.Path, Download.FileName, true); // todo update flag
                mCurTask.Progress += OnProgress;
                mCurTask.Finished += OnFinished;
                if (mCurTask.Start())
                    return;
                // Failed to start this task lets try another one
                mCurrentTask++;
            }

            FinishedEventArgs args = new FinishedEventArgs();
            args.Downloads = mDownloads;
            mDownloads = null;
            args.Updates = mUpdates;
            mUpdates = null;
            Finished?.Invoke(this, args);
        }

        void OnProgress(object sender, HttpTask.ProgressEventArgs args)
        {
WuAgent.ProgressArgs progress = new WuAgent.ProgressArgs(mDownloads.Count, mDownloads.Count == 0 ? 0 : (100 * mCurrentTask + args.Percent) / mDownloads.Count, mCurrentTask + 1, args.Percent, mInfo);
            if (args.Bytes >= 0)
            {
                // the bytes count on over all files, for the speed; the total is known only for a single file
                progress.Bytes = mDoneBytes + args.Bytes;
                if (mDownloads.Count == 1)
                    progress.BytesTotal = args.Length;
                mLastBytes = args.Bytes;
            }
            Progress?.Invoke(this, progress);
        }

        void OnFinished(object sender, HttpTask.FinishedEventArgs args)
        {
            if (!args.Cancelled)
            {
                Task Download = mDownloads[mCurrentTask];
                if (!args.Success)
                {
                    // a refused link, e.g. an expired one for a driver, gets a hint instead of the exception text
                    HttpRequestException refused = args.Error as HttpRequestException;
                    if (refused != null && (refused.StatusCode == HttpStatusCode.Forbidden || refused.StatusCode == HttpStatusCode.NotFound || refused.StatusCode == HttpStatusCode.Gone))
                        AppLog.Line(Translate.fmt("msg_dl_refused", (int)refused.StatusCode));
                    else
                        AppLog.Line("Download failed: {0}", args.GetError());
                    if (mCurTask.DlName != null && File.Exists(mCurTask.DlPath + @"\" + mCurTask.DlName))
                        AppLog.Line("An older version is present and will be used.");
                    else
                        Download.Failed = true;
                }

                mDoneBytes += mLastBytes;
                mLastBytes = 0;
                Download.FileName = mCurTask.DlName;
                mDownloads[mCurrentTask] = Download;
                mCurTask = null;

                mCurrentTask++;
            }
            else
                Canceled = true;
            DownloadNextFile();
        }

        public class FinishedEventArgs : EventArgs
        {
            public List<Task> Downloads;
            public List<MsUpdate> Updates;
            public bool Success
            {
                get {
                    foreach (Task task in Downloads)
                    {
                        if (task.Failed)
                            return false;
                    }
                    return true;
                }
            }
        }
        public event EventHandler<FinishedEventArgs> Finished;

        public event EventHandler<WuAgent.ProgressArgs> Progress;
    }
}
