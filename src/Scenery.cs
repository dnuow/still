using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

partial class Still {
    Bitmap scenery;
    int skylineTint;
    bool landscape=true;
    // Static, seeded pixel scenery. Keep a small raster only while the start screen is visible.
    void PaintScenery(Rectangle bounds){
        if(!landscape){
            Shade(bounds,Rgb(0x212327),Rgb(0x101114));
            return;
        }
        int block=Math.Max(2,Math.Max((bounds.Width+579)/580,(bounds.Height+349)/350));
        int w=Math.Max(64,(bounds.Width+block-1)/block),h=Math.Max(56,(bounds.Height+block-1)/block);
        if(scenery==null||scenery.Width!=w||scenery.Height!=h||skylineTint!=signal.ToArgb()){
            if(scenery!=null)scenery.Dispose();
            skylineTint=signal.ToArgb();
            scenery=new Bitmap(w,h,PixelFormat.Format32bppRgb);
            DrawScenery(scenery,signal);
        }
        var state=g.Save();
        g.SetClip(bounds,CombineMode.Intersect);
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.InterpolationMode=InterpolationMode.NearestNeighbor;
        g.DrawImage(scenery,new Rectangle(bounds.X,bounds.Y,w*block,h*block),0,0,w,h,GraphicsUnit.Pixel);
        g.Restore(state);
    }
    static void DrawScenery(Bitmap canvas,Color tint){
        int w=canvas.Width,h=canvas.Height,shore=h*76/100;
        var rand=new Random(2805);
        Color night=Rgb(0x0c101a),horizon=Mix(Rgb(0x38435d),tint,36);
        using(var p=Graphics.FromImage(canvas))
        using(var pen=new Pen(night))
        using(var b=new SolidBrush(night)){
            for(int y=0;y<shore;y++){
                double f=(double)y/shore;
                pen.Color=Mix(night,horizon,(int)(100*f*f));
                p.DrawLine(pen,0,y,w,y);
            }
            for(int i=0;i<w*h/475;i++){
                int x=rand.Next(w),y=rand.Next(shore*3/4);
                b.Color=Mix(night,tint,rand.Next(18,72));
                if(i%26==0){
                    p.FillRectangle(b,x-1,y,3,1);p.FillRectangle(b,x,y-1,1,3);
                    b.Color=Mix(tint,Color.White,45);
                }
                p.FillRectangle(b,x,y,1,1);
            }
            var shoreLine=new int[w];
            for(int plane=0;plane<4;plane++){
                Color tree=Mix(Mix(night,tint,8),horizon,new[]{53,32,15,0}[plane]);
                pen.Color=tree;b.Color=tree;
                double jitter=0;
                for(int x=0;x<w;x++){
                    double u=x/(double)w,side=Math.Abs(2*u-1);
                    jitter=.91*jitter+(rand.NextDouble()-.5)*1.8;
                    double rise=side*(.22-.035*plane)+.037*Math.Sin(u*18+plane*4)+.014*Math.Cos(u*39+plane*7);
                    int y=Math.Min(shore-1,shore-(int)(h*(.17-.063*plane+rise)+jitter));
                    p.DrawLine(pen,x,y,x,shore);
                    if(plane==3)shoreLine[x]=y;
                    if(plane<2||rand.Next(4)!=0)continue;
                    int height=rand.Next(3,Math.Max(6,(int)(h*.09*side)));
                    Pine(pen,p,x,y,height,rand);
                }
            }
            for(int y=shore;y<h;y++){
                int dist=y-shore;
                Color water=Mix(Mix(Rgb(0x1d283a),tint,18),night,dist*88/(h-shore));
                pen.Color=water;
                p.DrawLine(pen,0,y,w,y);
                for(int x=0;x<w;){
                    int width=rand.Next(2,8);
                    int mirror=shore-shoreLine[x]+rand.Next(-2,3);
                    if(dist*2<mirror){
                        pen.Color=Mix(night,water,35);
                        p.DrawLine(pen,x,y,x+width,y);
                    }
                    x+=width;
                }
                for(int n=0;n<w/28;n++){
                    int x=rand.Next(w);
                    pen.Color=Mix(water,rand.Next(3)==0?tint:night,rand.Next(4,19));
                    p.DrawLine(pen,x,y,x+rand.Next(2,9),y);
                }
            }
            pen.Color=Rgb(0x0a0e15);
            for(int x=0;x<w;x++){
                double side=Math.Abs(2*x/(double)w-1);
                int y=shore+(int)(h*(.30-.28*side*side+.018*Math.Sin(x*.06)));
                if(y<h)p.DrawLine(pen,x,y,x,h);
                if(side>.60&&rand.Next(5)==0)
                    Pine(pen,p,x,y,(int)(h*(side-.59)*(.15+rand.NextDouble()*.62)),rand);
            }
        }
    }
    static void Pine(Pen pen,Graphics p,int x,int y,int height,Random random){
        p.DrawLine(pen,x,y,x,y-height);
        for(int i=2;i<height*9/10;i++){
            int radius=(int)(i*(.13+random.NextDouble()*.09)+.6);
            int row=y-height+i;
            p.DrawLine(pen,x-radius,row,x+radius,row);
        }
    }
}
