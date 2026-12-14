using System;
using System.IO;
using System.Net.Http;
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
            return Task.Run(async () =>
            {
                try
                {
                    string api = Program.mHomeUrl.Replace("https://github.com/", "https://api.github.com/repos/") + "/releases/latest";
                    string json;
                    using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
                    {
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("wumgr/" + Current); // required by the GitHub API, no user data
                        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                        json = await client.GetStringAsync(api);
                    }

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

        // as releases are named: 1.6 for 1.6.0, 1.6.1 for 1.6.1
        public static string Format(Version version)
        {
            return version.Build > 0 ? version.ToString(3) : version.ToString(2);
        }

        // compares major.minor.build, the revision is not used by releases
        public static bool IsNewer(Version latest)
        {
            Version current = Current;
            return new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0)) > new Version(current.Major, current.Minor, Math.Max(current.Build, 0));
        }
    }
}
