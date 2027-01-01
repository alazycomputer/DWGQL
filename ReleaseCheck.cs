// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QuickLook.Plugin.DWGQL
{
    // One small public metadata request shared by previews. No drawing context,
    // custom URLs, account credentials or downloaded executables.
    internal static class ReleaseCheck
    {
        internal const string Releases="https://github.com/alazycomputer/DWGQL/releases/latest";
        private const string Endpoint="https://api.github.com/repos/alazycomputer/DWGQL/releases/latest";
        private static readonly object Gate=new object();
        private static Task<Version> pending;
        private static DateTime retry;
        internal static readonly Version Installed=Version.Parse(typeof(ReleaseCheck).Assembly.GetName().Version.ToString(3));

        internal static Version Parse(string json)
        {
            try{
                var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
                if(data==null || !data.TryGetValue("draft",out var d) || !false.Equals(d) ||
                   !data.TryGetValue("prerelease",out var pre) || !false.Equals(pre) ||
                   !data.TryGetValue("tag_name",out var value) || !(value is string tag))return null;
                if(!Regex.IsMatch(tag,@"\A[vV]?[0-9]{1,9}\.[0-9]{1,9}\.[0-9]{1,9}\z"))return null;
                return Version.TryParse(tag.TrimStart('v','V'),out var version)?version:null;
            }catch(ArgumentException){return null;}
             catch(InvalidOperationException){return null;}
        }

        internal static Task<Version> Latest()
        {
            if(Environment.GetEnvironmentVariable("DWGQL_DISABLE_UPDATE_CHECK")=="1")
                return Task.FromResult<Version>(null);
            lock(Gate){
                if(pending==null || (pending.IsCompleted && DateTime.UtcNow>=retry))
                    pending=Task.Run(Fetch);
                return pending;
            }
        }

        private static async Task<Version> Fetch()
        {
            Version latest=null;
            try{
                using(var http=new HttpClient(new HttpClientHandler{
                    AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false
                })){
                    http.Timeout=TimeSpan.FromSeconds(6);
                    http.MaxResponseContentBufferSize=256*1024;
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("DWGQL-UpdateCheck");
                    latest=Parse(await http.GetStringAsync(Endpoint).ConfigureAwait(false));
                }
            }catch(Exception){ /* Offline previews still have the manual GitHub link. */ }
            lock(Gate)retry=DateTime.UtcNow.AddMinutes(latest==null?15:60);
            return latest;
        }
    }
}
