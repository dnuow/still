using System;
using System.IO;
using System.Drawing;

internal static class DesktopAccent {
    internal static string Sample(string file) {
        var bins = new double[36];
        using (var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using (var original=Image.FromStream(s))
        using (var thumb=new Bitmap(original,68,42)) {
            for(int y=0;y<42;y++) for(int x=0;x<68;x++) {
                Color c=thumb.GetPixel(x,y);
                double l=c.GetBrightness(), a=c.GetSaturation();
                if(l<.08||l>.94||a<.07)continue;
                int slot=(int)Math.Round(c.GetHue()/10);
                double w=Math.Pow(a*(1-Math.Abs(2*l-1)),.85);
                for(int i=-2;i<=2;i++) bins[(slot+36+i)%36]+=w*(i==0?1:Math.Abs(i)==1?.72:.28);
            }
        }
        int h=0;
        for(int i=1;i<36;i++) if(bins[i]>bins[h])h=i;
        if(bins[h]<9 || (h>=5&&h<=9))return "#bdc59b";
        double v=h/6.0;
        int x2=(int)Math.Round(52*(1-Math.Abs(v%2-1)));
        int[][] parts={new[]{52,x2,0},new[]{x2,52,0},new[]{0,52,x2},new[]{0,x2,52},new[]{x2,0,52},new[]{52,0,x2}};
        int[] t=parts[h/6];
        return String.Format("#{0:x2}{1:x2}{2:x2}",164+t[0],164+t[1],164+t[2]);
    }
}
