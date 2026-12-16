using System.Drawing;
using System.IO;
class Logo {
    static void Main(){
        var silver=Color.FromArgb(230,232,236);
        File.WriteAllBytes("Still.ico",StripeIcon.Render(silver,true));
        File.WriteAllBytes(@"bin\Still-logo.png",StripeIcon.Draw(256,silver));
    }
}
