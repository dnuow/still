using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
partial class Still {
    readonly Dictionary<string,string> bindings=new Dictionary<string,string>();
    string Mode{get{return backgroundOpen?"Background":settings?"Settings":guide?"Help":gallery?"Gallery":editing?"Editor":photo==null?"Start":"Viewer";}}
    static readonly string[] modes={"Viewer","Gallery","Editor","Start","Background","Settings","Help"};
    static readonly string[] defaults={"Open Gallery Strip Previous Next","Full Wall Edit Rotate Compare","Folder Copy Star"};
    string[][] order=defaults.Select(s=>s.Split(' ')).ToArray();
    HashSet<string> hiddenTools=new HashSet<string>();
    static readonly string[] gestures={"LeftClick","CtrlClick","ShiftClick","DoubleClick","RightClick","MiddleClick","XButton1","XButton2","WheelUp","WheelDown","CtrlWheelUp","CtrlWheelDown","AltDrag"};
    static string[] Actions(string mode){
        string common="F1 F2 Control+Oemcomma Escape Control+O Control+Shift+O Control+V Control+L Control+H";
        string all=mode=="Help"?"F1 Escape":mode=="Settings"?"F2 Escape Enter":mode=="Background"?"Escape Enter Space":
          common+(mode=="Viewer"?" Control+C Control+S Left Right PageUp PageDown Home End Tab Space Shift+Space F P Oemcomma OemPeriod OemOpenBrackets OemCloseBrackets O F3 G R Shift+R A H V T M Delete I B C W F5 Enter F11 D0 NumPad0 D1 NumPad1 Oemplus Add OemMinus Subtract":
          mode=="Editor"?" Control+Z Control+Shift+Z Control+Y Control+C Control+S Control+Shift+S R Shift+R H V C W D1 D2 D3 D4 D5 Left Right Up Down Shift+Left Shift+Right Shift+Up Shift+Down Enter Back":
          mode=="Gallery"?" Control+A Control+C Control+S Space Shift+Space Tab Back Enter A Left Right Up Down PageDown PageUp Home End Delete":" Enter T");
        return all.Split(' ').Concat(gestures.Where(g=>
            g=="ShiftClick"?mode=="Gallery":
            g=="CtrlClick"?mode=="Gallery"||mode=="Viewer":
            g=="DoubleClick"||g=="MiddleClick"||g=="XButton1"||g=="XButton2"||g=="AltDrag"?mode=="Viewer":
            g.Contains("Wheel")?mode!="Start"&&mode!="Help"&&mode!="Settings":true)).ToArray();
    }
    static Keys ParseKey(string code){
        Keys key=Keys.None;
        foreach(string part in code.Split('+'))key|=(Keys)Enum.Parse(typeof(Keys),part);
        return key;
    }
    static class KeyNames { internal static readonly Dictionary<Keys,string> Canonical=modes.SelectMany(Actions).Distinct().Where(s=>!gestures.Contains(s)).ToDictionary(ParseKey,s=>s); }
    static string Chord(Keys k){
        string name;if(KeyNames.Canonical.TryGetValue(k,out name))return name;
        return ((k&Keys.Control)!=0?"Control+":"")+((k&Keys.Shift)!=0?"Shift+":"")+((k&Keys.Alt)!=0?"Alt+":"")+(k&Keys.KeyCode);
    }
    string Mapped(string mode,string code){string v;return bindings.TryGetValue(mode+"/"+code,out v)?v:code;}
    void ReadWorkflow(){
        var lines=Read("workflow.ini");
        autoCheck=lines.Contains("updates");scaled=lines.Contains("scale");smart=lines.Contains("smart");
        foreach(var line in lines){
            var p=line.Split('=');
            if(p.Length!=2)continue;
            if(p[0]=="hidden")hiddenTools=new HashSet<string>(p[1].Split(' ').Where(s=>s.Length>0));
            for(int i=0;i<3;i++)if(p[0]=="bar"+i&&p[1].Split(' ').OrderBy(x=>x).SequenceEqual(defaults[i].Split(' ').OrderBy(x=>x)))order[i]=p[1].Split(' ');
            var parts=p[0].Split('/');
            if(parts.Length==2&&modes.Contains(parts[0])&&(p[1]=="-"||Actions(parts[0]).Contains(p[1])))bindings[p[0]]=p[1];
        }
    }
    void SaveWorkflow(){
        var lines=bindings.Select(k=>k.Key+"="+k.Value).ToList();
        if(autoCheck)lines.Add("updates");if(scaled)lines.Add("scale");if(smart)lines.Add("smart");
        lines.Add("hidden="+String.Join(" ",hiddenTools.Where(s=>s.Length>0)));
        for(int i=0;i<3;i++)lines.Add("bar"+i+"="+String.Join(" ",order[i]));
        Store("workflow.ini",lines);
    }
    bool replay;
    bool Remap(string code){
        if(replay||bindings.Count==0||batch!=null)return false;
        string dest=Mapped(Mode,code);
        if(dest==code)return false;
        replay=true;
        try{
            if(dest=="-")return true;
            if(!gestures.Contains(dest)){KeyAction(new KeyEventArgs(ParseKey(dest)));return true;}
            if(dest.Contains("Wheel"))Wheel(new MouseEventArgs(MouseButtons.None,0,mouse.X,mouse.Y,dest.EndsWith("Up")?120:-120),dest.StartsWith("Ctrl"));
            else if(dest=="AltDrag"){if(photo!=null&&!pasted&&!editing&&!gallery){dragFiles=new[]{file};DragOutside(new Point(-100,-100));}}
            else{
                MouseButtons b=dest=="RightClick"?MouseButtons.Right:dest=="MiddleClick"?MouseButtons.Middle:dest=="XButton1"?MouseButtons.XButton1:dest=="XButton2"?MouseButtons.XButton2:MouseButtons.Left;
                var e=new MouseEventArgs(b,1,mouse.X,mouse.Y,0);
                if(dest=="DoubleClick")OnMouseDoubleClick(e);
                else if(dest=="CtrlClick"||dest=="ShiftClick"){
                    var h=Over(mouse);
                    if(gallery&&h!=null&&painted.Contains(h.tip)){
                        int n=Array.IndexOf(filtered,h.tip);
                        if(n>=0)Mark(n,dest=="ShiftClick");
                    }else if(!gallery&&photo!=null&&!editing&&screen.Contains(mouse)){
                        FullPixels();var v=Pixel(mouse);if(v!=""){Clipboard.SetText(v.Substring(0,7));Say(T("Copied ")+v.Substring(0,7));}
                    }
                }else Press(e);
            }
            return true;
        }finally{replay=false;}
    }
    static string Pretty(string a){
        return a.Replace("Control+","Ctrl+").Replace("Oemcomma",",").Replace("OemPeriod",".").Replace("OemOpenBrackets","[").Replace("OemCloseBrackets","]").Replace("Oemplus","+").Replace("OemMinus","−");
    }
    string BindingName(string code,string mode){
        if(mode=="Editor"&&code.Length==2&&code[0]=='D'&&code[1]>='1'&&code[1]<='5')
            return T(new[]{"Crop","Draw","Arrow","Box","Redact"}[code[1]-'1']);
        if(mode=="Gallery"&&code=="Control+S")return T("Export copies");
        switch(code){
            case "Control+O":return T("Open image");case "Control+Shift+O":return T("Open folder");case "Control+V":return T("Paste image");
            case "Control+S":return T("Save a copy");case "Control+Shift+S":return T("Quick save");case "Control+Z":return T("Undo");
            case "Control+Y":case "Control+Shift+Z":return T("Redo");case "F2":return T("Customise");case "F1":return T("Keyboard shortcuts");
            case "C":return T("Crop");case "W":return T("Wallpaper");case "R":return T("Rotate right");case "Shift+R":return T("Rotate left   Shift+R");
            case "H":return T("Flip horizontal");case "V":return T("Flip vertical");case "G":return T("Filmstrip");case "F":return T("Favourite");
            case "Delete":return T("Move to Recycle Bin");case "F11":return T("Fullscreen");case "F3":return T("Rename");case "T":return T("Always on top");
            case "M":return T("Frameless mode");case "O":return T("Image info");case "A":return T("Compare images");
            case "Control+L":return T("Favourites");case "Control+H":return T("Recent pictures");
            case "Control+Oemcomma":return T("Customise");case "Escape":return T("Back");
            case "Control+A":return T("All matches");case "Control+C":return T("Copy");
            case "Tab":return T("Gallery");case "Space":return mode=="Gallery"?T("Select"):mode=="Background"?T("Show card"):T("Slideshow / GIF");
            case "Shift+Space":return mode=="Gallery"?T("Select range / mark"):T("Start slideshow");
            case "B":return T("Surround");case "I":return T("Inspect pixel colour");
            case "Enter":return T(mode=="Gallery"?"Open selection":mode=="Viewer"?"Fullscreen":mode=="Start"?"Open image":"Save");
            case "D1":case "NumPad1":return T("Actual size");case "D0":case "NumPad0":return T("Fit");
            case "Add":case "Oemplus":return T("Zoom")+" +";case "Subtract":case "OemMinus":return T("Zoom")+" −";
            case "Left":case "PageUp":return T("Previous");case "Right":case "PageDown":return T("Next");
            case "P":return T("Play / pause   P");case "Oemcomma":return T("Previous frame   ,");case "OemPeriod":return T("Next frame   .");
            case "OemOpenBrackets":return "GIF −";case "OemCloseBrackets":return "GIF +";
            case "F5":return Local("Reload","Recarregar","再読み込み");
            case "RightClick":return Local("Menu","Menu","メニュー");
            case "AltDrag":return Local("Drag file out","Arrastar arquivo","ファイルをドラッグ");
            case "DoubleClick":return T(cfg["dblclick"]);
            case "WheelUp":case "WheelDown":return mode=="Viewer"?T(cfg["wheel"]):T("Browse");
            case "XButton1":return T("Previous");case "XButton2":return T("Next");
            case "MiddleClick":return T("Fit");
            case "CtrlClick":return mode=="Gallery"?T("Select"):T("Inspect pixel colour");
            case "ShiftClick":return T("Select range / mark");
            default:return code;
        }
    }
    string Shortcut(string key){
        if(bindings.Count==0||String.IsNullOrEmpty(key))return key;
        string a=key=="Del"?"Delete":key.Replace("Ctrl+","Control+");
        string prefix=Mode+"/";
        foreach(var p in bindings)if(p.Value==a&&p.Key.StartsWith(prefix))return p.Key.Substring(prefix.Length).Replace("Control+","Ctrl+");
        return bindings.ContainsKey(prefix+a)?"":key;
    }
    static string OptionKey(string name){
        switch(name){
            case "Wall":return "wall";case "Edit":return "crop";case "Rotate":return "rotate";
            case "Compare":return "compare";case "Folder":return "folder";case "Copy":return "copy";default:return null;
        }
    }
    void Workflow(){
        using(var form=new WorkflowDialog(this,T("Customise"),690,512))
        using(var scopeMenu=ChoiceMenu()){
            var panels=new List<Panel>();
            var buttons=new List<MetalKey>();
            Action<int> show=index=>{
                for(int i=0;i<panels.Count;i++){
                    panels[i].Visible=i==index;
                    buttons[i].selected=i==index;
                    buttons[i].Invalidate();
                }
            };
            Func<string,Panel> page=name=>{
                int i=panels.Count;
                var p=new Panel{Bounds=new Rectangle(15,76,660,380),BackColor=Rgb(0x292b30)};
                var b=new MetalKey(this){Bounds=new Rectangle(15+i*221,44,218,27),FlatStyle=FlatStyle.Flat,Text=name,UseMnemonic=false};
                b.FlatAppearance.BorderColor=ink;b.Click+=delegate{show(i);};
                panels.Add(p);buttons.Add(b);form.Controls.Add(p);form.Controls.Add(b);show(0);return p;
            };
            Action<Control,string,int,int,int,Action> btn=(parent,title,x,y,w,act)=>{
                var b=new MetalKey(this){Text=title,Bounds=new Rectangle(x,y,w,27),primary=title==T("Save")};
                b.FlatAppearance.BorderColor=Rgb(0x575a60);b.Click+=delegate{try{act();}catch(Exception ex){MessageBox.Show(form,ex.Message);}};parent.Controls.Add(b);
            };
            var keys=page(Local("Keys & mouse","Teclas e mouse","キーとマウス"));
            int scope=0;
            string[] screens={Local("Viewer","Visualizador","ビューアー"),T("Gallery"),Local("Editor","Editor","編集"),T("Start"),T("Background"),Local("Settings","Ajustes","設定"),Local("Help","Ajuda","ヘルプ")};
            var picker=new MetalKey(this){Text=screens[0],Bounds=new Rectangle(14,10,182,27),arrow=true,ForeColor=light};
            keys.Controls.Add(picker);
            var list=new BindingGrid(this){Bounds=new Rectangle(14,72,630,253)};
            int left=24;
            foreach(var text in new[]{T("Defaults"),Local("Action","Ação","操作"),Local("Binding","Atalho","割り当て")}){
                keys.Controls.Add(new Label{Bounds=new Rectangle(left,49,174,22),Text=text,ForeColor=signal});
                left+=left==24?182:215;
            }
            keys.Controls.Add(list);
            Action refresh=()=>{
                list.rows.Clear();string m=modes[scope];
                foreach(string a in Actions(m)){
                    var pair=bindings.FirstOrDefault(k=>k.Key.StartsWith(m+"/")&&k.Value==a);
                    string assigned=pair.Key!=null?pair.Key.Split('/')[1]:Mapped(m,a)==a?a:"—";
                    list.rows.Add(new[]{a,BindingName(a,m),assigned});
                }
                list.SelectRow(0);
            };
            Action<int> selectScope=index=>{
                scope=index;
                picker.Text=screens[index];
                for(int i=0;i<scopeMenu.Items.Count;i++)
                    StyleChoice((ToolStripMenuItem)scopeMenu.Items[i],i==scope);
                refresh();
            };
            for(int i=0;i<screens.Length;i++){
                int index=i;
                scopeMenu.Items.Add(new ToolStripMenuItem(screens[i],null,delegate{selectScope(index);}));
            }
            scopeMenu.MinimumSize=new Size(picker.Width,0);
            picker.Click+=delegate{scopeMenu.Show(picker,new Point(0,picker.Height));};
            selectScope(0);
            Action<string> assign=code=>{
                if(list.selected<0)return;
                var row=list.rows[list.selected];string prefix=modes[scope]+"/",a=row[0],prior=row[2];
                if(prior==code)return;
                if(a=="Delete"&&gestures.Contains(code)&&MessageBox.Show(form,T("Move to Recycle Bin")+" · "+code+"?",T("Customise"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                if(code!="-"&&Mapped(modes[scope],code)!="-"&&Actions(modes[scope]).Contains(Mapped(modes[scope],code))&&
                    MessageBox.Show(form,code+" → "+a+"?",T("Customise"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                if(prior!="—")bindings[prefix+prior]="-";
                if(code!="-")bindings[prefix+code]=a;
                int index=list.selected;refresh();list.SelectRow(index);
            };
            Action capture=()=>{
                if(list.selected<0)return;
                using(var f=new WorkflowDialog(this,Local("Press a shortcut","Pressione um atalho","キーを押してください"),380,108){recording=true,KeyPreview=true}){
                    f.Controls.Add(new Label{Bounds=new Rectangle(1,32,378,74),TextAlign=ContentAlignment.MiddleCenter,Text=list.rows[list.selected][1],ForeColor=signal});
                    string code=null;
                    f.KeyDown+=(s,e)=>{e.SuppressKeyPress=true;if(e.KeyCode!=Keys.ControlKey&&e.KeyCode!=Keys.ShiftKey&&e.KeyCode!=Keys.Menu){code=Chord(e.KeyData);f.Close();}};
                    f.ShowDialog(form);if(code!=null)assign(code);
                }
            };
            list.DoubleClick+=delegate{capture();};
            btn(keys,Local("Set key","Tecla","キー設定"),14,338,114,capture);
            var mouseMenu=new ContextMenuStrip{Renderer=new MenuPaint{accent=signal},ForeColor=light};
            foreach(string gesture in gestures){string name=gesture;mouseMenu.Items.Add(name,null,delegate{assign(name);});}
            btn(keys,Local("Mouse","Mouse","マウス"),136,338,110,()=>mouseMenu.Show(Cursor.Position));
            btn(keys,T("Clear"),254,338,110,()=>assign("-"));
            btn(keys,T("Defaults"),520,338,124,()=>{foreach(var k in bindings.Keys.Where(k=>k.StartsWith(modes[scope]+"/")).ToArray())bindings.Remove(k);refresh();});
            var tools=page(T("Buttons"));
            var boxes=new ToolList[3];
            for(int i=0;i<3;i++){
                int j=i,x=14+i*213;
                tools.Controls.Add(new Label{Text=new[]{Local("Top left","Topo esquerdo","左上"),Local("Top right","Topo direito","右上"),Local("Bottom","Base","下部")}[i],Bounds=new Rectangle(x,17,187,24)});
                var box=boxes[i]=new ToolList(this){BorderStyle=BorderStyle.None,Bounds=new Rectangle(x,48,198,210),BackColor=dark,ForeColor=light};
                tools.Controls.Add(box);
                foreach(string name in order[i]){
                    string title=T(name=="Wall"?"Wallpaper":name=="Star"?"Favourite":name=="Full"?"Fullscreen":name);
                    box.Items.Add(title);
                    if(!hiddenTools.Contains(name)&&(OptionKey(name)==null||On(OptionKey(name))))box.shown.Add(title);
                }
                Action<int> move=d=>{
                    int a=box.SelectedIndex,b=a+d;if(a<0||b<0||b>=box.Items.Count)return;
                    var item=box.Items[a];
                    box.Items.RemoveAt(a);box.Items.Insert(b,item);box.SelectedIndex=b;
                    string tmp=order[j][a];order[j][a]=order[j][b];order[j][b]=tmp;
                };
                btn(tools,"↑",x,284,95,()=>move(-1));btn(tools,"↓",x+103,284,95,()=>move(1));
            }
            var extra=page(Local("Workflow","Preferências","動作設定"));
            Func<int,string,bool,CheckBox> option=(y,label,on)=>{
                var c=new MetalToggle(this){Bounds=new Rectangle(18,y,618,32),Text=label,Checked=on};extra.Controls.Add(c);return c;};
            var updates=option(16,Local("Check GitHub daily for new versions","Buscar novas versões no GitHub diariamente","毎日GitHubで新しいバージョンを確認"),autoCheck);
            var scaleOpt=option(58,Local("Windows display scaling (restart required)","Escala do Windows (reinicie)","Windowsの表示倍率を使用（要再起動）"),scaled);
            var quality=option(100,Local("Adaptive JPEG quality up to the configured limit","Qualidade JPEG adaptável até o limite escolhido","JPEG画質を設定値の範囲で自動調整"),smart);
            btn(extra,Local("Check now","Verificar agora","今すぐ確認"),18,150,180,()=>CheckRelease(true));
            btn(extra,Local("Import appearance","Importar aparência","外観を読み込む"),18,238,210,()=>Preset(false));
            btn(extra,Local("Export appearance","Exportar aparência","外観を書き出す"),242,238,210,()=>Preset(true));
            btn(form,T("Cancel"),514,476,81,()=>form.Close());
            btn(form,T("Save"),598,476,81,()=>{
                hiddenTools.Clear();
                for(int i=0;i<3;i++)for(int a=0;a<order[i].Length;a++){
                    string name=order[i][a],k=OptionKey(name);
                    if(k!=null)cfg[k]=boxes[i].shown.Contains(boxes[i].Items[a].ToString())?"On":"Off";
                    else if(!boxes[i].shown.Contains(boxes[i].Items[a].ToString()))hiddenTools.Add(name);
                }
                SaveConfig();
                autoCheck=updates.Checked;scaled=scaleOpt.Checked;smart=quality.Checked;SaveWorkflow();form.DialogResult=DialogResult.OK;
            });
#if TEST
            if(test){
                list.SelectRow(list.rows.Count-1);
                if(list.selected!=list.rows.Count-1)throw new InvalidOperationException();
                list.SelectRow(0);
                form.preview=true;form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;
                form.Location=new Point(-16000,-16000);form.Show();
                scopeMenu.Items[1].PerformClick();
                if(scope!=1||list.rows.Count!=Actions("Gallery").Length)throw new InvalidOperationException("Scope picker");
                for(int i=0;i<scopeMenu.Items.Count;i++){
                    var menuOption=(ToolStripMenuItem)scopeMenu.Items[i];
                    if(menuOption.ShortcutKeyDisplayString!=(i==1?"●":"")||menuOption.ForeColor!=(i==1?accent:light))
                        throw new InvalidOperationException("Stale dropdown selection");
                }
                scopeMenu.Items[0].PerformClick();
                list.Exercise();
                for(int i=0;i<panels.Count;i++){
                    show(i);
                    using(var image=new Bitmap(form.Width,form.Height)){
                        form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                        image.Save("workflow"+i+".png");
                    }
                }
                mouseMenu.Dispose();return;
            }
#endif
            if(form.ShowDialog(this)!=DialogResult.OK){
                bindings.Clear();hiddenTools.Clear();order=defaults.Select(s=>s.Split(' ')).ToArray();ReadWorkflow();
            }
            mouseMenu.Dispose();Invalidate();
        }
    }
}
