using System;
using System.Drawing;
using System.Windows.Forms;

partial class Still {
    sealed class UpdatePanel:WorkflowDialog {
        readonly Still owner;
        readonly MetalKey action,other;
        string title="",detail="",version="";
        int percent=-1;
        Action proceed,alternate;
        internal bool stopped;
        internal UpdatePanel(Still app):base(app,app.Local("Updates","Atualizações","アップデート"),448,218){
            owner=app;
            action=new MetalKey(app){primary=true,Bounds=new Rectangle(245,170,185,29)};
            other=new MetalKey(app){Bounds=new Rectangle(18,170,150,29)};
            Controls.AddRange(new Control[]{action,other});
            action.Click+=delegate{if(proceed!=null)proceed();};
            other.Click+=delegate{if(alternate!=null)alternate();else Close();};
            FormClosing+=delegate{
                stopped=true;
                if(owner.updateClient!=null)owner.updateClient.CancelAsync();
            };
        }
        internal void State(string heading,string info,string release,string label,Action click,string secondary,Action second=null){
            if(stopped)return;
            title=heading;detail=info;version=release;percent=-1;
            proceed=click;alternate=second;
            action.Visible=click!=null;action.Text=label;
            other.Visible=secondary.Length!=0;other.Text=secondary;
            AcceptButton=click==null?null:action;
            AccessibleDescription=heading+" "+info;
            Invalidate();
        }
        internal void Progress(int value){
            if(stopped)return;
            percent=Math.Max(0,Math.Min(100,value));
            Invalidate(new Rectangle(16,125,416,30));
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var p=e.Graphics;
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
            TextRenderer.DrawText(p,version,owner.mono,new Rectangle(19,43,410,21),owner.signal,flags);
            TextRenderer.DrawText(p,title,owner.heading,new Rectangle(18,65,410,28),owner.light,flags);
            TextRenderer.DrawText(p,detail,owner.font,new Rectangle(19,94,410,37),owner.muted,TextFormatFlags.NoPadding|TextFormatFlags.WordBreak);
            if(percent>=0){
                p.FillRectangle(Brushes.Black,19,136,356,9);
                using(var brush=new SolidBrush(owner.signal))
                    p.FillRectangle(brush,20,137,354*percent/100,7);
                TextRenderer.DrawText(p,percent+"%",owner.mono,new Rectangle(379,128,50,23),owner.signal,flags|TextFormatFlags.Right);
            }
            p.DrawLine(Pens.Black,1,156,Width-2,156);
            using(var pen=new Pen(Rgb(0x393c40)))p.DrawLine(pen,1,157,Width-2,157);
        }
    }
}
