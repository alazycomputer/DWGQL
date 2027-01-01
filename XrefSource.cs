// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace QuickLook.Plugin.DWGQL
{
    // One capability per preview. No search paths, directory enumeration or
    // absolute filenames supplied by the DWG are used to locate attachments.
    internal sealed class XrefSource
    {
        private const long MiB=1024*1024;
        private readonly string root,original;
        private int attempts;
        private long remaining=24*MiB;
        internal readonly string Folder;
        private static readonly Regex Device=new Regex(
            @"^(?:con|prn|aux|nul|com[1-9¹²³]|lpt[1-9¹²³]|conin\$|conout\$) *(?:\.|$)",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

        internal XrefSource(string file,string project)
        {
            original=Path.GetFullPath(file);
            string parent=Path.GetDirectoryName(original);
            root=Path.GetFullPath(project??parent).TrimEnd('\\')+"\\";
            if(!original.StartsWith(root,StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a folder containing this drawing.");
            Folder=(parent+"\\").Substring(root.Length).Trim('\\').Replace('\\','/');
        }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle,StringBuilder name,uint length,uint flags);

        internal FileStream Open(string relative)
        {
            if(++attempts>8 || remaining<=0 || relative.Length>1024 ||
               !relative.EndsWith(".dwg",StringComparison.OrdinalIgnoreCase) ||
               root.Length<3 || root[1]!=':' || new DriveInfo(root.Substring(0,3)).DriveType!=DriveType.Fixed)
                return null;
            // Reject junctions and cloud placeholders, including ancestors.
            string path=root.Substring(0,3);
            var parts=(root.Substring(3).Replace('\\','/')+relative).Split('/');
            foreach(string part in parts){
                if(part.Length==0 || part.EndsWith(".",StringComparison.Ordinal) ||
                   part.EndsWith(" ",StringComparison.Ordinal) || part.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                   Device.IsMatch(part))return null;
                path=Path.Combine(path,part);
                var attrs=File.GetAttributes(path);
                if((attrs&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Device))!=0)return null;
            }
            if(path.Equals(original,StringComparison.OrdinalIgnoreCase))return null;
            var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
            try{
                var name=new StringBuilder(4096);
                var count=GetFinalPathNameByHandle(s.SafeFileHandle,name,(uint)name.Capacity,0);
                if(count>0 && count<name.Capacity && name.ToString().Equals(@"\\?\"+path,StringComparison.OrdinalIgnoreCase)
                    && s.Length>=32 && s.Length<=Math.Min(16*MiB,remaining)){
                    var header=new byte[6];
                    if(s.Read(header,0,6)==6 && Regex.IsMatch(Encoding.ASCII.GetString(header),@"^AC[0-9]{4}$")){
                        s.Position=0;
                        remaining-=s.Length;
                        return s;
                    }
                }
            }catch{ s.Dispose();throw; }
            s.Dispose();
            return null;
        }
    }
}
