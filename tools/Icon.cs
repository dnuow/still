using System.Drawing;
using System.IO;
class Logo {
    static void Main(){
        var sage=Color.FromArgb(189,197,155);
        File.WriteAllBytes("Still.ico",StripeIcon.Render(sage,true));
        File.WriteAllBytes(@"bin\Still-logo.png",StripeIcon.Draw(256,sage));
    }
}
