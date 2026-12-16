using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

partial class Still:Form {
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr w,IntPtr l);
    // Explorer file drops only need HDROP. Initialise OLE on demand for the clipboard and dialogs.
    [DllImport("shell32.dll")]static extern void DragAcceptFiles(IntPtr hwnd,bool accept);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern uint DragQueryFileW(IntPtr drop,uint i,System.Text.StringBuilder buffer,uint capacity);
    [DllImport("shell32.dll")]static extern void DragFinish(IntPtr drop);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
#if !LINUX
        DragAcceptFiles(Handle,true);
#endif
    }
    void DropFiles(IntPtr drop){
        var files=new List<string>();
        try{
            uint count=DragQueryFileW(drop,uint.MaxValue,null,0);
            for(uint i=0;i<count;i++){
                uint length=DragQueryFileW(drop,i,null,0);
                if(length==0||length>32767)continue;
                var name=new System.Text.StringBuilder((int)length+1);
                if(DragQueryFileW(drop,i,name,length+1)>0)files.Add(name.ToString());
            }
        }finally{DragFinish(drop);}
        Open(files.ToArray());
    }
    protected override CreateParams CreateParams{
        get{
            var cp=base.CreateParams;

#if LINUX

#else
            if(!test)cp.Style|=0x00040000|0x00010000|0x00020000;
#endif

            return cp;
        }
    }
#if !LINUX
    static void DragBar(Form window){ReleaseCapture();SendMessage(window.Handle,0xA1,(IntPtr)2,IntPtr.Zero);}
#endif
    bool liveResize;
    void ResizeFrame(bool sizingWindow){
        if(liveResize==sizingWindow)return;
        liveResize=sizingWindow;
        // The last WM_SIZE can precede WM_EXITSIZEMOVE. Request the final
        // full-resolution background even if the mouse stops before release.
        if(!liveResize&&HomeVisible&&!IsDisposed&&!Disposing)Invalidate();
        // Present chrome and picture in one buffered frame while the native size
        // loop owns the window. Resume Direct2D once the final bounds settle.
        if(photo!=null&&!gallery&&!editing&&!IsDisposed){
            if(liveResize&&gpuView!=null)gpuView.Visible=false;
            Invalidate();
            if(IsHandleCreated&&!Disposing)Update();
        }
    }
    protected override void WndProc(ref Message m){
#if !LINUX
        if(m.Msg==0x214)ResizeFrame(true); // WM_SIZING
        if(m.Msg==0x232){ // WM_EXITSIZEMOVE
            base.WndProc(ref m);
            ResizeFrame(false);
            return;
        }
        if(!test){
            if(m.Msg==0x7e&&IsHandleCreated&&!Disposing)BeginInvoke(new Action(()=>{
                if(IsDisposed)return;
                var display=Screen.FromControl(this);MaximizedBounds=display.WorkingArea;
                if(full)Bounds=display.Bounds;
                else if(WindowState==FormWindowState.Normal)Bounds=FitWindow(Bounds,display.WorkingArea);
                if(editing&&wallMode)ResetCrop();
            }));
            if(m.Msg==0x83&&m.WParam!=IntPtr.Zero){
                if(WindowState==FormWindowState.Maximized&&!full){
                    var wa=Screen.FromHandle(Handle).WorkingArea;
                    Marshal.Copy(new[]{wa.Left,wa.Top,wa.Right,wa.Bottom},0,m.LParam,4);
                }
                m.Result=IntPtr.Zero;return;
            }
            if(m.Msg==0x85){m.Result=IntPtr.Zero;return;}
            if(m.Msg==0x86){m.Result=new IntPtr(1);return;}
        }
        if(m.Msg==0x1a&&m.WParam.ToInt64()==0x14&&!test&&!Disposing&&!IsDisposed){
            artDirty=true;debounce.Stop();debounce.Start();
        }
        if(m.Msg==0x233){var drop=m.WParam;Safe(()=>DropFiles(drop));return;}
        if(m.Msg==0x84&&!full&&WindowState==FormWindowState.Normal){
            var p=PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
            int x=p.X<5?1:p.X>=W-5?2:0;
            if(p.Y<4||p.Y>=H-5||x!=0){m.Result=(IntPtr)(p.Y<4?12+x:p.Y>=H-5?15+x:9+x);return;}
        }
#endif
        base.WndProc(ref m);
    }
    protected override void OnMouseDown(MouseEventArgs e){
#if LINUX
        if(e.Button==MouseButtons.Left&&LinuxEdge(e.Location)!=0){
            StartWindowDrag(LinuxEdge(e.Location));return;
        }
#endif
        mouse=e.Location;Safe(()=>{
            string gesture=e.Button==MouseButtons.Left?(ModifierKeys==Keys.Alt?"AltDrag":ModifierKeys==Keys.Control?"CtrlClick":ModifierKeys==Keys.Shift?"ShiftClick":"LeftClick"):e.Button==MouseButtons.Right?"RightClick":e.Button==MouseButtons.Middle?"MiddleClick":e.Button.ToString();
            if((e.Button!=MouseButtons.Left||mouse.Y>=32&&(Over(mouse)==null||gallery&&painted.Contains(Over(mouse).tip))&&!settings&&!guide)&&Remap(gesture))return;
            if(!PrepareDrag(e))Press(e);
        });
    }
    void Press(MouseEventArgs e){
        if(backgroundOpen){
            if(e.Button==MouseButtons.Left){
                var item=Over(mouse);
                if(item!=null)item.click();
                else if(mouse.Y<32){DragBar(this);}
                Invalidate();
            }
            return;
        }
        if(guide){var target=Over(mouse);if(target!=null&&e.Button==MouseButtons.Left)target.click();return;}
        if(batch!=null){
            if(e.Button==MouseButtons.Left&&new Rectangle(W-99,H-32,88,27).Contains(mouse))batch.Cancel();
            return;
        }
        if(e.Button==MouseButtons.Right){
            if(!settings&&HomeVisible&&ArtBounds.Contains(mouse))ArtMenu(mouse);
            else if(!settings)MenuAt(e.Location);
            return;
        }
        if(e.Button==MouseButtons.XButton1||e.Button==MouseButtons.XButton2){
            if(!settings&&!editing&&!gallery)Next(e.Button==MouseButtons.XButton1?-1:1);
            return;
        }
        sizing=false;
        var hit=Over(mouse);
        if(hit!=null){if(e.Button==MouseButtons.Left)hit.click();Invalidate();return;}
        if(!full&&!frameless&&e.Y<32){
            if(e.Clicks==2)Maximise();else{DragBar(this);}return;
        }
        if(settings)return;
        if(gallery||photo==null)return;
        if(editing){BeginCrop(mouse);return;}
        if(!screen.Contains(mouse))return;
        if(e.Button==MouseButtons.Middle){Fit();return;}
        if(inspect||ModifierKeys==Keys.Control){
            FullPixels();var v=Pixel(mouse);if(v!=""){Clipboard.SetText(v.Substring(0,7));Say("Copied "+v.Substring(0,7));}return;
        }
        if(e.Clicks==2)return;
        dividing=reference!=null&&Math.Abs(mouse.X-split*W)<10;
        if(frameless&&fit&&!dividing){DragBar(this);return;}
        dragging=true;Capture=true;
    }
    void ReleaseDrag(){
#if LINUX
        windowDrag=0;
#endif
        EndEditDrag();
        backDrag=null;scrollGrab=-1;adjusting=null;beforeTone=dragging=dividing=false;
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(!Capture){pendingClick=null;dragFiles=null;artPressed=false;ReleaseDrag();}
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e){
        if(settings&&tab==4&&e.Button==MouseButtons.Left&&
            new Rectangle(W-337,204,322,26*Math.Min(ActionCount,scopeActions.Length-firstAction)).Contains(e.Location)){
            Safe(CaptureShortcut);return;
        }
        if(e.Button!=MouseButtons.Left||settings||guide||backgroundOpen||e.Y<32)return;
        if(Remap("DoubleClick")||photo==null||gallery||editing||!screen.Contains(e.Location)||cfg["dblclick"]=="Off")return;
        if(cfg["dblclick"]=="Fullscreen")Fullscreen();
        else if(fit)Zoom(1/scale,e.Location);else Fit();
    }
    protected override void OnMouseUp(MouseEventArgs e){if(dragFiles!=null){var click=pendingClick;pendingClick=null;dragFiles=null;Capture=false;if(click!=null)Safe(click);Invalidate();return;}if(artPressed){FinishArt(e.Location);return;}Capture=false;ReleaseDrag();}
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);
        if(!Capture){
            var old=Over(mouse);mouse=new Point(-1,-1);
            if(old!=null)HoverDamage(old);
        }
    }
    void HoverDamage(Hit hit){
        if(settings){Invalidate();return;}
        if(HomeVisible)SlideTag();
        if(HomeVisible&&!settings&&!guide&&!backgroundOpen&&hit.rect==ArtBounds)
            Invalidate(new Rectangle(28,H-39,W-520,39));
        else{
            Invalidate(hit.rect);
            if(gallery)Invalidate(new Rectangle(0,H-37,W,37));
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
#if LINUX
        if(LinuxMotion(e.Location))return;
#endif
        var old=Over(mouse);Point prior=mouse;mouse=e.Location;
        if(dragFiles!=null){Safe(()=>DragOutside(mouse));return;}
        if(backDrag!=null){backDrag(mouse);return;}
        if(artPressed){DragArt(mouse);return;}
        if(scrollGrab>=0){DragScroll(mouse.Y);return;}
        if(adjusting!=null){DragValue(mouse.X);return;}
        var next=Over(mouse);
        if(dragging){
            if(editing)DragCrop(mouse);
            else if(dividing)split=Math.Max(.04,Math.Min(.96,mouse.X/(double)W));
            else{
                dx+=e.X-prior.X;dy+=e.Y-prior.Y;
                if(UseGpu&&gpuView.Visible){Arrange();PaintGpu(gpuView);return;}
            }
            Invalidate();return;
        }
        Cursor=next!=null?Cursors.Hand:settings||gallery?Cursors.Arrow:editing&&page.Contains(mouse)?Cursors.Cross:
            reference!=null&&Math.Abs(mouse.X-split*W)<10?Cursors.SizeWE:inspect?Cursors.Cross:Cursors.Arrow;
        if(old!=next){
            if(old!=null)HoverDamage(old);if(next!=null)HoverDamage(next);}
        if(inspect)Invalidate(new Rectangle(8,screen.Bottom-48,225,40));
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        mouse=e.Location;bool ctrl=ModifierKeys==Keys.Control;
        Safe(()=>{if(!Remap((ctrl?"Ctrl":"")+(e.Delta>0?"WheelUp":"WheelDown")))Wheel(e,ctrl);});
    }
    void Wheel(MouseEventArgs e,bool ctrl){
        if(backgroundOpen){back.zoom=Limit(back.zoom+Math.Sign(e.Delta)*10,100,400);Invalidate();return;}
        if(settings&&tab==4&&e.X>=W-352){SelectAction(selectedAction-3*Math.Sign(e.Delta));return;}
        if(guide||settings||batch!=null)return;
        int dir=e.Delta>0?-1:1;
        if(gallery){if(ctrl)ResizeTiles(-32*dir);else ScrollSheet(dir);return;}
        if(photo==null){
            if(ctrl&&HomeVisible&&ArtBounds.Contains(e.Location))ZoomArt(e.Location,e.Delta);
            return;
        }
        if(editing){if(e.X<W-256)ScaleCrop(e.Delta);return;}
        if(rail.Contains(e.Location))ScrollRail(dir*3);
        else if(cfg["wheel"]=="Browse"&&!ctrl)Next(dir);
        else Safe(()=>Zoom(Math.Pow(1+Number("step")*.01,e.Delta/120d),e.Location));
    }
    protected override void OnKeyDown(KeyEventArgs e){Safe(()=>{if(bindings.Count>0&&!sizing&&Remap(Chord(e.KeyData)))e.SuppressKeyPress=true;else KeyAction(e);});}
    protected override bool IsInputKey(Keys key){return true;}
    protected override void OnKeyPress(KeyPressEventArgs e){
        if(backgroundOpen||guide||batch!=null||settings||Char.IsControl(e.KeyChar))return;
        if(gallery){filter+=e.KeyChar;Filter();}
        else if(sizing&&e.KeyChar>='0'&&e.KeyChar<='9'&&widthText.Length<5){widthText+=e.KeyChar;Invalidate();}
    }
    void KeyAction(KeyEventArgs e){
        Keys k=e.KeyCode;
        if(backgroundOpen){
            e.SuppressKeyPress=true;
            if(k==Keys.Escape)EndBackdrop(false);
            else if(k==Keys.Enter)EndBackdrop(true);
            else if(k==Keys.Space){backPreview=!backPreview;Invalidate();}
            return;
        }
        if(batch!=null){e.SuppressKeyPress=true;if(k==Keys.Escape)batch.Cancel();return;}
        if(guide){e.SuppressKeyPress=true;if(k==Keys.F1||k==Keys.Escape)HelpKeys();return;}
        if(k==Keys.F1){HelpKeys();return;}
        if(settings){
            if(about&&k==Keys.Escape){about=false;Invalidate();return;}
            if(k==Keys.Escape)EndOptions(false);
            else if(k==Keys.Enter||k==Keys.F2)EndOptions(true);
            else if(tab==4){
                if(k==Keys.Up||k==Keys.Down)SelectAction(selectedAction+(k==Keys.Up?-1:1));
                if(k==Keys.PageUp||k==Keys.PageDown)SelectAction(selectedAction+(k==Keys.PageUp?-ActionCount:ActionCount));
                if(k==Keys.Home||k==Keys.End)SelectAction(k==Keys.Home?0:scopeActions.Length-1);
            }
            return;
        }
        if(k==Keys.F2||(e.Control&&k==Keys.Oemcomma)){Options();return;}
        if(e.Control){
            e.SuppressKeyPress=true;
            if(gallery&&k==Keys.A){picks.UnionWith(filtered);Invalidate();}
            else if(gallery&&k==Keys.C&&picks.Count>0)CopyPicks();
            else if(gallery&&k==Keys.S&&picks.Count>0){exportPanel=true;Invalidate();}
            else if(editing&&k==Keys.Z){if(e.Shift)RedoEdit();else UndoEdit();}
            else if(editing&&k==Keys.Y)RedoEdit();
            else if(k==Keys.O)Pick(e.Shift);else if(k==Keys.V)Paste();
            else if(k==Keys.C&&photo!=null&&!gallery)CopyPhoto();
            else if(k==Keys.S&&photo!=null&&!gallery){if(editing&&e.Shift&&!wallMode)QuickSaveEdit();else SaveCopy();}
            else if(k==Keys.L&&!editing)Faves();
            else if(k==Keys.H&&!editing)Recent();
            return;
        }
        if(gallery){
            if(k==Keys.Space&&(filter==""||selecting||e.Shift)){e.SuppressKeyPress=true;Mark(selectedIndex,e.Shift);}
            else if(k==Keys.Escape&&exportPanel){exportPanel=false;Invalidate();}
            else if(k==Keys.Escape&&(selecting||picks.Count>0))ClearPicks();
            else if(k==Keys.Escape&&filter!=""){filter="";Filter();}
            else if(k==Keys.Escape||k==Keys.Tab)LeaveSheet();
            else if(k==Keys.Back&&filter!=""){filter=filter.Substring(0,filter.Length-1);Filter();}
            else if(k==Keys.Enter)OpenPicks();
            else if(k==Keys.A&&filter==""&&picks.Count==2){e.SuppressKeyPress=true;ComparePicks();}
            else if(k==Keys.Left)MoveSelection(selectedIndex-1);
            else if(k==Keys.Right)MoveSelection(selectedIndex+1);
            else if(k==Keys.Up)MoveSelection(selectedIndex-cols);
            else if(k==Keys.Down)MoveSelection(selectedIndex+cols);
            else if(k==Keys.PageDown)MoveSelection(selectedIndex+cols*rows);
            else if(k==Keys.PageUp)MoveSelection(selectedIndex-cols*rows);
            else if(k==Keys.Home)MoveSelection(0);
            else if(k==Keys.End)MoveSelection(filtered.Length-1);
            else if(k==Keys.Delete)RecycleGallery();
            return;
        }
        if(photo==null){if(k==Keys.Escape)Close();else if(k==Keys.Enter)Pick(false);else if(k==Keys.T)TogglePin();return;}
        if(editing){
            if(sizing){
                if(k==Keys.Enter||k==Keys.Escape)sizing=false;
                else if(k==Keys.Back&&widthText!="")widthText=widthText.Substring(0,widthText.Length-1);
                Invalidate();return;
            }
            int step=e.Shift?10:1;
            if(k==Keys.Escape){if(editTool!=EditTool.Crop)editTool=EditTool.Crop;else LeaveEdit(true);}else if(k==Keys.R)Rotate(e.Shift);
            else if(k==Keys.H)Flip(false);else if(k==Keys.V)Flip(true);
            else if(k==Keys.C||k==Keys.W)Editor(k==Keys.W);
            else if(k==Keys.D1)editTool=EditTool.Crop;
            else if(k==Keys.D2)editTool=EditTool.Draw;
            else if(k==Keys.D3)editTool=EditTool.Arrow;
            else if(k==Keys.D4)editTool=EditTool.Box;
            else if(k==Keys.D5)editTool=EditTool.Redact;
            else if(k==Keys.D6)editTool=EditTool.Pixelate;
            else if(k==Keys.D7)editTool=EditTool.Blur;
            else if(k==Keys.Left||k==Keys.Right)crop.X=Limit(crop.X+(k==Keys.Left?-step:step),0,edit.Width-crop.Width);
            else if(k==Keys.Up||k==Keys.Down)crop.Y=Limit(crop.Y+(k==Keys.Up?-step:step),0,edit.Height-crop.Height);
            Invalidate();return;
        }
        switch(k){
        case Keys.Escape:if(sliding)StopSlide();else if(inspect)inspect=false;else if(showInfo)showInfo=false;else if(reference!=null)Compare();else if(frameless)ToggleFrameless();else if(full)Fullscreen();else if(cfg["esc"]=="Close")Close();else LeavePhoto();break;
        case Keys.Left:case Keys.PageUp:Next(-1);break;
        case Keys.Right:case Keys.PageDown:Next(1);break;
        case Keys.Home:Request(names,0);break;case Keys.End:Request(names,names.Length-1);break;
        case Keys.Tab:ShowFolder();break;case Keys.Space:if(gif!=null&&!e.Shift&&!sliding)ToggleGif();else Play();break;case Keys.F:Favourite();break;
        case Keys.P:ToggleGif();break;
        case Keys.Oemcomma:JogGif(-1);break;
        case Keys.OemPeriod:JogGif(1);break;
        case Keys.OemOpenBrackets:SpeedGif(-1);break;
        case Keys.OemCloseBrackets:SpeedGif(1);break;
        case Keys.O:showInfo=!showInfo;break;
        case Keys.F3:RenameCurrent();break;
        case Keys.G:ToggleStrip();break;case Keys.R:Rotate(e.Shift);break;case Keys.A:Compare();break;
        case Keys.H:Flip(false);break;case Keys.V:Flip(true);break;case Keys.T:TogglePin();break;
        case Keys.M:ToggleFrameless();break;
        case Keys.Delete:RecycleCurrent();break;
        case Keys.I:FullPixels();inspect=!inspect;break;case Keys.B:Cycle("mat");break;
        case Keys.C:case Keys.W:Editor(k==Keys.W);break;
        case Keys.F5:if(!pasted){ClearThumbs();Open(new[]{file});}break;
        case Keys.Enter:case Keys.F11:Fullscreen();break;
        case Keys.D0:case Keys.NumPad0:Fit();break;
        case Keys.D1:case Keys.NumPad1:Zoom(1/scale,Center);break;
        case Keys.Oemplus:case Keys.Add:Zoom(1.25,Center);break;
        case Keys.OemMinus:case Keys.Subtract:Zoom(.8,Center);break;
        }
        Invalidate();
    }
    class MenuPaint:ToolStripProfessionalRenderer{
        public Color accent;
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Rgb(0x202226));using(var b=new SolidBrush(accent))e.Graphics.FillRectangle(b,1,1,e.ToolStrip.Width-2,2);}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(e.Item.Selected){
                using(var b=new SolidBrush(Mix(Rgb(0x17191b),accent,26)))e.Graphics.FillRectangle(b,2,0,e.Item.Width-4,e.Item.Height);
                using(var b=new SolidBrush(accent))e.Graphics.FillRectangle(b,3,2,3,e.Item.Height-4);
            }
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            if(e.Text!=e.Item.Text)e.TextColor=accent;
            if(e.Text=="●"&&e.Text!=e.Item.Text){
                var r=e.TextRectangle;r.X=e.Item.Width-r.Width-12;e.TextRectangle=r;
            }
            base.OnRenderItemText(e);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){e.Graphics.DrawLine(Pens.DimGray,6,3,e.Item.Width-6,3);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){e.Graphics.DrawRectangle(Pens.DimGray,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
    }
    string TilePathAt(Point p){
        foreach(var hit in hits)
            if(hit.rect.Contains(p)&&hit.tip!=null&&painted.Contains(hit.tip))return hit.tip;
        return null;
    }
    void SelectMenuTile(Point p){
        string path=TilePathAt(p);
        if(path==null)return;
        int n=Array.IndexOf(filtered,path);
        if(n<0)return;
        if(!picks.Contains(path)){ClearPicks();Mark(n,false);}
        selectedIndex=n;Invalidate();
    }
    void MenuAt(Point p){
        var menu=new ContextMenuStrip{ShowImageMargin=false,Font=font,Renderer=new MenuPaint{accent=signal}};
        Action<string,string,Action> add=(label,key,click)=>{
            var item=new ToolStripMenuItem(T(label)){ShortcutKeyDisplayString=Shortcut(key),ForeColor=light,Padding=new Padding(10,4,12,4)};
            item.Click+=delegate{Safe(click);};menu.Items.Add(item);
        };
        string tile=!gallery&&!editing&&ShowStrip&&rail.Contains(p)?TilePathAt(p):null;
        if(tile!=null&&!PathComparer.Equals(tile,file)){
            StopSlide();
            add("Open","",()=>Open(new[]{tile}));
            add("Copy path","",()=>Clipboard.SetText(tile));
            menu.Items.Add(new ToolStripSeparator());
            add(DeleteLabel+"…","",()=>RecycleNeighbour(tile));
            menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};menu.Show(this,p);return;
        }
        add("Open images…","Ctrl+O",()=>Pick(false));add("Open folder…","Ctrl+Shift+O",()=>Pick(true));add("Paste","Ctrl+V",Paste);
        if(!editing){add("Favourites","Ctrl+L",Faves);add("Recent pictures","Ctrl+H",Recent);}
        if(HomeVisible)add("Edit background…","",()=>BeginBackdrop());
        if(gallery&&batch==null)SelectMenuTile(p);
        if(gallery&&picks.Count>0&&batch==null){
            menu.Items.Add(new ToolStripSeparator());
            add("Open selection","Enter",OpenPicks);
            if(picks.Count==2)add("Compare A/B","A",ComparePicks);
            add("Copy files","Ctrl+C",CopyPicks);
            add("Move to folder…","",()=>TransferPicks(true));
            add("Copy to folder…","",()=>TransferPicks(false));
            add("Add to favourites","",StarPicks);
            add("Export copies…","Ctrl+S",()=>{exportPanel=true;Invalidate();});
            menu.Items.Add(new ToolStripSeparator());
            int hidden=filter.Length==0?0:picks.Count-filtered.Count(picks.Contains);
            add(DeleteLabel+" ("+picks.Count+(hidden>0?", "+hidden+T(" hidden"):"")+")…","Del",RecycleGallery);
            add("Clear selection","Esc",ClearPicks);
        }
        if(photo!=null&&!gallery){
            menu.Items.Add(new ToolStripSeparator());
            add(editing?"Copy result":"Copy image","Ctrl+C",CopyPhoto);if(!pasted)add("Copy path","",()=>Clipboard.SetText(file));
            add(editing&&wallMode?"Apply wallpaper":"Save a copy…","Ctrl+S",SaveCopy);
            if(!editing)StopSlide();
            if(!pasted)add(editing?Local("Delete original…","Excluir original…","元画像を削除…"):DeleteLabel+"…",editing?"":"Del",RecycleCurrent);
            if(!editing){
                string ext=pasted?"":Path.GetExtension(file).ToLowerInvariant();
                bool isJpg=ext==".jpg"||ext==".jpeg";
                add("Save clean copy (strip EXIF)","",()=>SaveCleanCopy(isJpg?".jpg":".png",true));
                if(ext!=".png")add("Convert to PNG","",()=>SaveCleanCopy(".png",false));
                if(!isJpg)add("Convert to JPEG","",()=>SaveCleanCopy(".jpg",false));
            }
            menu.Items.Add(new ToolStripSeparator());
            add("Crop and resize","C",()=>Editor(false));add("Set wallpaper…","W",()=>Editor(true));
            add("Rotate right","R",()=>Rotate(false));
            add("Flip horizontal","H",()=>Flip(false));
            add("Flip vertical","V",()=>Flip(true));
            if(!editing){
                menu.Items.Add(new ToolStripSeparator());add("Browse folder","Tab",ShowFolder);add(sliding?"Pause slideshow":"Start slideshow","Space",Play);
                add(TopMost?"Unpin window":"Always on top","T",TogglePin);
                add(frameless?"Show bars":"Frameless mode","M",ToggleFrameless);
                add(reference==null?"Compare images":"End comparison","A",Compare);
                add(inspect?"Stop inspecting":"Inspect pixel colour","I",()=>{FullPixels();inspect=!inspect;Invalidate();});
                add(showInfo?"Hide image info":"Image info","O",()=>{showInfo=!showInfo;Invalidate();});
                if(!pasted)add("Rename…","F3",RenameCurrent);
                if(!pasted)add("Move to folder…","",()=>TransferCurrent(true));
                if(!pasted)add("Copy to folder…","",()=>TransferCurrent(false));
                if(!pasted)add("Use as background…","",()=>BeginBackdrop(file));
                if(!pasted)add("Use as start picture","",()=>{artSource=file;artX=artY=500;SaveArt();Say("Start picture saved");});
                add("Full screen","F11",Fullscreen);
            }else add("Back to viewer","Esc",()=>LeaveEdit(true));
        }
        if(!gallery&&!editing&&photo!=null&&!pasted&&RegexJpeg(file)){
            add(Local("Rotate JPEG copy right","Girar cópia JPEG à direita","元JPEGを右回転して保存"),"",()=>JpegCopy(false));
            add(Local("Rotate JPEG copy left","Girar cópia JPEG à esquerda","元JPEGを左回転して保存"),"",()=>JpegCopy(true));
        }
        menu.Items.Add(new ToolStripSeparator());add("Customise…","F2",Options);add("Keyboard shortcuts","F1",HelpKeys);
        menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};menu.Show(this,p);
    }

}
