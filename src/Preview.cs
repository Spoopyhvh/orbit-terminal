using System;
using System.Runtime.InteropServices;
using System.Threading;

// This local gallery never starts Codex. Only the gallery reads keyboard input.
internal static class Preview {
    [DllImport("kernel32.dll")]
    static extern bool SetConsoleMode(IntPtr handle,uint mode);

    internal static int Run(){
        IntPtr output=Term.GetStdHandle(-11);
        uint mode;
        if(Console.IsInputRedirected||Console.IsOutputRedirected||!Term.GetConsoleMode(output,out mode)
            ||!SetConsoleMode(output,mode|4)){
            Console.Error.WriteLine("Open the preview in an interactive Windows terminal.");
            return 2;
        }
        var names=new[]{"Luna","Terra","Sol","Astra"};
        var phases=new[]{"Low","Medium","High","Extra high","Max","Ultra","Persistent"};
        int body=3,stage=5,tick=0;
        var encoding=Console.OutputEncoding;
        ConsoleCancelEventHandler stop=(sender,e)=>{e.Cancel=true;Interlocked.Exchange(ref tick,-1);};
        try{
            Console.CancelKeyPress+=stop;
            Console.OutputEncoding=new System.Text.UTF8Encoding(false);
            Console.Write("\u001b[?1049h\u001b[?25l\u001b[2J");
            int oldWidth=-1,oldHeight=-1;
            while(tick>=0){
                while(Console.KeyAvailable){
                    var key=Console.ReadKey(true).Key;
                    if(key==ConsoleKey.Escape||key==ConsoleKey.Q)return 0;
                    if(key==ConsoleKey.LeftArrow)body=(body+3)%4;
                    if(key==ConsoleKey.RightArrow)body=(body+1)%4;
                    if(key==ConsoleKey.UpArrow)stage++;
                    if(key==ConsoleKey.DownArrow)stage--;
                    stage=Math.Max(0,Math.Min(body==3?6:5,stage));
                }
                int w=Console.WindowWidth,h=Console.WindowHeight;
                if(w!=oldWidth||h!=oldHeight){
                    Console.Write("\u001b[2J");
                    oldWidth=w;oldHeight=h;
                }
                if(w<48||h<12)Console.Write("\u001b[HResize to 48 x 12 or larger");
                else{
                    int width=Math.Min(66,w-2),height=Math.Min(19,h-4);
                    var menu=new Menu{Left=(w-width)/2,Right=(w-width)/2+width,
                        Top=(h-height)/2,Bottom=(h-height)/2+height,Body=body,Stage=stage,
                        Caption=names[body]+"  /  "+phases[stage]};
                    string frame=Pixels.Draw(menu,Math.Max(0,tick),new char[width*height],Sixel.Enabled(),
                        Environment.GetEnvironmentVariable("CODEX_ORBIT_GRAPHICS")!="blocks");
                    Console.Write("\u001b[1;2HOrbit   /   Offline preview"+frame+
                        "\u001b["+h+";2H← → body    ↑ ↓ phase    Esc close");
                }
                if(Interlocked.Increment(ref tick)==0)return 0;
                Thread.Sleep(84);
            }
        }finally{
            Console.Write("\u001b[0m\u001b[?25h\u001b[?1049l");
            Console.OutputEncoding=encoding;
            Console.CancelKeyPress-=stop;
            SetConsoleMode(output,mode);
        }
        return 0;
    }
}
