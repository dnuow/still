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
          mode=="Editor"?" Control+Z Control+Shift+Z Control+Y Control+C Control+S Control+Shift+S R Shift+R H V C W D1 D2 D3 D4 D5 D6 D7 Left Right Up Down Shift+Left Shift+Right Shift+Up Shift+Down Enter Back":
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
        autoCheck=lines.Contains("updates");autoInstall=autoCheck&&lines.Contains("install");scaled=lines.Contains("scale");smart=lines.Contains("smart");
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
        if(autoCheck)lines.Add("updates");if(autoCheck&&autoInstall)lines.Add("install");if(scaled)lines.Add("scale");if(smart)lines.Add("smart");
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
        if(mode=="Editor"&&code.Length==2&&code[0]=='D'&&code[1]>='1'&&code[1]<='7')
            return T(new[]{"Crop","Draw","Arrow","Box","Redact","Pixelate","Blur"}[code[1]-'1']);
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
    Dictionary<string,string> oldBindings;
    string[][] oldOrder;
    HashSet<string> oldHidden;
    bool oldAuto,oldScale,oldSmart;
    Backdrop oldBackdrop;
    int toolBar,scope,firstAction,selectedAction;
    string[] scopeActions=Actions("Viewer");
    void BeginPreferences(){
        oldBindings=new Dictionary<string,string>(bindings);
        oldOrder=order.Select(row=>row.ToArray()).ToArray();
        oldHidden=new HashSet<string>(hiddenTools);
        oldInstall=autoInstall;oldAuto=autoCheck;oldScale=scaled;oldSmart=smart;
        oldBackdrop=back;
    }
    void FinishPreferences(bool keep){
        if(keep){
            SaveWorkflow();
            if(!autoInstall&&!manualInstall)DiscardPending();
            if(autoCheck&&(!oldAuto||autoInstall&&!oldInstall)&&!test){
                Store("update-day",new string[0]);
                CheckRelease(false);
            }
            if(back!=oldBackdrop)SaveBackdrop();
        }else{
            bindings.Clear();foreach(var pair in oldBindings)bindings.Add(pair.Key,pair.Value);
            order=oldOrder;hiddenTools=oldHidden;
            autoInstall=oldInstall;autoCheck=oldAuto;scaled=oldScale;smart=oldSmart;
            if(back!=oldBackdrop){back=oldBackdrop;DropScenery();}
        }
        oldBindings=null;oldOrder=null;oldHidden=null;oldBackdrop=null;
    }
    bool ToolVisible(string name){
        string k=OptionKey(name);
        return !hiddenTools.Contains(name)&&(k==null||On(k));
    }
    void SetTool(string name,bool visible){
        string k=OptionKey(name);
        if(k!=null)cfg[k]=visible?"On":"Off";
        if(visible||k!=null)hiddenTools.Remove(name);else hiddenTools.Add(name);
        Invalidate();
    }
    void MoveTool(int i,int delta){
        var row=order[toolBar];int j=i+delta;
        if(j<0||j>=row.Length)return;
        string tmp=row[i];row[i]=row[j];row[j]=tmp;Invalidate();
    }
    void DrawTools(int x,int y){
        var titles=new[]{Local("Top left","Topo esq.","左上"),Local("Top right","Topo dir.","右上"),Local("Bottom","Base","下部")};
        for(int i=0;i<3;i++){
            int n=i;
            Button(new Rectangle(x+i*108,y,106,27),titles[i],()=>{toolBar=n;Invalidate();},toolBar==i);
        }
        y+=43;
        var row=order[toolBar];
        for(int i=0;i<row.Length;i++,y+=39){
            int n=i;string name=row[i];
            string title=name=="Wall"?"Wallpaper":name=="Star"?"Favourite":name=="Full"?"Fullscreen":name;
            Label(title,new Rectangle(x,y,129,27),light);
            TogglePair(x+132,y,ToolVisible(name),v=>SetTool(name,v));
            Button(new Rectangle(x+247,y,36,27),"",i==0?null:(Action)(()=>MoveTool(n,-1)),false,"","up");
            Button(new Rectangle(x+286,y,36,27),"",i==row.Length-1?null:(Action)(()=>MoveTool(n,1)),false,"","down");
        }
        Rule(x,y,322);
        Button(new Rectangle(x,y+14,322,27),Local("Reset this toolbar","Restaurar esta barra","このツールバーをリセット"),()=>{
            order[toolBar]=defaults[toolBar].Split(' ');
            foreach(string name in order[toolBar])SetTool(name,true);
        });
    }
    void PickScope(int index){
        scope=index;selectedAction=firstAction=0;scopeActions=Actions(modes[index]);Invalidate();
    }
    string Assigned(string action){return Assigned(action,modes[scope]);}
    string Assigned(string action,string mode){
        string prefix=mode+"/";
        foreach(var p in bindings)if(p.Key.StartsWith(prefix)&&p.Value==action)return p.Key.Substring(prefix.Length);
        return Mapped(mode,action)==action?action:"—";
    }
    void AssignShortcut(string code){
        string a=scopeActions[selectedAction],prior=Assigned(a),prefix=modes[scope]+"/";
        if(prior==code)return;
        if(a=="Delete"&&gestures.Contains(code)&&MessageBox.Show(this,T("Move to Recycle Bin")+" · "+code+"?",T("Customise"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        if(code!="-"&&scopeActions.Contains(Mapped(modes[scope],code))&&
            MessageBox.Show(this,code+" → "+a+"?",T("Customise"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        if(prior!="—")bindings[prefix+prior]="-";
        if(code!="-")bindings[prefix+code]=a;
        Invalidate();
    }
    void CaptureShortcut(){
        string action=scopeActions[selectedAction];
        using(var f=new WorkflowDialog(this,Local("Set shortcut","Definir atalho","キー設定"),408,157){recording=true,KeyPreview=true}){
            Action<int,string,string> field=(y,label,value)=>{
                f.Controls.Add(new Label{Bounds=new Rectangle(18,y,120,25),TextAlign=ContentAlignment.MiddleLeft,Text=label,ForeColor=muted});
                f.Controls.Add(new Label{Bounds=new Rectangle(140,y,250,25),TextAlign=ContentAlignment.MiddleRight,Text=value,ForeColor=signal,UseMnemonic=false});
            };
            field(41,Local("Action","Ação","操作"),BindingName(action,modes[scope]));
            field(67,Local("Current shortcut","Atalho atual","現在のキー"),Pretty(Assigned(action)));
            f.Controls.Add(new Label{Bounds=new Rectangle(14,103,380,39),BackColor=dark,TextAlign=ContentAlignment.MiddleCenter,
                Text=Local("Press the new shortcut   ·   Esc to cancel","Pressione o novo atalho   ·   Esc para cancelar","新しいキーを押してください   ·   Esc でキャンセル")});
            string code=null;
            f.KeyDown+=(s,e)=>{
                e.SuppressKeyPress=true;
                if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.Menu||e.KeyCode==Keys.LWin||e.KeyCode==Keys.RWin)return;
                if(e.KeyData!=Keys.Escape)code=Chord(e.KeyData);
                f.Close();
            };
#if TEST
            if(test){
                f.preview=true;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-16000,-16000);f.Show();
                using(var image=new Bitmap(f.Width,f.Height)){
                    f.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                    image.Save("shortcut.png");
                }
                return;
            }
#endif
            f.ShowDialog(this);if(code!=null)AssignShortcut(code);
        }
    }

    void ChoiceList(Rectangle r,string[] values,int selected,Action<int> choose){
        var menu=ChoiceMenu();
        for(int i=0;i<values.Length;i++){
            int index=i;
            var item=new ToolStripMenuItem(values[i],null,delegate{choose(index);});
            StyleChoice(item,i==selected);menu.Items.Add(item);
        }
        FitChoices(menu,r.Width);
        menu.Closed+=delegate{BeginInvoke((Action)menu.Dispose);};
        menu.Show(this,new Point(r.X,r.Bottom));
    }
    int ActionCount{get{return Math.Max(1,(H-333)/26);}}
    void SelectAction(int index){
        selectedAction=Limit(index,0,scopeActions.Length-1);
        firstAction=Limit(firstAction,Math.Max(0,selectedAction-ActionCount+1),Math.Min(selectedAction,Math.Max(0,scopeActions.Length-ActionCount)));
        Invalidate();
    }
    void DrawShortcuts(int x,int y){
        string[] screens={Local("Viewer","Visualizador","ビューアー"),T("Gallery"),Local("Editor","Editor","編集"),T("Start"),T("Background"),Local("Settings","Ajustes","設定"),Local("Help","Ajuda","ヘルプ")};
        var picker=new Rectangle(x,y,180,27);
        Button(picker,screens[scope],()=>ChoiceList(picker,screens,scope,PickScope));
        Glyph("next",picker.Right-22,y+5,signal);
        Button(new Rectangle(x+188,y,134,27),Local("Reset shortcuts","Repor atalhos","キーをリセット"),()=>{
            foreach(var k in bindings.Keys.Where(k=>k.StartsWith(modes[scope]+"/")).ToArray())bindings.Remove(k);
            Invalidate();
        });
        y+=32;
        Label(Local("Action","Ação","操作"),new Rectangle(x+7,y,156,22),muted);
        Label(Local("Binding","Atalho","割り当て"),new Rectangle(x+168,y,147,22),muted,font,2);
        y+=24;
        firstAction=Limit(firstAction,Math.Max(0,selectedAction-ActionCount+1),Math.Min(selectedAction,Math.Max(0,scopeActions.Length-ActionCount)));
        int end=Math.Min(scopeActions.Length,firstAction+ActionCount);
        for(int i=firstAction;i<end;i++,y+=26){
            int n=i;var r=new Rectangle(x,y,322,26);
            bool active=i==selectedAction;
            Box(r,active?Mix(dark,signal,24):r.Contains(mouse)?Rgb(0x34363b):i%2==0?Rgb(0x1d1f23):dark);
            if(active)Box(new Rectangle(x,y,3,26),signal);
            string a=scopeActions[i],title=BindingName(a,modes[scope]),value=Pretty(Assigned(a));
            Label(title,new Rectangle(x+7,y,166,26),light,font,0,true);
            Label(value,new Rectangle(x+175,y,140,26),active?signal:light,font,2,true);
            Hot(r,()=>SelectAction(n),title+" · "+Pretty(a));
        }
        y=H-123;
        Button(new Rectangle(x,y,43,27),"",firstAction==0?null:(Action)(()=>SelectAction(firstAction-ActionCount)),false,"","up");
        Label((firstAction+1)+"–"+end+" / "+scopeActions.Length,new Rectangle(x+44,y,234,27),muted,font,1);
        Button(new Rectangle(x+279,y,43,27),"",end==scopeActions.Length?null:(Action)(()=>SelectAction(end)),false,"","down");
        y+=36;
        Button(new Rectangle(x,y,106,27),Local("Set key","Tecla","キー設定"),CaptureShortcut);
        var m=new Rectangle(x+109,y,105,27);
        Button(m,Local("Mouse","Mouse","マウス"),()=>ChoiceList(m,gestures,Array.IndexOf(gestures,Assigned(scopeActions[selectedAction])),i=>AssignShortcut(gestures[i])));
        Button(new Rectangle(x+217,y,105,27),"Clear",()=>AssignShortcut("-"));
    }
}
