using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace wumgr
{
    // asks GitHub for the latest release of this fork; only used when the user turned it on
    static class VersionCheck
    {
        public class Result
        {
            public Version Version;
            public string Url;
        }

        public static Version Current { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        // the latest release, or null when it could not be determined; runs off the UI thread
        public static Task<Result> GetLatestAsync()
        {
            return Task.Run(() =>
            {
                try
                {
                    string api = Program.mHomeUrl.Replace("https://github.com/", "https://api.github.com/repos/") + "/releases/latest";
                    HttpWebRequest request = (HttpWebRequest)WebRequest.Create(api);
                    request.UserAgent = "wumgr/" + Current; // required by the GitHub API, no user data
                    request.Accept = "application/vnd.github+json";
                    request.Timeout = 15000;

                    string json;
                    using (WebResponse response = request.GetResponse())
                    using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                        json = reader.ReadToEnd();

                    Match tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)\"");
                    Match url = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/tag/[^\"]+)\"");
                    Version version;
                    if (!tag.Success || !Version.TryParse(tag.Groups[1].Value, out version))
                        return null;
                    return new Result { Version = version, Url = url.Success ? url.Groups[1].Value : Program.mHomeUrl + "/releases" };
                }
                catch (Exception err)
                {
                    AppLog.Line("Checking for a new version failed: {0}", err.Message);
                    return null;
                }
            });
        }

        // compares major.minor.build, the revision is not used by releases
        public static bool IsNewer(Version latest)
        {
            Version current = Current;
            return new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0)) > new Version(current.Major, current.Minor, Math.Max(current.Build, 0));
        }
    }
}
