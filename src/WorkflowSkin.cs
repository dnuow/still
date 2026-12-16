using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Still {
    class WorkflowDialog:Form {
        public bool preview=false,recording;
        readonly Still app;
        public WorkflowDialog(Still owner,string title,int w,int h){
            app=owner;Text=title;Font=app.font;ForeColor=app.light;BackColor=Rgb(0x202226);
            FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;
            ClientSize=new Size(w,h);DoubleBuffered=true;ShowInTaskbar=false;
            var close=new MetalKey(owner){icon="exit",AccessibleName=app.T("Close"),Bounds=new Rectangle(w-42,3,36,26),TabStop=false};
            close.Click+=delegate{Close();};Controls.Add(close);
        }
        protected override bool ShowWithoutActivation{get{return preview;}}
        protected override bool ProcessDialogKey(Keys key){
            if(key==Keys.Escape&&!recording){Close();return true;}
            return base.ProcessDialogKey(key);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Y<32&&e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}
        }
        protected override void OnPaint(PaintEventArgs e){
            var p=e.Graphics;
            using(var b=new LinearGradientBrush(new Rectangle(0,0,Width,32),Rgb(0x34373d),Rgb(0x141518),90f))
                p.FillRectangle(b,0,0,Width,32);
            using(var pen=new Pen(Rgb(0x51545a)))p.DrawRectangle(pen,0,0,Width-1,Height-1);
            using(var b=new SolidBrush(app.signal)){
                p.SmoothingMode=SmoothingMode.AntiAlias;
                for(int x=12;x<30;x+=6)p.FillPolygon(b,new[]{new Point(x,22),new Point(x+5,10),new Point(x+8,10),new Point(x+3,22)});
                p.SmoothingMode=SmoothingMode.Default;
            }
            TextRenderer.DrawText(p,"STILL",app.brand,new Rectangle(37,0,62,32),app.light,TextFormatFlags.VerticalCenter);
            p.DrawLine(Pens.Black,101,8,101,24);
            TextRenderer.DrawText(p,Text,app.font,new Rectangle(114,0,Width-162,32),app.signal,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        }
    }
    sealed class MetalKey:Button {
        readonly Still app;
        bool hot,down;
        public bool primary=false;
        public string icon="";
        public MetalKey(Still app){this.app=app;DoubleBuffered=true;FlatStyle=FlatStyle.Flat;UseMnemonic=false;}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=down=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            // Use the viewer faces without registering hits on the owner window.
            var previous=app.g;
            try{
                app.g=e.Graphics;
                if(primary&&Enabled&&!down)app.DrawPrimaryFace(ClientRectangle,Text,hot);
                else app.DrawKeyFace(ClientRectangle,Text,false,icon,hot,down,Enabled);
                if(Focused&&ShowFocusCues)app.Edge(Rectangle.Inflate(ClientRectangle,-3,-3),app.signal);
            }finally{app.g=previous;}
        }
    }
}
