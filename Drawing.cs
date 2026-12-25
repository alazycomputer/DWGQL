// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

namespace QuickLook.Plugin.DWGQL
{
    // A saved PNG is only a first look. Never interpret embedded data as a path.
    internal sealed class Drawing
    {
        internal const long AutomaticLimit = 16L << 20, ManualLimit = 64L << 20;
        internal string Path;
        internal long Length;
        internal DateTime Modified;
        internal byte[] Thumbnail;
        internal BitmapImage Bitmap;

        internal static Drawing Inspect(string path)
        {
            var info = new FileInfo(path);
            var d = new Drawing { Path = path, Length = info.Length, Modified = info.LastWriteTimeUtc };
            using (var stream = d.Open())
            using (var reader = new BinaryReader(stream))
            {
                var header = reader.ReadBytes(4096);
                if (header.Length < 32 || header[0] != 'A' || header[1] != 'C' ||
                    !Int32.TryParse(Encoding.ASCII.GetString(header, 2, 4), out int version) || version < 1000)
                    throw new InvalidDataException("This file does not have a recognised DWG header.");
                for (int i=6; i<=header.Length-32; i++)
                {
                    if (header[i]!=137 || header[i+1]!=80 || header[i+2]!=78 || header[i+3]!=71 ||
                        header[i+4]!=13 || header[i+5]!=10 || header[i+6]!=26 || header[i+7]!=10) continue;
                    try
                    {
                        int width=Number(header,i+16), height=Number(header,i+20);
                        if (width<1 || height<1 || width>4096 || height>4096 || width*height>4194304) continue;
                        long end=i+8;
                        while(end+12<=stream.Length && end-i<2097152)
                        {
                            stream.Position=end;
                            int size=Number(reader.ReadBytes(4),0);
                            if (size<0 || size>2097152 || end+12+size>stream.Length || end+12+size-i>2097152) break;
                            end+=size+12;
                            if(reader.ReadUInt32()!=0x444e4549 || size!=0)continue;
                            stream.Position=i;
                            var bytes=reader.ReadBytes((int)(end-i));
                            var bitmap=new BitmapImage();
                            using(var src=new MemoryStream(bytes,false))
                            {
                                bitmap.BeginInit();
                                bitmap.CacheOption=BitmapCacheOption.OnLoad;
                                bitmap.StreamSource=src;
                                bitmap.EndInit();
                                bitmap.Freeze();
                            }
                            d.Thumbnail=bytes;
                            d.Bitmap=bitmap;
                            return d;
                        }
                    }
                    catch(Exception ex) when (!(ex is OutOfMemoryException)) { /* Ignore damaged thumbnails. */ }
                    break;
                }
            }
            return d;
        }
        private static int Number(byte[] b,int i) { return b[i]<<24 | b[i+1]<<16 | b[i+2]<<8 | b[i+3]; }
        internal FileStream Open()
        {
            var s=new FileStream(Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan);
            if(s.Length!=Length || File.GetLastWriteTimeUtc(Path)!=Modified)
            {
                s.Dispose();
                throw new IOException("Drawing changed. Reopen to refresh.");
            }
            return s;
        }
    }

    internal sealed class LocalFonts
    {
        internal static readonly Lazy<LocalFonts> Shared=new Lazy<LocalFonts>(()=>new LocalFonts());
        internal readonly Dictionary<string,string> Paths=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        internal readonly byte[] Manifest;
        private LocalFonts()
        {
            var serializer=new JavaScriptSerializer();
            var entries=serializer.Deserialize<Dictionary<string,object>[]>(File.ReadAllText(
                Path.Combine(DwgPreview.Assets,"fonts.json")));
            var fonts=new List<Dictionary<string,object>>();
            var dirs=new List<string>{Environment.GetFolderPath(Environment.SpecialFolder.Fonts)};
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Autodesk");
            try
            {
                if(Directory.Exists(root))
                    foreach(var dir in Directory.GetDirectories(root,"AutoCAD 20*"))
                        dirs.Add(Path.Combine(dir,"Fonts"));
            }
            catch (Exception) { /* The Windows fonts are sufficient to start. */ }
            foreach(var entry in entries)
            {
                string name=((string)entry["file"]).Replace(".woff",".ttf");
                if(name!=Path.GetFileName(name) || name.Contains(":")) continue;
                foreach(var dir in dirs)
                {
                    var file=Path.Combine(dir,name);
                    if(!File.Exists(file))continue;
                    entry["file"]=name;
                    Paths[name]=file;
                    fonts.Add(entry);
                    break;
                }
            }
            Manifest=Encoding.UTF8.GetBytes(serializer.Serialize(fonts));
        }
    }
}
