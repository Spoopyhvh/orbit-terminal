using System;
using System.Linq;

class Checks {
    static int checks;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        checks++;
    }
    static string[] Screen(string label,string title="Select Model and Effort",int width=80){
        return new[]{title,"","","› 1. "+label.PadRight(25)+"Caption text","", "enter select · esc back"}
            .Select(line=>line.PadRight(width)).ToArray();
    }
    // Independent DEC sixel decoder for verification and preview export.
    static int ReadNumber(string s,ref int at){
        int start=at;
        while(at<s.Length&&char.IsDigit(s[at]))at++;
        return int.Parse(s.Substring(start,at-start));
    }
    static void Decode(string stream,int slot,string output){
        const string prefix="\x1bP0;0;0q\"1;1;276;168";
        Check(stream.StartsWith(prefix)&&stream.EndsWith("\x1b\\"),"DCS envelope");
        int x=0,y=0,n=1,color=0,total=0;
        int[] palette=new int[96],pixels=new int[276*168];
        for(int i=prefix.Length;i<stream.Length-2;){
            char ch=stream[i++];
            if(ch=='#'){
                color=ReadNumber(stream,ref i);
                if(stream[i]==';'){
                    i+=2;
                    int rgb=0;
                    for(int j=0;j<3;j++){
                        if(stream[i++]!=';')throw new Exception("palette syntax");
                        rgb=rgb*256+(ReadNumber(stream,ref i)*255+50)/100;
                    }
                    palette[color]=rgb|unchecked((int)0xff000000);
                }
            }else if(ch=='$'){x=0;}
            else if(ch=='-'){y+=6;x=0;}
            else if(ch=='!'){n=ReadNumber(stream,ref i);}
            else{
                if(ch<'?'||ch>'~'||x+n>276||y>=168)throw new Exception("sixel bounds");
                for(int repeat=0;repeat<n;repeat++,x++)for(int bit=0;bit<6;bit++){
                    if(((ch-63)&(1<<bit))==0)continue;
                    int at=(y+bit)*276+x;
                    if(pixels[at]!=0)throw new Exception("overdraw");
                    pixels[at]=palette[color];total++;
                }
                n=1;
            }
        }
        Check(total==pixels.Length&&pixels.All(p=>p!=0)&&pixels.Distinct().Count()>10,"complete image "+slot);
        if(!String.IsNullOrEmpty(output)){
            using(var bmp=new System.Drawing.Bitmap(276,168)){
                for(int i=0;i<pixels.Length;i++)bmp.SetPixel(i%276,i/276,System.Drawing.Color.FromArgb(pixels[i]));
                bmp.Save(System.IO.Path.Combine(output,slot+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
    static void Main(string[] args){
        string oldPath=@"%USERPROFILE%\AppData\Local\Programs\OpenAI\Codex\bin;C:\Tools;;%USERPROFILE%\.local\bin;";
        string bin=@"C:\Users\Test User\.local\orbit-terminal\bin";
        string revised=DefaultCommand.ChangePath(oldPath,bin,false);
        Check(revised==bin+";"+oldPath,"dedicated command takes priority");
        Check(DefaultCommand.ChangePath(revised,bin,false)==revised,"repeat activation");
        Check(DefaultCommand.ChangePath(revised,bin,true)==oldPath,"preserve raw user PATH");
        Check(DefaultCommand.ChangePath(revised+"C:\\Extra",bin,true)==oldPath+"C:\\Extra","preserve later edits");
        Check(DefaultCommand.ChangePath(oldPath,bin,true)==oldPath,"restore without activation");
        var models=new[]{"GPT-6 Luna","GPT-6.1 Terra","GPT-6.2 Sol","GPT-6.3 Astra (current)"};
        for(int i=0;i<4;i++){
            var menu=Menu.Parse(Screen(models[i]),-1);
            Check(menu.Body==i&&menu.Caption=="Caption text","body "+i);
            Check(menu.Left>=5+models[i].Length,"name bounds");
            for(int stage=0;stage<(i==3?7:6);stage++){
                menu.Stage=stage;
                menu.Bottom=menu.Top+15;
                var chars=new char[(menu.Right-menu.Left)*15];
                var first=Pixels.Draw(menu,0,chars);
                Check(first!=null&&first.Contains("38;2;")&&first.Contains("48;2;")&&chars.Contains('▀'),"RGB frame");
                int slot=i*6+stage;
                string hd=Sixel.Image(slot,14,276,168);
                Decode(hd,slot,args.Length>0?args[0]:null);
                Check(hd!=Sixel.Image(slot,29,276,168),"image animation "+slot);
                Check(!first.Contains("\x1bP")&&first.IndexOfAny("▘▝▖▗▌▚".ToCharArray())>=0,"quadrants "+slot);
                Check(Enumerable.Range(1,31).Any(t=>first!=Pixels.Draw(menu,t,chars)),"animation "+i+" "+stage);
            }
        }
        const string title="Select Reasoning Level for GPT-6.3 Astra";
        var levels=new[]{"Low (default)","Medium","High","Extra high","Max","Ultra","Persistent"};
        for(int i=0;i<levels.Length;i++){
            var choice=Menu.Parse(Screen(levels[i],i==4||i==5?"Advanced Reasoning":title),3);
            Check(choice!=null&&choice.Stage==i,"level "+i);
        }
        Check(Menu.Parse(Screen("Max","Advanced Reasoning"),-1)==null,"unknown parent");
        Check(Menu.Parse(Screen("GPT-6 New"),-1)==null,"unknown body");
        Check(Menu.Parse(Screen(models[0],"Unrelated selection"),-1)==null,"unrelated menu");
        Check(Menu.Parse(Screen(models[0],width:67),-1)==null,"narrow window");
        var rows=Screen(models[2]);
        rows[4]="⚠ Warning".PadRight(80);
        Check(Menu.Parse(rows,-1)==null,"warning");
        rows[4]="".PadRight(80);rows[5]="".PadRight(80);
        Check(Menu.Parse(rows,-1)==null,"missing footer");
        Check(Pixels.Wrap("a b c",3).SequenceEqual(new[]{"a b","c"}),"wrapping");
        Check(Pixels.Wrap("a\u001b[2J",30)==null,"control sequence");
        Check(OrbitConsole.Quote("a b\\")=="\"a b\\\\\"","trailing slash");
        Check(OrbitConsole.Quote("a\"b")=="\"a\\\"b\"","embedded quote");
        Console.WriteLine("{0} checks passed",checks);
    }
}
