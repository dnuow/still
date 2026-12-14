using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Microsoft.Win32;

partial class Still {
    Bitmap scenery;
    int skylineTint;
    bool skyWasBlue;
    string skyMode="sync";
    bool stockDesktop;
    bool LogoOnly {get{return artSource=="-"||(artSource==""&&stockDesktop);}}
    Color SkyColour {get{return skyMode=="blue"||(stockDesktop&&On("sync"))?Rgb(0x82bfff):signal;}}

    static bool WindowsDefault(string path){
        if(String.IsNullOrWhiteSpace(path))return true;
        string web=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Web");
        string full=Environment.ExpandEnvironmentVariables(path).Replace('/','\\');
        return String.Equals(full,Path.Combine(web,@"Wallpaper\Windows\img0.jpg"),StringComparison.OrdinalIgnoreCase)
            ||full.StartsWith(Path.Combine(web,@"4K\Wallpaper\Windows\img0_"),StringComparison.OrdinalIgnoreCase)
            ||String.Equals(full,Path.Combine(web,@"Wallpaper\Windows\img19.jpg"),StringComparison.OrdinalIgnoreCase);
    }
    void DetectDesktop(){
        if(test)return;
        try{
            string path=Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","Wallpaper",null) as string;
            stockDesktop=(path!=null&&WindowsDefault(path))||!File.Exists(wallPath);
        }catch(Exception){stockDesktop=!File.Exists(wallPath);}
    }
    void PaintScenery(Rectangle bounds){
        if(skyMode=="plain"||busy){Shade(bounds,Rgb(0x212327),Rgb(0x101114));return;}
        var tint=SkyColour;
        int key=tint.ToArgb();
        bool blue=skyMode=="blue"||(stockDesktop&&On("sync"));
        if(skylineTint!=key||blue!=skyWasBlue){
            skyWasBlue=blue;
            if(scenery!=null){scenery.Dispose();scenery=null;}
            skylineTint=key;
            try{
                using(var sky=Image.FromFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Still-sky.jpg"))){
                    scenery=new Bitmap(sky.Width,sky.Height,PixelFormat.Format32bppRgb);
                    using(var p=Graphics.FromImage(scenery))
                    using(var attr=new ImageAttributes()){
                        // Retain some of the painted sky's original colour in the shadows.
                        float original=blue?.54f:.10f;
                        float r=blue?0:tint.R/255f*.56f,b=blue?0:tint.B/255f*.56f,gr=blue?0:tint.G/255f*.56f;
                        attr.SetColorMatrix(new ColorMatrix(new[]{
                            new[]{original+.24f*r,.24f*gr,.24f*b,0,0},
                            new[]{.62f*r,original+.62f*gr,.62f*b,0,0},
                            new[]{.14f*r,.14f*gr,original+.14f*b,0,0},
                            new[]{0f,0f,0f,1f,0f},new[]{.02f,.032f,.055f,0f,1f}
                        }));
                        p.DrawImage(sky,new Rectangle(Point.Empty,sky.Size),0,0,sky.Width,sky.Height,GraphicsUnit.Pixel,attr);
                        using(var fade=new LinearGradientBrush(new Rectangle(Point.Empty,sky.Size),Color.FromArgb(16,ink),Color.FromArgb(132,ink),90f))
                            p.FillRectangle(fade,0,0,sky.Width,sky.Height);
                    }
                }
            }catch(Exception){if(scenery!=null)scenery.Dispose();scenery=null;}
        }
        if(scenery==null){Shade(bounds,Mix(ink,tint,31),ink);return;}
        double z=Math.Max(bounds.Width/(double)scenery.Width,bounds.Height/(double)scenery.Height);
        int w=(int)Math.Ceiling(scenery.Width*z),h=(int)Math.Ceiling(scenery.Height*z);
        var state=g.Save();
        g.SetClip(bounds,CombineMode.Intersect);
        g.InterpolationMode=InterpolationMode.Bilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(scenery,new Rectangle(bounds.X+(bounds.Width-w)/2,bounds.Y+(bounds.Height-h)/2,w,h));
        g.Restore(state);
    }
}
