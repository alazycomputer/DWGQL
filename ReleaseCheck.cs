// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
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
        private static bool manualPending;
        private static int generation;
        internal static string Status { get; private set; } = "View the latest release";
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
            {
                Status="Automatic checks disabled";
                return Task.FromResult<Version>(null);
            }
            return Check(false);
        }

        internal static Task<Version> Refresh() => Check(true);

        private static Task<Version> Check(bool manual)
        {
            lock(Gate){
                // A click supersedes an automatic request, even one still in flight.
                // Concurrent clicks share the same fresh request.
                if(pending!=null && (pending.IsCompleted
                    ? !manual && DateTime.UtcNow<retry
                    : !manual || manualPending))return pending;
                manualPending=manual;
                int requestId=++generation;
                pending=Task.Run(()=>Fetch(requestId));
                return pending;
            }
        }

        private static Version Fetch(int requestId)
        {
            Version latest=null;
            string status="Update check unavailable";
            object request=null;
            try{
                // Keep TLS settings scoped to this WinHTTP request. QuickLook and
                // other plugins share the process-wide .NET networking settings.
                // Give every actual fetch a fresh URL, including retries after publication.
                var type=Type.GetTypeFromProgID("WinHttp.WinHttpRequest.5.1",true);
                request=Activator.CreateInstance(type);
                object Call(string name,params object[] args) =>
                    type.InvokeMember(name,BindingFlags.InvokeMethod,null,request,args);
                void Option(int id,object value) =>
                    type.InvokeMember("Option",BindingFlags.PutDispProperty,null,request,new object[]{id,value});
                object Read(string name) =>
                    type.InvokeMember(name,BindingFlags.GetProperty,null,request,null);

                Call("SetTimeouts",2500,3000,3000,5000);
                Call("Open","GET",Endpoint+"?check="+DateTime.UtcNow.Ticks,false);
                Call("SetAutoLogonPolicy",2); // Never send Windows credentials.
                Option(6,false);             // EnableRedirects
                Option(9,0x800);             // SecureProtocols: TLS 1.2
                Call("SetRequestHeader","User-Agent","DWGQL-UpdateCheck");
                Call("SetRequestHeader","Cache-Control","no-cache");
                Call("Send");
                var code=Convert.ToInt32(Read("Status"));
                if(code==200){
                    var json=Read("ResponseText") as string;
                    if(json!=null&&json.Length<=256*1024)latest=Parse(json);
                    if(latest==null)status="Unrecognized release metadata";
                }else status="Update check unavailable (HTTP "+code+")";
            }catch(Exception ex){
                status="Update check unavailable ("+ex.GetBaseException().HResult.ToString("X8")+")";
            }finally{
                if(request!=null && Marshal.IsComObject(request))Marshal.ReleaseComObject(request);
            }
            lock(Gate){
                if(requestId==generation){
                    Status=latest==null?status:"View the latest release";
                    // A build can be installed before its release goes live.
                    retry=DateTime.UtcNow.AddMinutes(latest==null?5:latest<Installed?1:15);
                }
            }
            return latest;
        }
    }
}
