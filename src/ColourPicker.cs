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
        readonly Rectangle field=new Rectangle(17,49,248,210),rail=new Rectangle(278,49,18,210);
        readonly Rectangle original=new Rectangle(316,69,72,44);
        readonly TextBox[] inputs=new TextBox[4];
        readonly Color initial;
        readonly Color[] palette;
        readonly MetalKey ok,copy;
        public Color value {get;private set;}
        double hue,saturation,brightness;
        int drag;
        bool syncing;
        public ColourPicker(Still app,Color start):base(app,app.Local("Colour","Cor","色の選択"),482,358){
            owner=app;initial=start;
            palette=EditorFx.InkColors.Concat(new[]{app.accent,Rgb(0xbdc59b),Rgb(0xaf93dd),Rgb(0xff9862),Rgb(0x81858c),Color.Black}).ToArray();
            for(int i=0;i<4;i++){
                var box=inputs[i]=new TextBox{BorderStyle=BorderStyle.None,Font=app.mono,BackColor=app.ink,ForeColor=app.light,
                    Bounds=i==0?new Rectangle(354,134,100,20):new Rectangle(323+(i-1)*51,190,34,20),
                    TextAlign=HorizontalAlignment.Center,AccessibleName=new[]{"Hex","Red","Green","Blue"}[i],TabIndex=i};
                box.TextChanged+=delegate{if(!syncing)ReadInput(box);};
                Controls.Add(box);
            }
            var cancel=new MetalKey(app){Bounds=new Rectangle(281,318,88,27),Text=app.T("Cancel"),DialogResult=DialogResult.Cancel};
            ok=new MetalKey(app){Bounds=new Rectangle(375,318,90,27),Text=app.T("Save"),DialogResult=DialogResult.OK,primary=true};
            copy=new MetalKey(app){Bounds=new Rectangle(316,232,149,27),Text=app.Local("Copy hex","Copiar hex","HEXをコピー")};
            copy.Click+=delegate{
                try{Clipboard.SetText(Hex);copy.Text=app.Local("Copied","Copiado","コピー済み");}
                catch(System.Runtime.InteropServices.ExternalException){System.Media.SystemSounds.Beep.Play();}
            };
            inputs[0].TextChanged+=delegate{copy.Text=app.Local("Copy hex","Copiar hex","HEXをコピー");};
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
        Rectangle Swatch(int i){return new Rectangle(17+i*38,274,34,24);}
        void Adjust(Point pt){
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
            drag=field.Contains(e.Location)?1:Rectangle.Inflate(rail,5,0).Contains(e.Location)?2:0;
            if(drag!=0){Capture=true;Adjust(e.Location);}
        }
        protected override void OnMouseMove(MouseEventArgs e){if(drag!=0)Adjust(e.Location);}
        protected override void OnMouseUp(MouseEventArgs e){drag=0;Capture=false;}
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=0;}
        void Caption(Graphics p,string title,int x,int y,int width){
            TextRenderer.DrawText(p,title,owner.small,new Rectangle(x,y,width,18),owner.muted,
                TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var p=e.Graphics;
            using(var a=new LinearGradientBrush(field,Color.White,Hsv(hue,1,1),0f))
            using(var b=new LinearGradientBrush(field,Color.FromArgb(0,0,0,0),Color.Black,90f)){
                p.FillRectangle(a,field);p.FillRectangle(b,field);
            }
            using(var brush=new SolidBrush(Color.Black)){
                for(int i=0;i<rail.Height;i++){
                    brush.Color=Hsv(360.0*i/(rail.Height-1),1,1);p.FillRectangle(brush,rail.X,rail.Y+i,rail.Width,1);
                }
                brush.Color=initial;p.FillRectangle(brush,original);
                brush.Color=value;p.FillRectangle(brush,390,69,75,44);
                for(int i=0;i<palette.Length;i++){
                    var sw=Swatch(i);brush.Color=palette[i];p.FillRectangle(brush,sw);
                    p.DrawRectangle(value.ToArgb()==brush.Color.ToArgb()?Pens.White:Pens.Black,sw);
                }
                for(int i=0;i<4;i++){
                    var r=i==0?new Rectangle(316,128,149,27):new Rectangle(316+(i-1)*51,184,47,27);
                    brush.Color=owner.ink;p.FillRectangle(brush,r);p.DrawRectangle(Pens.Black,r);
                }
            }
            int x=field.X+(int)Math.Round(saturation*(field.Width-1)),y=field.Y+(int)Math.Round((1-brightness)*(field.Height-1));
            p.SmoothingMode=SmoothingMode.AntiAlias;
            p.DrawEllipse(Pens.Black,x-6,y-6,12,12);p.DrawEllipse(Pens.White,x-5,y-5,10,10);
            p.SmoothingMode=SmoothingMode.None;
            int row=rail.Y+(int)Math.Round(hue*(rail.Height-1)/360);
            p.DrawRectangle(Pens.Black,rail.X-4,row-3,25,6);p.DrawRectangle(Pens.White,rail.X-3,row-2,23,4);
            Caption(p,owner.Local("Original","Original","元の色"),316,48,72);
            Caption(p,owner.Local("New","Nova","新しい色"),390,48,75);
            Caption(p,"HEX",317,133,36);
            for(int i=0;i<3;i++)Caption(p,"RGB"[i].ToString(),316+i*51,164,47);
            p.DrawLine(Pens.Black,1,307,480,307);
            Caption(p,owner.Local("Click Original to restore","Clique em Original para restaurar","元の色をクリックして戻す"),17,322,248);
        }
#if TEST
        public void Exercise(){
            inputs[0].Text="#FF0000";
            Assert(value.R==255&&value.G==0&&inputs[1].Text=="255","Hex to RGB");
            inputs[1].Text="300";Assert(!ok.Enabled,"Invalid RGB");
            inputs[1].Text="0";inputs[2].Text="255";Assert(Hex=="#00FF00","RGB to hex");
            drag=2;Adjust(new Point(280,rail.Y+139));drag=0;
            Assert(value.B==255&&value.R==0,"Hue rail");
            SetColour(initial,null);
            preview=true;StartPosition=FormStartPosition.Manual;Location=new Point(-16000,-16000);Show();
            using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,ClientRectangle);image.Save("picker.png");}
            Close();
        }
#endif
    }
}
