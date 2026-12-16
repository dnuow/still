using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Still {
    int? PickColour(int start){
        using(var picker=new ColourPicker(this,Rgb(start)))
            return picker.ShowDialog(this)==DialogResult.OK?picker.value.ToArgb()&0xffffff:(int?)null;
    }

    sealed class ColourPicker:WorkflowDialog {
        readonly Still owner;
        readonly Rectangle field=new Rectangle(18,51,240,220),rail=new Rectangle(275,51,16,220);
        readonly Rectangle original=new Rectangle(316,69,91,44);
        readonly TextBox[] inputs=new TextBox[4];
        readonly Color initial;
        readonly Color[] palette;
        readonly MetalKey ok,copy;
        public Color value {get;private set;}
        double hue,saturation,brightness;
        int drag;
        bool syncing;
        public ColourPicker(Still app,Color start):base(app,app.Local("Colour","Cor","色の選択"),524,374){
            owner=app;initial=start;
            palette=EditorFx.InkColors.Concat(new[]{app.accent,Rgb(0xbdc59b),Rgb(0xaf93dd),Rgb(0xff9862),Rgb(0x81858c),Color.Black}).ToArray();
            for(int i=0;i<4;i++){
                var box=inputs[i]=new TextBox{BorderStyle=BorderStyle.None,Font=app.mono,BackColor=app.ink,ForeColor=app.light,
                    Bounds=i==0?new Rectangle(347,134,77,20):new Rectangle(466,180+(i-1)*34,36,20),
                    TextAlign=HorizontalAlignment.Center,AccessibleName=new[]{"Hex","Red","Green","Blue"}[i],TabIndex=i};
                box.TextChanged+=delegate{if(!syncing)ReadInput(box);};
                box.GotFocus+=delegate{Invalidate();};box.LostFocus+=delegate{Invalidate();};
                Controls.Add(box);
            }
            var cancel=new MetalKey(app){Bounds=new Rectangle(321,335,88,27),Text=app.T("Cancel"),DialogResult=DialogResult.Cancel};
            ok=new MetalKey(app){Bounds=new Rectangle(415,335,91,27),Text=app.T("Save"),DialogResult=DialogResult.OK,primary=true};
            copy=new MetalKey(app){Bounds=new Rectangle(431,128,75,27),Text=app.T("Copy")};
            copy.Click+=delegate{
                try{Clipboard.SetText(Hex);copy.Text=app.Local("Copied","Copiado","コピー済み");}
                catch(System.Runtime.InteropServices.ExternalException){System.Media.SystemSounds.Beep.Play();}
            };
            inputs[0].TextChanged+=delegate{copy.Text=app.T("Copy");};
            Controls.AddRange(new Control[]{copy,cancel,ok});AcceptButton=ok;CancelButton=cancel;
            SetColour(start,null);
        }
        string Hex{get{return "#"+(value.ToArgb()&0xffffff).ToString("X6");}}
        void SetColour(Color c,TextBox source){
            int hi=Math.Max(c.R,Math.Max(c.G,c.B)),lo=Math.Min(c.R,Math.Min(c.G,c.B));
            if(hi!=lo)hue=c.GetHue();
            saturation=hi==0?0:1-(double)lo/hi;brightness=hi/255.0;
            value=c;Sync(source);
        }
        void Sync(TextBox source){
            syncing=true;
            try{
                var values=new[]{Hex,value.R.ToString(),value.G.ToString(),value.B.ToString()};
                for(int i=0;i<inputs.Length;i++){
                    if(inputs[i]!=source)inputs[i].Text=values[i];
                    inputs[i].ForeColor=owner.light;
                }
                copy.Enabled=ok.Enabled=true;Invalidate();
            }finally{syncing=false;}
        }
        void ReadInput(TextBox source){
            if(source==inputs[0]){
                string hex=source.Text.Trim();
                if(hex.StartsWith("#"))hex=hex.Substring(1);
                if(hex.Length==6&&hex.All(Uri.IsHexDigit)){
                    SetColour(Rgb(Convert.ToInt32(hex,16)),source);return;
                }
            }else{
                byte r,g,b;
                if(Byte.TryParse(inputs[1].Text,out r)&&Byte.TryParse(inputs[2].Text,out g)&&Byte.TryParse(inputs[3].Text,out b)){
                    SetColour(Color.FromArgb(r,g,b),source);return;
                }
            }
            source.ForeColor=Color.Salmon;copy.Enabled=ok.Enabled=false;Invalidate();
        }
        static Color Hsv(double h,double s,double v){
            double t=h/60;
            Func<int,int> channel=n=>{
                double k=(n+t)%6;
                return (int)Math.Round(255*v*(1-s*Math.Max(0,Math.Min(1,Math.Min(k,4-k)))));
            };
            return Color.FromArgb(channel(5),channel(3),channel(1));
        }
        Rectangle Swatch(int i){return new Rectangle(19+i*41,290,35,22);}
        static Rectangle Track(int i){return new Rectangle(339,182+i*34,109,9);}
        static Color Channel(Color c,int i,int v){
            return Color.FromArgb(i==0?v:c.R,i==1?v:c.G,i==2?v:c.B);
        }
        int TrackAt(Point pt){
            for(int i=0;i<3;i++)if(Rectangle.Inflate(Track(i),5,8).Contains(pt))return i+3;
            return 0;
        }
        void Adjust(Point pt){
            if(drag>=3){
                var track=Track(drag-3);
                int v=Limit((int)Math.Round(255.0*(pt.X-track.X)/(track.Width-1)),0,255);
                SetColour(Channel(value,drag-3,v),null);return;
            }
            if(drag==1){
                saturation=Limit(pt.X-field.X,0,field.Width-1)/(double)(field.Width-1);
                brightness=1-Limit(pt.Y-field.Y,0,field.Height-1)/(double)(field.Height-1);
            }else hue=360.0*Limit(pt.Y-rail.Y,0,rail.Height-1)/(rail.Height-1);
            value=Hsv(hue,saturation,brightness);Sync(null);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            if(original.Contains(e.Location)){SetColour(initial,null);return;}
            for(int i=0;i<palette.Length;i++)if(Swatch(i).Contains(e.Location)){SetColour(palette[i],null);return;}
            drag=field.Contains(e.Location)?1:Rectangle.Inflate(rail,5,0).Contains(e.Location)?2:TrackAt(e.Location);
            if(drag!=0){Capture=true;Adjust(e.Location);}
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(drag!=0){Adjust(e.Location);return;}
            var pt=e.Location;
            if(field.Contains(pt))Cursor=Cursors.Cross;
            else if(TrackAt(pt)!=0)Cursor=Cursors.SizeWE;
            else if(Rectangle.Inflate(rail,5,0).Contains(pt))Cursor=Cursors.SizeNS;
            else if(original.Contains(pt)||SwatchAt(pt))Cursor=Cursors.Hand;
            else Cursor=Cursors.Default;
        }
        bool SwatchAt(Point pt){
            for(int i=0;i<palette.Length;i++)if(Swatch(i).Contains(pt))return true;
            return false;
        }
        protected override void OnMouseUp(MouseEventArgs e){drag=0;Capture=false;}
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=0;}
        void Caption(string text,int x,int y,int width){
            owner.Label(text,new Rectangle(x,y,width,18),owner.muted,owner.small,1,true);
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var previous=owner.g;
            try{owner.g=e.Graphics;DrawPanel(e.Graphics);}
            finally{owner.g=previous;}
        }
        void DrawPanel(Graphics p){
            owner.Shade(new Rectangle(1,32,522,291),Rgb(0x292c31),Rgb(0x1d1f22));
            owner.Well(Rectangle.Inflate(field,3,3));
            owner.Well(Rectangle.Inflate(rail,2,3));
            owner.Seam(305,46,228);
            using(var a=new LinearGradientBrush(field,Color.White,Hsv(hue,1,1),0f))
            using(var b=new LinearGradientBrush(field,Color.FromArgb(0,0,0,0),Color.Black,90f)){
                p.FillRectangle(a,field);p.FillRectangle(b,field);
            }
            using(var spectrum=new LinearGradientBrush(rail,Color.Red,Color.Red,90f)){
                spectrum.InterpolationColors=new ColorBlend{
                    Colors=new[]{Color.Red,Color.Yellow,Color.Lime,Color.Cyan,Color.Blue,Color.Magenta,Color.Red},
                    Positions=new[]{0f,1f/6,2f/6,.5f,4f/6,5f/6,1f}
                };
                p.FillRectangle(spectrum,rail);
            }
            for(int i=0;i<=24;i++){
                int tick=rail.Y+(int)Math.Round(i*(rail.Height-1)/24.0);
                owner.Line(rail.X-(i%4==0?10:7),tick,rail.X-4,tick,i%4==0?owner.muted:Rgb(0x67696c));
            }
            Caption(owner.Local("Original","Original","元の色"),316,44,91);
            Caption(owner.Local("New","Nova","新しい色"),415,44,91);
            var next=new Rectangle(415,69,91,44);
            owner.Well(Rectangle.Inflate(original,2,2));owner.Well(Rectangle.Inflate(next,2,2));
            owner.Box(original,initial);owner.Box(next,value);
            owner.Well(new Rectangle(316,128,110,27));
            if(inputs[0].Focused)owner.Edge(new Rectangle(316,128,110,27),owner.signal);
            Caption("HEX",317,133,30);
            owner.Rule(316,164,190);
            for(int i=0;i<3;i++){
                var track=Track(i);
                int channel=i==0?value.R:i==1?value.G:value.B;
                var box=new Rectangle(462,track.Y-8,44,26);
                owner.Well(box);if(inputs[i+1].Focused)owner.Edge(box,owner.signal);
                owner.Label("RGB"[i].ToString(),new Rectangle(316,track.Y-8,17,26),owner.light,owner.mono,1,true);
                owner.Well(Rectangle.Inflate(track,2,2));
                using(var gradient=new LinearGradientBrush(track,Channel(value,i,0),Channel(value,i,255),0f))
                    p.FillRectangle(gradient,track);
                int sx=track.X+(int)Math.Round(channel*(track.Width-1)/255.0);
                var thumb=new Rectangle(sx-4,track.Y-6,9,21);
                owner.Shade(thumb,Rgb(0xe7e9ec),Rgb(0x848790));owner.Edge(thumb,owner.ink);
                owner.Line(sx,track.Y-1,sx,track.Bottom,Rgb(0x41454a));
            }
            for(int i=0;i<palette.Length;i++){
                var sw=Swatch(i);
                owner.Well(Rectangle.Inflate(sw,2,2));
                owner.Box(sw,palette[i]);
                if(value.ToArgb()==palette[i].ToArgb())owner.Edge(Rectangle.Inflate(sw,3,3),owner.light);
            }
            int x=field.X+(int)Math.Round(saturation*(field.Width-1)),y=field.Y+(int)Math.Round((1-brightness)*(field.Height-1));
            p.SmoothingMode=SmoothingMode.AntiAlias;
            p.DrawEllipse(Pens.Black,x-6,y-6,12,12);p.DrawEllipse(Pens.White,x-5,y-5,10,10);
            p.SmoothingMode=SmoothingMode.None;
            int row=rail.Y+(int)Math.Round(hue*(rail.Height-1)/360);
            p.DrawRectangle(Pens.Black,rail.X-4,row-3,25,6);p.DrawRectangle(Pens.White,rail.X-3,row-2,23,4);
            owner.Plate(new Rectangle(1,323,522,50));
            owner.Well(new Rectangle(16,335,279,27));
            int[] levels={(int)Math.Round(hue)%360,(int)Math.Round(saturation*100),(int)Math.Round(brightness*100)};
            const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
            for(int i=0;i<3;i++){
                int left=16+i*93;
                if(i>0)owner.Seam(left,341,15);
                string key="HSV"[i].ToString(),number=levels[i]+(i==0?"°":"%");
                int labelWidth=TextRenderer.MeasureText(p,key,owner.mono,Size.Empty,flags).Width;
                int numberWidth=TextRenderer.MeasureText(p,number,owner.mono,Size.Empty,flags).Width;
                int start=left+(93-labelWidth-8-numberWidth)/2;
                owner.Label(key,new Rectangle(start,335,labelWidth+2,27),owner.muted,owner.mono,0,true);
                owner.Label(number,new Rectangle(start+labelWidth+8,335,numberWidth+2,27),owner.signal,owner.mono,0,true);
            }
        }
#if TEST
        public void Exercise(){
            inputs[0].Text="#FF0000";
            Assert(value.R==255&&value.G==0&&inputs[1].Text=="255","Hex to RGB");
            inputs[1].Text="300";Assert(!ok.Enabled,"Invalid RGB");
            inputs[1].Text="0";inputs[2].Text="255";Assert(Hex=="#00FF00","RGB to hex");
            drag=2;Adjust(new Point(280,rail.Y+139));drag=0;
            Assert(value.B==255&&value.R==0,"Hue rail");
            for(int i=0;i<3;i++){
                drag=i+3;Adjust(Track(i).Location);Assert(value.ToArgb()==Channel(value,i,0).ToArgb(),"Slider low");
                Adjust(new Point(Track(i).Right,0));Assert(value.ToArgb()==Channel(value,i,255).ToArgb(),"Slider high");
            }
            drag=0;SetColour(initial,null);
            preview=true;StartPosition=FormStartPosition.Manual;Location=new Point(-16000,-16000);Show();
            using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,ClientRectangle);image.Save("picker.png");}
            foreach(int h in new[]{0,359}){
                SetColour(Hsv(h,1,1),null);
                using(var image=new Bitmap(Width,Height)){
                    DrawToBitmap(image,ClientRectangle);
                    using(var bar=image.Clone(new Rectangle(10,330,292,36),image.PixelFormat))bar.Save("hsv"+h+".png");
                }
            }
            Close();
        }
#endif
    }
}
