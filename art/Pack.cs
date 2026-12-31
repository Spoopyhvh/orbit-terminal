using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

// One palette per scene so that the sky and dim dust do not flicker between frames.
class Pack {
    const int Colors=96, Size=280*170*32;
    sealed class Bin {
        public int Count;
        public long R,G,B;
        public int[] Mean;
        public void Finish(){ Mean=new[]{(int)(R/Count),(int)(G/Count),(int)(B/Count)}; }
    }
    sealed class Box {
        public List<Bin> Bins;
        public int Channel,Weight;
        public double Score;
        public Box(List<Bin> bins) {
            Bins=bins;
            Weight=bins.Sum(b=>(int)Math.Sqrt(b.Count));
            for(int c=0;c<3;c++){
                int span=bins.Max(b=>b.Mean[c])-bins.Min(b=>b.Mean[c]);
                double score=(span+1.0)*Math.Pow(Weight,.39)*(c==1?1.14:1);
                if(score>Score&&bins.Count>1){Score=score;Channel=c;}
            }
        }
        public void Split(List<Box> output) {
            Bins.Sort((a,b)=>a.Mean[Channel]-b.Mean[Channel]);
            int cut=0,weight=0;
            while(cut<Bins.Count-1 && weight*2<Weight)weight+=(int)Math.Sqrt(Bins[cut++].Count);
            output.Add(new Box(Bins.GetRange(0,cut)));
            output.Add(new Box(Bins.GetRange(cut,Bins.Count-cut)));
        }
    }
    static int Key(byte[] image,int i){
        return (image[i]>>3)*1024+(image[i+1]>>3)*32+(image[i+2]>>3);
    }
    static byte[] Encode(byte[] image){
        var hist=new Bin[32768];
        for(int i=0;i<image.Length;i+=3){
            int key=Key(image,i);var bin=hist[key]??(hist[key]=new Bin());
            bin.Count++;bin.R+=image[i];bin.G+=image[i+1];bin.B+=image[i+2];
        }
        var used=hist.Where(b=>b!=null).ToList();
        used.ForEach(b=>b.Finish());
        var boxes=new List<Box>{new Box(used)};
        while(boxes.Count<Colors){
            var best=boxes.OrderByDescending(b=>b.Score).First();
            if(best.Score==0)break;
            boxes.Remove(best);best.Split(boxes);
        }
        var bytes=new byte[Colors*3+Size];
        for(int k=0;k<boxes.Count;k++){
            var bins=boxes[k].Bins;
            long n=bins.Sum(b=>b.Count);
            bytes[k*3]=(byte)(bins.Sum(b=>b.R)/n);
            bytes[k*3+1]=(byte)(bins.Sum(b=>b.G)/n);
            bytes[k*3+2]=(byte)(bins.Sum(b=>b.B)/n);
        }
        var lookup=new byte[hist.Length];
        for(int key=0;key<hist.Length;key++){
            if(hist[key]==null)continue;
            var v=hist[key].Mean;int min=int.MaxValue;
            for(int j=0;j<boxes.Count;j++){
                int r=v[0]-bytes[j*3],g=v[1]-bytes[j*3+1],b=v[2]-bytes[j*3+2];
                int error=2*r*r+3*g*g+2*b*b;
                if(error<min){min=error;lookup[key]=(byte)j;}
            }
        }
        for(int i=0;i<Size;i++)bytes[Colors*3+i]=lookup[Key(image,i*3)];
        return bytes;
    }
    public static void Append(BinaryWriter result,byte[] raw){
        var data=Encode(raw);
        using(var buffer=new MemoryStream()){
            using(var zip=new DeflateStream(buffer,CompressionLevel.Optimal,true))
                zip.Write(data,0,data.Length);
            result.Write((int)buffer.Length);
            result.Write(buffer.ToArray());
        }
    }
}
