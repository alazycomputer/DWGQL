// SPDX-License-Identifier: GPL-3.0-or-later
// Standalone .NET Framework process. The installed plugin owns the CAD engine.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Forms.Integration;

internal static class Program
{
    // This adapter uses fields of the GPL QuickLook wrapper, so bind only to the tested release.
    private const string SupportedHash="86EA0715F4C4E314C2A4F2E1D084083AF861AA5138DE75E727AF02021E04BD3E";
    private static object Field(object target,string name)
    {
        return target.GetType().GetField(name, BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if(args.Length<2 || args.Length>3) throw new ArgumentException("Expected drawing path, encoded layout and optional canvas RGB.");
            var file=new FileInfo(args[0]);
            if(!file.Extension.Equals(".dwg",StringComparison.OrdinalIgnoreCase) || file.Length>64L*1024*1024)
                throw new IOException("Requires a DWG up to 64 MiB.");
            bool all=args[1]=="*";
            var layout=all?null:Encoding.UTF8.GetString(Convert.FromBase64String(args[1]));
            var bg=Color.FromArgb(255,Color.FromArgb(args.Length==3?Convert.ToInt32(args[2],16):0));
            bool dark=bg.GetBrightness()<0.5f;
            Console.OutputEncoding=new UTF8Encoding(false);
            var dll=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.CADImport\QuickLook.Plugin.CADImport.dll");
            using(var guard=File.OpenRead(dll))
            using(var hash=SHA256.Create())
            {
                if(BitConverter.ToString(hash.ComputeHash(guard)).Replace("-","")!=SupportedHash)
                    throw new InvalidOperationException("Unsupported CADImport build. Use MLightCAD.");
                var plugin=Assembly.LoadFrom(dll);
                var type=plugin.GetType("QuickLook.Plugin.CADImport.RenderPanel",true);
                dynamic panel=Activator.CreateInstance(type);
                using((IDisposable)panel)
                {
                    panel.SetTheme(dark);
                    panel.LoadCadFile(file.FullName);
                    var host=(WindowsFormsHost)Field((object)panel,"presenter");
                    var box=host.Child;
                    // Render to a real WinForms control without opening any top-level window.
                    host.Child=null;
                    box.Dock=DockStyle.None;
                    box.Size=new Size(1500,940);
                    box.Visible=true;
                    box.CreateControl();
                    dynamic imaging=Field((object)panel,"cadImaging");
                    dynamic cad=Field((object)imaging,"cadImage");
                    var names=new List<string>();
                    for(int i=0;i<cad.LayoutsCount;i++)names.Add(cad.Layouts[i].Name);
                    box.BackColor=bg;
                    cad.Painter.Settings.BackgroundColor=bg.ToArgb();
                    cad.Painter.Settings.DefaultColor=(dark?Color.White:Color.Black).ToArgb();
                    if(!all && !names.Exists(n=>string.Equals(n,layout,StringComparison.OrdinalIgnoreCase))){
                        // Let the standalone pane offer its own tabs even if the first requested tab is missing.
                        Console.WriteLine(new JavaScriptSerializer().Serialize(new {layouts=names,missing=true}));
                        return 0;
                    }
                    for(int i=0;i<names.Count;i++){
                        if(!all && !string.Equals(names[i],layout,StringComparison.OrdinalIgnoreCase))continue;
                        try{
                            if(cad.CurrentLayoutIndex!=i)cad.CurrentLayout=cad.Layouts[i];
                            Console.WriteLine(Snapshot((object)cad,box,names,bg));
                        }catch(Exception ex){
                            if(!all || ex is OutOfMemoryException)throw;
                            Console.WriteLine(new JavaScriptSerializer().Serialize(new {layout=names[i],error=ex.Message}));
                        }
                        if(!all)break;
                    }
                }
            }
            return 0;
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine(ex.GetBaseException().Message);
            return 1;
        }
    }

    private static string Snapshot(dynamic cad,Control box,List<string> names,Color bg)
    {
        // The wrapper caches a viewport before the control has its final size.
        // Recompute a floating-point aspect fit from the selected layout's extents.
        double w=cad.AbsWidth,h=cad.AbsHeight;
        double scale=0.94*Math.Min(box.Width/w,box.Height/h);
        if(!(scale>0) || double.IsInfinity(scale))throw new IOException("No drawing extents.");
        var rect=new RectangleF((float)((box.Width-w*scale)/2),(float)((box.Height-h*scale)/2),
            (float)(w*scale),(float)(h*scale));
        using(var bitmap=new Bitmap(box.Width,box.Height))
        using(var buffer=new MemoryStream())
        {
            using(var g=Graphics.FromImage(bitmap)){
                g.Clear(bg);
                cad.Draw(g,rect,(dynamic)box);
            }
            bool blank=IsBlank(bitmap,bg);
            bitmap.Save(buffer,ImageFormat.Png);
            var data=new {layout=(string)cad.CurrentLayout.Name,layouts=names,blank=blank,
                version=(string)cad.GetType().Assembly.GetName().Version.ToString(),
                xrefs=(int)cad.Converter.XRefs.Count,png=Convert.ToBase64String(buffer.ToArray())};
            return new JavaScriptSerializer{MaxJsonLength=16777216}.Serialize(data);
        }
    }

    private static bool IsBlank(Bitmap image,Color bg)
    {
        var pixels=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            int[] row=new int[image.Width];
            for(int y=0;y<image.Height;y++){
                System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(pixels.Scan0,y*pixels.Stride),row,0,row.Length);
                foreach(var p in row)if((p&0xffffff)!=(bg.ToArgb()&0xffffff))return false;
            }
            return true;
        }finally{image.UnlockBits(pixels);}
    }
}
