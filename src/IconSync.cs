using System;
using System.Drawing;
using System.IO;

partial class Still {
    Icon themedIcon;
    int iconColour,publishedColour;
    void UpdateIcon(){
        if(IsDisposed||Disposing)return;
        Color colour=accent;
        try{
            if(themedIcon==null||iconColour!=colour.ToArgb()){
                using(var stream=new MemoryStream(StripeIcon.Render(colour,false))){
                    var next=new Icon(stream,32,32);
                    var prior=themedIcon;
                    Icon=next;themedIcon=next;iconColour=colour.ToArgb();
                    if(prior!=null)prior.Dispose();
                }
            }
            if(settings||publishedColour==iconColour)return;
            string dir=test?data:AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            if(!test&&!String.Equals(dir,ShellIcon.InstallDir,StringComparison.OrdinalIgnoreCase))return;
            ShellIcon.Publish(Path.Combine(dir,"Still-stripes.ico"),colour,!test);
            publishedColour=iconColour;
        }catch(Exception){ /* Keep the embedded icon available if the shell is busy. */ }
    }
}
