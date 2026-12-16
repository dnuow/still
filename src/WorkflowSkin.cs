using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Still {
    sealed class WorkflowDialog:Form {
        public bool preview=false,recording;
        readonly Still app;
        public WorkflowDialog(Still owner,string title,int w,int h){
            app=owner;Text=title;Font=app.font;ForeColor=app.light;BackColor=Rgb(0x202226);
            FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;
            ClientSize=new Size(w,h);DoubleBuffered=true;ShowInTaskbar=false;
            var close=new MetalKey(owner){Text="×",AccessibleName=app.T("Close"),Bounds=new Rectangle(w-41,3,36,26),TabStop=false};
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
        public bool arrow;
        public MetalKey(Still app){this.app=app;DoubleBuffered=true;FlatStyle=FlatStyle.Flat;UseMnemonic=false;}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=down=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var p=e.Graphics;
            bool active=ForeColor==app.ink;
            Color top=active?Mix(app.signal,Color.White,26):Rgb(0x505359);
            Color bottom=active?Mix(app.signal,app.ink,12):Rgb(0x26282d);
            if(hot)top=Mix(top,app.signal,20);
            using(var b=new LinearGradientBrush(ClientRectangle,down?bottom:top,down?top:bottom,90f))p.FillRectangle(b,ClientRectangle);
            using(var edge=new Pen(hot||Focused?app.signal:app.ink))p.DrawRectangle(edge,0,0,Width-1,Height-1);
            using(var shine=new Pen(Color.FromArgb(57,Color.White)))p.DrawLine(shine,1,1,Width-2,1);
            var area=new Rectangle(arrow?7:0,down?1:0,Width-(arrow?30:0),Height);
            TextRenderer.DrawText(p,Text,Font,area,ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|(arrow?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter));
            if(arrow)using(var pen=new Pen(app.signal,1.5f))p.DrawLines(pen,new[]{new Point(Width-19,12),new Point(Width-15,16),new Point(Width-11,12)});
        }
    }
    static void CheckRow(Graphics p,Rectangle r,Still app,string title,bool on,bool focus){
        using(var b=new SolidBrush(focus?Mix(app.dark,app.signal,18):app.dark)){
            p.FillRectangle(b,r);
            int x=r.X+9,y=r.Y+(r.Height-14)/2;
            b.Color=on?app.signal:app.ink;p.FillRectangle(b,x,y,14,14);
            using(var pen=new Pen(on?app.ink:app.muted,on?2:1)){
                if(on)p.DrawLines(pen,new[]{new Point(x+3,y+7),new Point(x+6,y+10),new Point(x+11,y+4)});
                else p.DrawRectangle(pen,x,y,13,13);
            }
        }
        TextRenderer.DrawText(p,title,app.font,new Rectangle(r.X+30,r.Y,r.Width-35,r.Height),app.light,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
    }
    sealed class MetalToggle:CheckBox {
        readonly Still app;
        public MetalToggle(Still owner){app=owner;DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){CheckRow(e.Graphics,ClientRectangle,app,Text,Checked,Focused);}
    }
    sealed class ToolList:ListBox {
        readonly Still app;
        public readonly HashSet<string> shown=new HashSet<string>();
        public ToolList(Still owner){
            app=owner;DrawMode=DrawMode.OwnerDrawFixed;ItemHeight=35;IntegralHeight=false;
        }
        protected override void OnDrawItem(DrawItemEventArgs e){
            if(e.Index<0)return;
            string title=Items[e.Index].ToString();
            CheckRow(e.Graphics,e.Bounds,app,title,shown.Contains(title),SelectedIndex==e.Index);
        }
        void Toggle(int n){
            if(n<0)return;
            string title=Items[n].ToString();if(!shown.Add(title))shown.Remove(title);
            Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&e.X<31)Toggle(IndexFromPoint(e.Location));
        }
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.KeyCode==Keys.Space){Toggle(SelectedIndex);e.Handled=true;}else base.OnKeyDown(e);
        }
    }
    sealed class BindingGrid:Control {
        readonly Still app;
        public readonly List<string[]> rows=new List<string[]>();
        public int selected=-1;
        int first,grab=-1,hover=-1;
        const int line=23;
        int visible{get{return Height/line;}}
        int max{get{return Math.Max(0,rows.Count-visible);}}
        int thumb{get{return Math.Max(22,Height*visible/Math.Max(visible,rows.Count));}}
        int offset{get{return max==0?0:first*(Height-thumb)/max;}}
        public BindingGrid(Still owner){app=owner;DoubleBuffered=true;TabStop=true;AccessibleRole=AccessibleRole.List;BackColor=owner.dark;}
        public void SelectRow(int n){
            selected=Limit(n,0,rows.Count-1);first=Limit(first,Math.Max(0,selected-visible+1),Math.Min(max,selected));Invalidate();
        }
        protected override bool IsInputKey(Keys k){return k==Keys.Up||k==Keys.Down||base.IsInputKey(k);}
        protected override void OnKeyDown(KeyEventArgs e){
            switch(e.KeyCode){
                case Keys.Home:SelectRow(0);break;case Keys.End:SelectRow(rows.Count-1);break;
                case Keys.Down:SelectRow(selected+1);break;case Keys.Up:SelectRow(selected-1);break;
                case Keys.PageUp:SelectRow(selected-visible);break;case Keys.PageDown:SelectRow(selected+visible);break;
                case Keys.Enter:OnDoubleClick(EventArgs.Empty);break;
            }
        }
        protected override void OnMouseWheel(MouseEventArgs e){first=Limit(first-3*Math.Sign(e.Delta),0,max);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){
            Focus();
            if(e.X>=Width-16&&max>0){grab=e.Y>=offset&&e.Y<offset+thumb?e.Y-offset:thumb/2;Capture=true;OnMouseMove(e);}
            else if(first+e.Y/line<rows.Count)SelectRow(first+e.Y/line);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)grab=-1;}
        protected override void OnMouseMove(MouseEventArgs e){
            if(grab>=0){first=Limit((e.Y-grab)*max/Math.Max(1,Height-thumb),0,max);Invalidate();return;}
            int n=e.X>=Width-16?-1:first+e.Y/line;if(n!=hover){hover=n;Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var p=e.Graphics;
            using(var b=new SolidBrush(app.dark)){
                for(int i=first;i<rows.Count&&i<first+visible;i++){
                    var row=rows[i];int y=(i-first)*line;
                    b.Color=i==selected?Mix(app.dark,app.signal,24):i==hover?Rgb(0x34363b):i%2==0?Rgb(0x1d1f23):app.dark;
                    p.FillRectangle(b,0,y,Width-16,line);
                    if(i==selected){b.Color=app.signal;p.FillRectangle(b,0,y,3,line);}
                    Cell(p,Pretty(row[0]),10,y,173,app.muted);
                    Cell(p,row[1],192,y,210,app.light);
                    Cell(p,Pretty(row[2]),407,y,204,row[0]!=row[2]||i==selected?app.signal:app.light);
                }
                if(max>0){
                    b.Color=app.ink;p.FillRectangle(b,Width-13,0,11,Height);
                    b.Color=app.signal;p.FillRectangle(b,Width-11,offset,7,thumb);
                }
            }
        }
#if TEST
        public void Exercise(){
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,Width-6,5,0));
            OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,Width-6,Height,0));
            Capture=false;
            if(first!=max||first==0)throw new InvalidOperationException("Scroll thumb");
            OnKeyDown(new KeyEventArgs(Keys.End));
            if(selected!=rows.Count-1)throw new InvalidOperationException("End");
            OnKeyDown(new KeyEventArgs(Keys.Home));
            if(selected!=0||first!=0)throw new InvalidOperationException("Home");
        }
#endif
        void Cell(Graphics p,string text,int x,int y,int w,Color c){
            TextRenderer.DrawText(p,text,Font,new Rectangle(x,y,w,line),c,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        }
    }
}
