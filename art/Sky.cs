using System;
using System.IO;
using System.Threading.Tasks;

// Offline CPU renderer. Coordinates are in units of the apparent planet radius.
// Every map and every point of light comes from a fixed seed or the shapes below.
static class Sky {
    const int W=280,H=170,Frame=W*H*3, N=512;
    const double Tau=2*Math.PI;
    static readonly double[] noise=new double[N*N],moon=new double[N*N],land=new double[N*N];
    static readonly double[] sky=new double[W*H];

    static double Sat(double x){return Math.Max(0,Math.Min(1,x));}
    static double Mix(double a,double b,double x){return a+(b-a)*x;}
    static double Smooth(double x){x=Sat(x);return x*x*(3-2*x);}
    static double Sq(double x){return x*x;}
    static double Field(double[] field,double x,double y){
        int i=(int)Math.Floor(x),j=(int)Math.Floor(y);
        double u=Smooth(x-i),v=Smooth(y-j);
        int a=(j&511)*N,b=((j+1)&511)*N;
        int p=i&511,q=(i+1)&511;
        return Mix(Mix(field[a+p],field[a+q],u),Mix(field[b+p],field[b+q],u),v);
    }
    static double Noise(double x,double y){return Field(noise,x,y);}
    static double Fbm(double x,double y){
        return .52*Noise(x,y)+.26*Noise(1.61*x-1.2*y,1.2*x+1.61*y)
            +.14*Noise(4.17*x+17,4.17*y)+.08*Noise(8.5*y,8.5*x);
    }
    // Hand-drawn, stylized continent silhouettes in longitude and latitude.
    static void Coast(params int[] p){
        for(int j=0;j<N;j++){
            double y=90-j*180.0/N;
            for(int i=0;i<N;i++){
                double x=i*360.0/N-180;
                bool inside=false;
                for(int a=0,b=p.Length-2;a<p.Length;b=a,a+=2){
                    if((p[a+1]>y)!=(p[b+1]>y)&&x<(p[b]-p[a])*(y-p[a+1])/(p[b+1]-p[a+1])+p[a])inside=!inside;
                }
                if(inside)land[j*N+i]=1;
            }
        }
    }
    static void Maps(){
        var rng=new Random(904);
        for(int i=0;i<noise.Length;i++)noise[i]=rng.NextDouble();
        Coast(-17,15,-15,27,-6,36,9,37,15,32,31,31,43,12,51,11,43,-1,39,-18,31,-29,20,-35,12,-21,8,-3,10,4,-6,5);
        Coast(-10,36,-8,44,0,44,-5,49,9,55,6,61,22,71,41,67,45,61,75,73,110,73,152,64,170,58,137,46,126,27,106,17,101,6,91,24,78,7,68,23,57,28,48,36,35,42,25,36,15,45,9,45,4,40);
        Coast(34,31,46,32,57,22,44,12);
        Coast(-10,51,-5,59,1,52);
        Coast(48,-12,50,-19,45,-26,43,-20);
        Coast(-80,8,-70,12,-51,6,-35,-7,-43,-23,-63,-45,-68,-56,-77,-15,-81,-5);
        Coast(-166,65,-130,72,-82,68,-53,49,-78,35,-83,26,-96,27,-80,8,-115,23,-126,50);
        Coast(-65,81,-24,82,-42,60,-52,61);
        Coast(112,-23,130,-12,151,-19,147,-38,115,-33);
        for(int i=0;i<moon.Length;i++){
            double x=i%N,y=i/N;
            moon[i]=.46+.15*(Fbm(x*.065,y*.046)-.5)+.14*Noise(x,y)
                -.21*Smooth((Fbm(x*.022,y*.016)-.49)*8);
        }
        for(int k=0;k<8800;k++){
            double cx=rng.NextDouble()*N,cy=rng.NextDouble()*N;
            double r=.65+Math.Pow(rng.NextDouble(),7)*(k<250?16:4);
            for(int y=(int)(cy-1.45*r);y<=cy+1.45*r;y++)
            for(int x=(int)(cx-1.45*r);x<=cx+1.45*r;x++){
                double d=Math.Sqrt(Sq(x-cx)+Sq((y-cy)*.62))/r;
                if(d<1.35)moon[(y&511)*N+(x&511)]+=.14*Math.Exp(-Sq((d-1)*6))-.14*Sat(1-d*d);
            }
        }
        for(int i=0;i<sky.Length;i++){
            double x=i%W,y=i/W;
            double n=Fbm(.022*x,.022*y);
            sky[i]=.014+.12*Sq(n)*Math.Exp(-Sq((y+x*.32-130)/38));
            if(rng.NextDouble()<.011)sky[i]+=.07+.67*Math.Pow(rng.NextDouble(),4);
        }
    }
    static byte Byte(double a){return (byte)(255*Sat(a)+.5);}
    static void Write(byte[] data,int i,double r,double g,double b){
        data[i]=Byte(r);data[i+1]=Byte(g);data[i+2]=Byte(b);
    }
    static void Surface(byte[] data,int off,int slot,double t){
        int body=slot/6;
        double heat=slot%6/5.0;
        double sun=1.87-heat*1.69,lx=-.96*Math.Sin(sun),ly=.27,lz=.96*Math.Cos(sun);
        for(int i=0;i<W*H;i++){
            double x=(i%W+.5-W*.5)/61,y=(H*.5-i/W-.5)/61;
            double r=Math.Sqrt(x*x+y*y),z=Math.Sqrt(Math.Max(0,1-r*r));
            int j=off+3*i;
            double light=sky[i]*(.90+.1*Math.Sin(t*8+i));
            double red=.72*light,green=light,blue=1.62*light+.016;
            if(body<2 && r<=1){
                double u=(.5+Math.Atan2(.973*x-.23*y,z)/Tau)*N+(body==0?8*t:16+35*t);
                double v=(.5-Math.Asin(Math.Max(-1,Math.Min(1,.973*y+.23*x+.10*z)))/Math.PI)*N;
                double dot=x*lx+y*ly+z*lz,day=Smooth((dot+.12)*5),rim=Math.Pow(1-z,2.8);
                if(body==0){
                    double m=Field(moon,u,v);
                    double slope=(Field(moon,u-1,v-1)-Field(moon,u+1,v+1))*.94;
                    double l=Math.Pow(Sat(m),1.18)*(.19+day*1.97*Math.Sqrt(Sat(dot+slope)));
                    red=l*(.68+.35*day);green=l*(.82+.18*day);blue=l*(1.24-.27*day)+.06*rim;
                }else{
                    double a=u+7*(Fbm(u*.19,v*.14)-.5),b=v+12*(Fbm(v*.11,u*.08)-.5);
                    double landmass=Field(land,a,b);
                    double rock=Fbm(u*.36,v*.19);
                    double desert=Sat(1-Math.Abs(v-186)/42+rock-.51);
                    double spec=Math.Pow(Sat(2*dot*z-lz),55);
                    double l=.065+1.1*Math.Sqrt(Sat(dot));
                    double cities=(1-day)*landmass*Smooth((rock+.32*Noise(u*1.7,v*1.7)-.89)*15);
                    red=l*Mix(.018,.12+.56*desert+.10*rock,landmass)+spec*(1-landmass)+cities;
                    green=l*Mix(.16+.17*rock,.23+.25*rock+.18*desert,landmass)+.9*spec*(1-landmass)+.68*cities;
                    blue=l*Mix(.42+.28*rock,.09+.12*rock+.18*desert,landmass)+.78*spec*(1-landmass)+.23*cities;
                    double swirl=Fbm(.047*u,.05*v);
                    double cloud=Fbm(.122*u-6*t+5*swirl,.081*v+3*swirl);
                    double cover=Sat(Smooth((cloud+.3*swirl-.61)*4)*.93+Smooth((Math.Abs(v-256)-182)*.035));
                    double ice=.065+.98*Math.Sqrt(Sat(dot));
                    double band=Math.Exp(-Sq((v-94-8*Math.Sin(.12*u+3*t))/10))*(1-day)*heat*heat;
                    red=Mix(red,ice,cover)+rim*.19;
                    green=Mix(green,ice,cover)+rim*.55+.73*band;
                    blue=Mix(blue,ice+.06,cover)+rim*1.1+.52*band;
                }
            }else if(body<2){
                double haze=Math.Exp(-19*(r-1))*(1-.55*x)*(body==0?.11:.7);
                red+=.14*haze;green+=.48*haze;blue+=haze;
            }else if(body==2){
                double d=r/.913,ang=Math.Atan2(x,y);
                double rays=Fbm(Math.Sin(ang)*28+t*.3,Math.Cos(ang)*28+t*.3);
                double halo=Math.Exp(-Math.Abs(d-1)*(5+10*rays))*(.25+.62*rays);
                for(int k=0;k<5;k++){
                    double p=k*2.4+.19*t;
                    double arc=Math.Sqrt(Sq(x-.89*Math.Sin(p))+Sq(y-.89*Math.Cos(p)));
                    halo+=.67*Math.Exp(-90*Math.Abs(arc-.09-.05*Math.Sin(6*t+k)));
                }
                red+=halo;green+=.36*halo;blue+=.08*halo;
                if(d<=1){
                    double grain=Fbm(x*7+t,y*9-t);
                    double fire=Fbm(24*x+5*grain-2*t,24*y+5*grain+t)+.26*Noise(x*112,y*112+4*t);
                    double eclipse=Smooth((Math.Sqrt(Sq(x-.04-1.97*heat)+Sq(y-.035-.36*heat))-.904)*65);
                    red=Mix(.013,.83+.47*fire+.55*halo,eclipse);
                    green=Mix(.008,.08+.75*fire+.25*halo,eclipse);
                    blue=Mix(.025,.008+.28*Sq(fire),eclipse);
                }
            }
            Write(data,j,red,green,blue);
        }
    }
    static void Star(byte[] data,int off,double x,double y,double r,double g,double b){
        int px=(int)x,py=(int)y;
        if(px<0||py<0||px>=W-1||py>=H-1)return;
        for(int j=0;j<2;j++)for(int k=0;k<2;k++){
            double weight=(1-Math.Abs(x-px-k))*(1-Math.Abs(y-py-j));
            int i=off+((py+j)*W+px+k)*3;
            data[i]=(byte)Math.Min(255,data[i]+r*weight);
            data[i+1]=(byte)Math.Min(255,data[i+1]+g*weight);
            data[i+2]=(byte)Math.Min(255,data[i+2]+b*weight);
        }
    }
    static void Galaxy(byte[] data,int off,int stage,double t){
        double spread=stage==6?84:26+stage*16;
        var rand=new Random(396);
        for(int i=0;i<W*H;i++){
            double x=i%W-W*.5+.5,y=i/W-H*.5+.5,r=Math.Sqrt(x*x+y*y);
            double l=sky[i]*(.91+.09*Math.Sin(i+8*t));
            double core=11/(1+1.2*r*r)+.47*Math.Exp(-.13*r);
            core+=.42*Math.Exp(-Math.Abs(x)*1.8-Math.Abs(y)*.09)+.44*Math.Exp(-Math.Abs(y)*1.6-Math.Abs(x)*.06);
            double u=(.949*x-.315*y)/spread,v=(.315*x+.949*y)/(.58*spread);
            double d=Math.Sqrt(u*u+v*v);
            double arm=Math.Atan2(v,u)-4.35*Math.Log(.17+d)-t*.58/(.55+d);
            double grain=Fbm(x*.09,y*.09);
            double gas=stage==6?0:stage*.26*Math.Exp(-2.5*d)*(.15+Math.Pow(Sq(Math.Cos(arm+grain)),2))*grain;
            Write(data,off+3*i,.7*l+core+.72*gas,l+.81*core+.59*gas,1.48*l+.018+.68*core+gas*1.6);
        }
        int count=stage==6?48000:stage*stage*4400;
        for(int i=0;i<count;i++){
            double r=Math.Pow(rand.NextDouble(),.89),a=Tau*rand.NextDouble();
            double scatter=rand.NextDouble()+rand.NextDouble()-1;
            double angle=4.35*Math.Log(.17+r)+(a<Math.PI?Math.PI:0)+t*.58/(.55+r)-.53;
            angle+=scatter*(1.07+.23*r)+((i%7==0||stage==1)?a*2:0);
            double x=r*spread*Math.Cos(angle),y=r*spread*.58*Math.Sin(angle)+4*(rand.NextDouble()-.5);
            if(stage==6){
                a+=1.47*t+.16*r;x=spread*Math.Cos(a)*(1.0+.12*scatter);
                y=.86*x*Math.Sin(a)+9*(r-.5);
            }
            double warm=Smooth(1-r*3.3);
            double w=(.75+.25*Math.Sin(i+t*8))*(stage==6?11:23*(1-Smooth((r-.54)*2.2)));
            if(i%113==0)w*=11;
            Star(data,off,139.5+.949*x+.315*y,84.5-.315*x+.949*y,
                w*(i%11==0?1.65:.52+warm*.94),w*(.61+warm*.32),w*(1.15-warm*.54));
        }
    }
    public static void Main(string[] args){
        Maps();
        using(var rgb=File.Create(args[0]))
        using(var hd=new BinaryWriter(File.Create(args[1]))){
            hd.Write(0x3144484f);
            for(int slot=0;slot<25;slot++){
                var raw=new byte[Frame*32];
                Parallel.For(0,32,new ParallelOptions{MaxDegreeOfParallelism=6},frame=>{
                    double t=frame/31.0;
                    if(slot<18)Surface(raw,frame*Frame,slot,t);
                    if(slot>=18)Galaxy(raw,frame*Frame,slot-18,t);
                });
                for(int frame=0;frame<32;frame++)
                for(int y=0;y<H;y+=5)for(int x=0;x<W;x+=5)for(int c=0;c<3;c++){
                    int sum=0;
                    for(int j=0;j<5;j++)for(int k=0;k<5;k++)sum+=raw[frame*Frame+3*((y+j)*W+x+k)+c];
                    rgb.WriteByte((byte)(sum/25));
                }
                Pack.Append(hd,raw);
            }
        }
    }
}
