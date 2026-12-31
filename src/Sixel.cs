using System;
using System.IO;
using System.IO.Compression;
using System.Text;

// Each scene has one palette and 32 indexed frames. Only expand the highlighted scene.
internal static class Sixel {
    const int W=280,H=170,Colors=96,Palette=Colors*3;
    static byte[] scene;
    static int cached=-1;
    static string palette;
    internal static bool Enabled(){
        string mode=Environment.GetEnvironmentVariable("CODEX_ORBIT_GRAPHICS");
        // WT_SESSION is inherited by nested terminals that may drop all DCS output.
        return String.Equals(mode,"sixel",StringComparison.OrdinalIgnoreCase);
    }
    static int Percent(byte b){return (100*b+127)/255;}
    internal static void Load(int slot){
        if(slot==cached)return;
        if(slot<0||slot>=25)throw new ArgumentOutOfRangeException("slot");
        using(var file=typeof(Sixel).Assembly.GetManifestResourceStream("orbit.hd"))
        using(var reader=new BinaryReader(file)){
            if(reader.ReadInt32()!=0x3144484f)throw new InvalidDataException();
            for(int i=0;i<slot;i++)file.Seek(reader.ReadInt32(),SeekOrigin.Current);
            int count=reader.ReadInt32();
            if(count<1||count>file.Length-file.Position)throw new InvalidDataException();
            if(scene==null)scene=new byte[W*H*32+Palette];
            cached=-1;
            using(var zip=new DeflateStream(file,CompressionMode.Decompress,true)){
                int read=0;
                while(read<scene.Length){
                    int len=zip.Read(scene,read,scene.Length-read);
                    if(len==0)throw new EndOfStreamException();
                    read+=len;
                }
            }
        }
        var s=new StringBuilder();
        for(int i=0;i<Colors;i++){
            s.Append('#').Append(i).Append(";2;").Append(Percent(scene[i*3]))
             .Append(';').Append(Percent(scene[i*3+1])).Append(';').Append(Percent(scene[i*3+2]));
        }
        palette=s.ToString();cached=slot;
    }
    internal static void Release(){cached=-1;scene=null;palette=null;}
    static int Average(int a,int b){return (a&b)+(((a^b)&0xfefefe)>>1);}
    static int Pixel(int start,int x,int y){
        int i=scene[start+y*W+x]*3;
        return scene[i]<<16|scene[i+1]<<8|scene[i+2];
    }
    static int Sample(int start,int x,int y,int radius){
        int a=Average(Pixel(start,x-radius,y-radius),Pixel(start,x+radius,y-radius));
        int b=Average(Pixel(start,x-radius,y+radius),Pixel(start,x+radius,y+radius));
        int color=Average(a,b);
        return color<0x100000&&(color&0xffff)<0x1017?0x060a13:color;
    }
    static int Dist(int a,int b){
        int r=(a>>16)-(b>>16),g=((a>>8)&255)-((b>>8)&255),v=(a&255)-(b&255);
        return 2*r*r+3*g*g+2*v*v;
    }
    // Fit the best two-color partition of four subpixels to a single terminal glyph.
    internal static char Quad(int slot,int tick,int x,int y,int width,int height,out int fg,out int bg){
        int f=tick%62, start=Palette+Math.Min(f,62-f)*W*H;
        double zoom=height<7?1.49:height<11?1.31:1.13;
        double sx=W/(width*zoom),sy=H/(height*zoom);
        int x1=(int)(W*.5+(x+.25-width*.5)*sx),x2=(int)(W*.5+(x+.75-width*.5)*sx);
        int y1=(int)(H*.5+(y+.25-height*.5)*sy),y2=(int)(H*.5+(y+.75-height*.5)*sy);
        int r=Math.Max(1,(int)(sy*.11));
        int a=Sample(start,x1,y1,r),b=Sample(start,x2,y1,r);
        int c=Sample(start,x1,y2,r),d=Sample(start,x2,y2,r);
        fg=Average(a,b);bg=Average(c,d);
        if(slot>=18&&slot<=21&&Math.Abs(x-width*.5)<2&&Math.Abs(y-height*.5)<2){
            // Preserve subpixel highlights in young stellar cores.
            int u=Pixels.Sample(3,slot-18,tick,x,y*2,width,height*2);
            int v=Pixels.Sample(3,slot-18,tick,x,y*2+1,width,height*2);
            if(u>fg)fg=u;if(v>bg)bg=v;
            return '▀';
        }
        if(a==b&&c==d)return '▀';
        int ab=Dist(a,b),ac=Dist(a,c),ad=Dist(a,d),bc=Dist(b,c),bd=Dist(b,d),cd=Dist(c,d);
        int best=3*(ab+cd);char glyph='▀';
        if(3*(ac+bd)<best){best=3*(ac+bd);fg=Average(a,c);bg=Average(b,d);glyph='▌';}
        if(3*(ad+bc)<best){best=3*(ad+bc);fg=Average(a,d);bg=Average(b,c);glyph='▚';}
        if(2*(bc+bd+cd)<best){best=2*(bc+bd+cd);fg=a;bg=Average(Average(b,c),d);glyph='▘';}
        if(2*(ac+ad+cd)<best){best=2*(ac+ad+cd);fg=b;bg=Average(Average(a,d),c);glyph='▝';}
        if(2*(ab+ad+bd)<best){best=2*(ab+ad+bd);fg=c;bg=Average(Average(a,d),b);glyph='▖';}
        if(2*(ab+ac+bc)<best){fg=d;bg=Average(Average(b,c),a);glyph='▗';}
        return glyph;
    }
    static void Run(StringBuilder s,byte bits,int n){
        if(n<=0)return;
        char code=(char)(63+bits);
        if(n>3)s.Append('!').Append(n).Append(code);
        else s.Append(code,n);
    }
    // DEC sixel groups pixels in stripes six pixels tall, one pass per color.
    internal static string Image(int slot,int tick,int width,int height){
        if(width<1||height<6||width>W||height>H||height%6!=0)throw new ArgumentOutOfRangeException();
        Load(slot);
        int frame=tick%62;frame=Math.Min(frame,62-frame);
        int start=Palette+frame*W*H;
        var bits=new byte[Colors*width];
        var end=new int[Colors];
        var px=new int[width];
        double zoom=height<72?1.4:height<108?1.22:1.08;
        for(int x=0;x<width;x++)px[x]=(int)(W*(.5+((x+.5)/width-.5)/zoom));
        var s=new StringBuilder(width*height);
        s.Append("\x1bP0;0;0q\"1;1;").Append(width).Append(';').Append(height).Append(palette);
        for(int y=0;y<height;y+=6){
            Array.Clear(bits,0,bits.Length);Array.Clear(end,0,end.Length);
            for(int j=0;j<6;j++){
                int line=start+W*(int)(H*(.5+((y+j+.5)/height-.5)/zoom));
                for(int x=0;x<width;x++){
                    int c=scene[line+px[x]];
                    bits[c*width+x]|=(byte)(1<<j);
                    if(end[c]<=x)end[c]=x+1;
                }
            }
            if(y!=0)s.Append('-');
            bool rewind=false;
            for(int c=0;c<Colors;c++){
                if(end[c]==0)continue;
                if(rewind)s.Append('$');
                rewind=true;
                s.Append('#').Append(c);
                int first=0,offset=c*width;
                byte v=bits[offset];
                for(int x=1;x<end[c];x++){
                    byte next=bits[offset+x];
                    if(v==next)continue;
                    Run(s,v,x-first);first=x;v=next;
                }
                Run(s,v,end[c]-first);
            }
        }
        return s.Append("\x1b\\").ToString();
    }
    internal static string Place(Menu m,int tick,int area){
        // Leave headroom around the edges. Terminal font metrics vary by profile and DPI.
        int cell=8,requested;
        if(int.TryParse(Environment.GetEnvironmentVariable("CODEX_ORBIT_CELL"),out requested)
            &&requested>=4&&requested<=20)cell=requested;
        int available=m.Right-m.Left;
        int h=Math.Min(168,Math.Min((area-1)*cell*2,(available-3)*cell*H/W));
        h-=h%6;
        if(h<36)return "";
        int w=h*W/H;
        int row=m.Top+Math.Max(0,(area-h/(2*cell))/2);
        int col=m.Left+Math.Max(0,(available-w/cell)/2);
        return "\x1b["+(row+1)+";"+(col+1)+"H"+Image(m.Body*6+m.Stage,tick,w,h);
    }
}
