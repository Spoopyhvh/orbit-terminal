using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

internal static class Term {
    [StructLayout(LayoutKind.Sequential)]
    internal struct Coord {
        internal short X,Y;
        internal Coord(int x,int y){X=(short)x;Y=(short)y;}
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { internal short Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Info {
        internal Coord Size,Cursor;
        internal ushort Attributes;
        internal Rect Window;
        internal Coord Max;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Cell { internal ushort U,Color; }
    [DllImport("kernel32")] internal static extern IntPtr GetStdHandle(int id);
    [DllImport("kernel32")] internal static extern bool GetConsoleMode(IntPtr h,out uint m);
    [DllImport("kernel32")] internal static extern bool GetConsoleScreenBufferInfo(IntPtr h,out Info i);
    [DllImport("kernel32")] internal static extern bool ReadConsoleOutputW(IntPtr h,[Out] Cell[] cells,Coord size,Coord at,ref Rect r);
    [DllImport("kernel32")] internal static extern bool WriteConsoleOutputW(IntPtr h,Cell[] cells,Coord size,Coord at,ref Rect r);
    [DllImport("kernel32",CharSet=CharSet.Unicode)] internal static extern bool WriteConsoleW(IntPtr h,string s,int n,out int count,IntPtr reserved);
}

internal sealed class Menu {
    internal int Left,Top,Right,Bottom,Body,Stage,First,Selected;
    internal bool Advanced,Reasoning;
    internal string Caption;
    static readonly Regex Family=new Regex(@"\bGPT[- ]\d+(?:\.\d+)?[- ](Astra|Luna|Terra|Sol)\b", RegexOptions.IgnoreCase);
    static readonly Regex Row=new Regex(@"^\s*(?:›\s*)?\d+\.\s+");
    static readonly Regex Level=new Regex(@"^(Low|Medium|High|Extra high|Max|Ultra|Persistent|More reasoning|Minimal|None)\b",RegexOptions.IgnoreCase);
    static int BodyOf(string s){
        var m=Family.Match(s);
        return Array.IndexOf(new[]{"luna","terra","sol","astra"},m.Groups[1].Value.ToLowerInvariant());
    }
    internal static Menu Parse(string[] lines,int prior){
        int footer=-1,head=-1,selected=-1;
        int w=lines[0].Length;
        if(w<68)return null;
        for(int i=lines.Length-1;i>=0;i--){
            string t=lines[i].Trim();
            if(footer<0){
                if(t.StartsWith("enter ",StringComparison.Ordinal)&&t.Contains("esc back"))footer=i;
                else if(t.Length>0&&i<lines.Length-1)return null;
                continue;
            }
            if(t.StartsWith("›",StringComparison.Ordinal)&&Row.IsMatch(t)){
                if(selected>=0)return null;
                selected=i;
            }
            if(t=="Select Model and Effort"||t=="Advanced Reasoning"||
               t.StartsWith("Select Reasoning Level for GPT-",StringComparison.OrdinalIgnoreCase)||
               t=="Select a Model for Persistent Mode"){head=i;break;}
            if(footer-i>32)return null;
        }
        if(head<0||selected<=head||footer-selected<1)return null;
        string title=lines[head].Trim();
        string choice=Row.Replace(lines[selected].TrimStart(),"");
        bool advanced=title=="Advanced Reasoning",reason=advanced||title.StartsWith("Select Reasoning",StringComparison.Ordinal);
        int body=advanced?prior:BodyOf(reason?title:choice);
        if(body<0)return null;
        int stage=body==3?5:3;
        if(title.Contains("Persistent Mode"))stage=6;
        if(reason){
            string value=Level.Match(choice).Value.ToLowerInvariant();
            switch(value){
                case "minimal":case "none":case "low":stage=0;break;
                case "medium":stage=1;break;
                case "high":stage=2;break;
                case "extra high":stage=3;break;
                case "more reasoning":case "max":stage=4;break;
                case "ultra":stage=5;break;
                case "persistent":stage=6;break;
                default:return null;
            }
        }
        if(stage==6&&body!=3)return null;
        int first=head+1;
        while(first<footer&&!Row.IsMatch(lines[first]))first++;
        int top=head+1;
        for(int i=head+1;i<first;i++)if(lines[i].Trim().Length!=0)top=i+1;
        if(first>selected||footer-top<4)return null;
        int left=0;
        int right=w;
        // Leave the actual Codex names, keyboard shortcuts, header and warnings in place.
        for(int i=first;i<footer;i++){
            var line=lines[i].TrimStart();
            if(line.Contains("⚠")||line.StartsWith("Warning:",StringComparison.Ordinal))return null;
            if(Row.IsMatch(line)){
                var label=Row.Replace(line,"");
                var name=(reason?Level:Family).Match(label);
                if(!name.Success||name.Index!=0){
                    if(reason||!label.StartsWith("GPT",StringComparison.OrdinalIgnoreCase))return null;
                    int endOfName=label.IndexOf("  ",StringComparison.Ordinal);
                    if(endOfName<0)return null;
                    left=Math.Max(left,lines[i].Length-label.Length+endOfName+1);
                    continue;
                }
                int end=lines[i].Length-label.Length+name.Length;
                if(label.StartsWith("More reasoning",StringComparison.Ordinal))end++;
                var tags=Regex.Match(lines[i].Substring(end),@"^(?: \((?:default|current)\))*");
                end+=tags.Length;
                if(end>=w||lines[i][end]!=' ')return null;
                left=Math.Max(left,end+1);
            }
        }
        if(left<8||right-left<26)return null;
        int next=selected+1;
        while(next<footer&&!Row.IsMatch(lines[next]))next++;
        var caption=new StringBuilder();
        for(int i=selected;i<next;i++){
            if(i>selected&&(i==footer-1||lines[i].Substring(0,left).Trim().Length>0))break;
            var piece=lines[i].Substring(left).Trim();
            if(piece.Length>0){if(caption.Length>0)caption.Append(' ');caption.Append(piece);}
        }
        return new Menu{Top=top,First=first,Left=left,Right=right,Bottom=footer,Selected=selected,
                        Body=body,Stage=stage,Reasoning=reason,Advanced=advanced,Caption=caption.ToString()};
    }
}

internal static class Pixels {
    const int W=56,H=34;
    static readonly byte[] RGB=Load();
    static byte[] Load(){
        using(var s=typeof(Pixels).Assembly.GetManifestResourceStream("orbit.rgb"))
        using(var br=new BinaryReader(s)){
            if(s.Length!=W*H*3*32*25)throw new InvalidDataException();
            return br.ReadBytes((int)s.Length);
        }
    }
    internal static int Sample(int body,int stage,int tick,int x,int y,int width,int height){
        int frame=tick%62;frame=Math.Min(frame,62-frame);
        // Crop the outer star field before reducing a compact menu to a few rows.
        double zoom=height<14?1.46:height<22?1.23:1.0;
        double dx=(x+.5-width*.5)*W/(width*zoom);
        double dy=(y+.5-height*.5)*H/(height*zoom);
        int px=(int)(W*.5+dx),py=(int)(H*.5+dy);
        int i=(((body*6+stage)*32+frame)*W*H+py*W+px)*3;
        // Keep the sub-cell stellar core visible between sample centers.
        if(body==3&&stage<=3&&Math.Abs(dx)<13&&Math.Abs(dy)<9){
            double r2=dx*dx+dy*dy;
            double flare=1+.09*Math.Sin(tick*.26);
            double glow=flare*(395*Math.Exp(-r2/2.9)+58*Math.Exp(-r2/22)
                +88*Math.Exp(-dy*dy*.75-Math.Abs(dx)*.24)
                +40*Math.Exp(-dx*dx*.7-Math.Abs(dy)*.39));
            double gain=1+.72*Math.Exp(-r2/90);
            return Math.Min(255,(int)(RGB[i]*gain+glow))<<16
                 | Math.Min(255,(int)(RGB[i+1]*gain+glow*.91))<<8
                 | Math.Min(255,(int)(RGB[i+2]*gain+glow*1.20));
        }
        // Quantize deep space to bound the number of VT color changes.
        if(RGB[i+2]<23&&RGB[i]<16&&RGB[i+1]<16)return 0x060a13;
        return RGB[i]<<16|RGB[i+1]<<8|RGB[i+2];
    }
    static void Color(StringBuilder s,int v,bool bg){
        s.Append(bg?"\x1b[48;2;":"\x1b[38;2;").Append(v>>16).Append(';').Append((v>>8)&255).Append(';').Append(v&255).Append('m');
    }
    internal static string[] Wrap(string text,int cols){
        var lines=new System.Collections.Generic.List<string>();
        string row="";
        foreach(var word in text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)){
            if(word.Length>cols||word.Any(c=>Char.IsControl(c)||c>=0x2e80))return null;
            if(row.Length+1+word.Length>cols&&row.Length>0){lines.Add(row);row="";}
            row+=(row.Length==0?"":" ")+word;
        }
        if(row.Length>0)lines.Add(row);
        return lines.ToArray();
    }
    internal static string Draw(Menu m,int tick,char[] paint,bool hd=false,bool detail=true){
        int width=m.Right-m.Left,height=m.Bottom-m.Top;
        string[] lines=Wrap(m.Caption,width-3);
        if(lines==null||height-lines.Length<4)return null;
        int area=height-Math.Max(lines.Length,height>=12||m.Advanced?2:1);
        if(area<4)return null;
        int rows=Math.Min(17,Math.Min(area,width*17/56));
        int cols=Math.Min(width,rows*56/17);
        int left=(width-cols)/2,top=(area-rows)/2;
        string image=hd?Sixel.Place(m,tick,area):"";
        if(detail)Sixel.Load(m.Body*6+m.Stage);
        var s=new StringBuilder(width*height*22);
        s.Append("\u001b7\x1b[0m");
        for(int y=0;y<height;y++){
            s.Append("\x1b[").Append(m.Top+1+y).Append(';').Append(m.Left+1).Append('H');
            int lastFg=-1,lastBg=-1;
            for(int x=0;x<width;x++){
                int fg=0x060a13,bg=fg;
                char c='\u2580';
                if(y>=height-lines.Length){
                    var label=lines[y-height+lines.Length];int ix=x-(width-label.Length)/2;
                    if(ix>=0&&ix<label.Length&&label[ix]!=' '){c=label[ix];fg=0x76edff;}
                }else if(image.Length==0&&x>=left&&x<left+cols&&y>=top&&y<top+rows){
                    if(detail)c=Sixel.Quad(m.Body*6+m.Stage,tick,x-left,y-top,cols,rows,out fg,out bg);
                    else{
                        fg=Sample(m.Body,m.Stage,tick,x-left,2*(y-top),cols,rows*2);
                        bg=Sample(m.Body,m.Stage,tick,x-left,2*(y-top)+1,cols,rows*2);
                    }
                }
                if(fg!=lastFg)Color(s,fg,false);
                if(bg!=lastBg)Color(s,bg,true);
                s.Append(c);paint[y*width+x]=c;lastFg=fg;lastBg=bg;
            }
        }
        s.Append(image);
        return s.Append("\x1b[0m\u001b8").ToString();
    }
}

// One console shared with a foreground child. No input hooks, pipes, keystroke
// forwarding, persistent output capture or changes to Codex's configuration.
internal sealed class Decoration {
    readonly IntPtr output=Term.GetStdHandle(-11);
    readonly Stopwatch clock=Stopwatch.StartNew();
    Term.Rect old;
    Term.Cell[] under;
    char[] paint;
    Term.Cell[] marks;
    bool Ours(Term.Cell cell,int i){
        return cell.U==paint[i]&&((paint[i]>=0x2580&&paint[i]<=0x259f)||(marks!=null&&marks[i].Color==cell.Color));
    }
    string title;
    int previous=-1;
    bool hd=Sixel.Enabled();
    bool detail=Environment.GetEnvironmentVariable("CODEX_ORBIT_GRAPHICS")!="blocks";
    int oldWidth,oldHeight;
    internal bool Drawing {get{return under!=null;}}
    internal static string[] Lines(Term.Cell[] cells,int w,int h){
        var rows=new string[h];var line=new char[w];
        for(int y=0;y<h;y++){
            for(int x=0;x<w;x++)line[x]=(char)cells[y*w+x].U;
            rows[y]=new string(line);
        }
        return rows;
    }
    static int Height(Term.Rect r){return r.Bottom-r.Top+1;}
    static int Width(Term.Rect r){return r.Right-r.Left+1;}
    internal void Clear(bool restore=false){
        if(under==null)return;
        var r=old;int w=Width(r),h=Height(r);
        var now=new Term.Cell[w*h];var size=new Term.Coord(w,h);
        if(Term.ReadConsoleOutputW(output,now,size,new Term.Coord(),ref r)&&Width(r)==w&&Height(r)==h){
            // Leave native repaints alone, including letters matching the old caption.
            for(int y=0;y<h;y++){
                int begin=-1;
                for(int x=0;x<=w;x++){
                    if(x<w&&Ours(now[y*w+x],y*w+x)){
                        if(!restore)under[y*w+x]=new Term.Cell{U=32,Color=7};
                        if(begin<0)begin=x;continue;
                    }
                    if(begin<0)continue;
                    var row=new Term.Rect{Left=(short)(r.Left+begin),Right=(short)(r.Left+x-1),Top=(short)(r.Top+y),Bottom=(short)(r.Top+y)};
                    Term.WriteConsoleOutputW(output,under,size,new Term.Coord(begin,y),ref row);
                    begin=-1;
                }
            }
        }
        under=null;paint=null;marks=null;title=null;Sixel.Release();
    }
    internal void Paint(){
        Term.Info info;uint mode;
        if(!Term.GetConsoleMode(output,out mode)||(mode&4)==0||!Term.GetConsoleScreenBufferInfo(output,out info)){Clear();return;}
        var r=info.Window;int w=Width(r),h=Height(r);
        if(w<68||w>500||h<10||h>240||r.Left!=0){Clear();return;}
        if(under!=null&&(w!=oldWidth||h!=oldHeight)){Clear();return;}
        if(under==null){
            // Check the two footer rows first. Keep the full-screen read off the idle path.
            var tail=r;tail.Top=(short)(r.Bottom-1);
            var footer=new Term.Cell[w*2];
            if(!Term.ReadConsoleOutputW(output,footer,new Term.Coord(w,2),new Term.Coord(),ref tail)
                ||!Lines(footer,w,2).Any(line=>line.TrimStart().StartsWith("enter ",StringComparison.Ordinal)&&line.Contains("esc back")))return;
        }
        var cells=new Term.Cell[w*h];
        if(!Term.ReadConsoleOutputW(output,cells,new Term.Coord(w,h),new Term.Coord(),ref r))return;
        if(Width(r)!=w||Height(r)!=h)return;
        var lines=Lines(cells,w,h);
        if(under!=null){
            int t=old.Top-r.Top;
            if(t<=0||t+Height(old)>h||lines[t-1].Trim()!=title||old.Right>=w){
                // A popup-to-popup diff leaves identical cells unwritten.
                Clear(lines.Any(line=>line.TrimStart().StartsWith("enter ",StringComparison.Ordinal)&&line.Contains("esc back")));return;
            }
            // Reconstruct only cells that still show the previous frame.
            for(int y=0;y<Height(old);y++)for(int x=0;x<Width(old);x++){
                int j=(t+y)*w+old.Left+x,i=y*Width(old)+x;
                if(Ours(cells[j],i))cells[j]=under[i];
            }
            lines=Lines(cells,w,h);
        }
        var menu=Menu.Parse(lines,previous);
        if(menu==null){Clear(under!=null&&lines.Any(line=>line.TrimStart().StartsWith("enter ",StringComparison.Ordinal)&&line.Contains("esc back")));previous=-1;return;}
        previous=menu.Body;
        int height=menu.Bottom-menu.Top,width=menu.Right-menu.Left;
        var box=new Term.Rect{Left=(short)menu.Left,Top=(short)(menu.Top+r.Top),Right=(short)(menu.Right-1),Bottom=(short)(menu.Bottom+r.Top-1)};
        if(under!=null&&!box.Equals(old)){Clear(true);return;}
        var next=new char[width*height];
        string frame;
        int tick=(int)(clock.ElapsedMilliseconds/84);
        try{frame=Pixels.Draw(menu,tick,next,hd,detail);}
        catch(IOException){hd=detail=false;frame=Pixels.Draw(menu,tick,next,false,false);}
        if(frame==null){Clear(true);return;}
        if(under==null){
            title=lines[menu.Top-1].Trim();
            old=box;oldWidth=w;oldHeight=h;under=new Term.Cell[width*height];
        }
        for(int y=0;y<height;y++)Array.Copy(cells,(menu.Top+y)*w+menu.Left,under,y*width,width);
        paint=next;
        int count;
        if(!Term.WriteConsoleW(output,frame,frame.Length,out count,IntPtr.Zero)||count!=frame.Length){Clear(true);return;}
        if(marks==null)marks=new Term.Cell[paint.Length];
        var painted=box;
        if(!Term.ReadConsoleOutputW(output,marks,new Term.Coord(width,height),new Term.Coord(),ref painted))Clear(true);
    }
}

class OrbitConsole {
    // Win32 argv quoting for direct CreateProcess. No shell is involved.
    internal static string Quote(string value){
        var s=new StringBuilder("\"");int n=0;
        foreach(char c in value){
            if(c=='\\'){n++;continue;}
            s.Append('\\',c=='"'?2*n+1:n).Append(c);n=0;
        }
        return s.Append('\\',2*n).Append('"').ToString();
    }
    static int Main(string[] args){
        if(args.Length==1&&args[0]=="--orbit-preview")return Preview.Run();
        string self=typeof(OrbitConsole).Assembly.Location;
        bool setup=Path.GetFileName(self).Equals("codex-orbit.exe",StringComparison.OrdinalIgnoreCase)
            &&args.Length==1&&(args[0]=="--make-default"||args[0]=="--restore-default");
        if(setup&&args[0]=="--restore-default"){
            try{DefaultCommand.Apply(true);return 0;}
            catch(Exception ex){Console.Error.WriteLine(ex.Message);return 2;}
        }
        string path=Environment.GetEnvironmentVariable("CODEX_ORBIT_CLI");
        if(String.IsNullOrEmpty(path)){
            string home=Environment.GetEnvironmentVariable("USERPROFILE")??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            path=Path.Combine(home,@".codex\packages\standalone\current\bin\codex.exe");
            if(!File.Exists(path))path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\OpenAI\Codex\bin\codex.exe");
        }
        if(!File.Exists(path)||!Path.IsPathRooted(path)||!Path.GetFileName(path).Equals("codex.exe",StringComparison.OrdinalIgnoreCase)){
            Console.Error.WriteLine("Set CODEX_ORBIT_CLI to the full path of the installed codex.exe.");return 2;
        }
        if(String.Equals(FileVersionInfo.GetVersionInfo(path).OriginalFilename,"codex-orbit.exe",StringComparison.OrdinalIgnoreCase)){
            Console.Error.WriteLine("CODEX_ORBIT_CLI must refer to the official Codex executable.");return 2;
        }
        if(setup){
            try{DefaultCommand.Apply(false);}
            catch(Exception ex){Console.Error.WriteLine("Orbit could not change your default. "+ex.Message+" Opening Orbit for this session.");}
            args=new string[0];
        }
        bool plain=Path.GetFileName(self).Equals("codex-plain.exe",StringComparison.OrdinalIgnoreCase);
        bool decorate=!plain&&!Console.IsOutputRedirected&&!Console.IsInputRedirected&&Environment.GetEnvironmentVariable("NO_COLOR")==null&&Environment.GetEnvironmentVariable("CODEX_ORBIT_OFF")==null;
        Process cli;
        try{cli=Process.Start(new ProcessStartInfo(path,String.Join(" ",args.Select(Quote))){UseShellExecute=false});}
        catch(System.ComponentModel.Win32Exception ex){
            Console.Error.WriteLine("Cannot start Codex. "+ex.Message);return 2;
        }
        using(var child=cli){
            var layer=new Decoration();
            try{
                while(!child.WaitForExit(decorate?(layer.Drawing?84:145):500)){
                    if(!decorate)continue;
                    try{layer.Paint();}catch{layer.Clear(true);decorate=false;}
                }
            }finally{layer.Clear();}
            return child.ExitCode;
        }
    }
}