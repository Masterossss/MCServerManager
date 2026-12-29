using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
static class IconMaker {
 const int ink=0x11172B;
 static Color Paint(int rgb)=>Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);
 static int Pixel(double x,double y,int size) {
  // Three voxel faces, lit from above and left.
  double upper=x<20?3+(20-x)*.5:3+(x-20)*.32;
  double rim=x<28?11.5+(x-3)*.34:11+(45-x)*9.0/17;
  double h=y-rim;
  bool small=size<=24;
  if(x<3||x>=45||y<upper||h>=24)return -1;
  if(h<0){
   if(!small && h> -1.1)return 0xFFB381;
   if(y-upper<1.5)return 0xFFBD88;
   if((x>11&&x<18&&y-upper<4)||(x>17&&x<22&&y-upper<3))return 0xFFF1C4;
   if(x>29||h> -3)return 0xFF5144;
   return 0xFF7051;
  }
  bool front=x<28;
  int c;
  if(h<9.6){
   if(front){
    c=x<5.4?0xFF7051:x>=26?0xBD1A38:h<2?0xFF584A:h<7?0xFA3038:0xE0203E;
    if(!small&&x>=6&&x<10&&h>=2&&h<4.5)c=0xFFAE80;
   }else c=x>=42?0x831835:h<2?0xE72B41:h<7?0xC01637:0xA91639;
  }else if(h<14.4){
   c=front&&h<11.2?0x2E3248:ink;
  }else if(front){
   c=h<16?0xC4D6ED:h>21?0x9EAECF:x>=26?0xD3E0F0:0xFFF8E4;
  }else{
   c=h<16||x>=42||h>21?0x5C709C:x>=38?0x8096BB:0xA0BDD8;
  }
  if(front){
   double dx=Math.Abs(x-15.7),dy=Math.Abs(h-12);
   double dist=Math.Max(Math.Max(dx,dy)*.91,(dx+dy)*.638);
   if(dist<7.0){
    c=ink;
    if(dist<5.2&&!small)c=h<12?0x435974:0x293955;
    if(dist<(small?3.9:3.7))c=h<13?0xF4FFF7:0x83EAD6;
    if(dist<2.0&&!small)c=0x29DCC2;
   }
  }
  return c;
 }
 static Bitmap Icon(int size){
  int n=size>48?size%48==0?48:64:size;
  int[,] colors=new int[n,n];
  for(int y=0;y<n;y++)for(int x=0;x<n;x++)colors[x,y]=Pixel((x+.5)*48/n,(y+.5)*48/n,n);
  var img=new Bitmap(size,size,PixelFormat.Format32bppArgb);
  int border=Math.Max(1,(int)Math.Round(n*1.9/48.0));
  for(int j=0;j<size;j++)for(int i=0;i<size;i++){
   int x=i*n/size,y=j*n/size;
   int v=colors[x,y];
   if(v<0){
    for(int yy=Math.Max(0,y-border);yy<=Math.Min(n-1,y+border)&&v<0;yy++)
     for(int xx=Math.Max(0,x-border);xx<=Math.Min(n-1,x+border);xx++)
      if(colors[xx,yy]>=0){v=ink;break;}
   }
   if(v>=0)img.SetPixel(i,j,Paint(v));
  }
  return img;
 }
 static byte[] Bytes(Bitmap img){
  using(var stream=new MemoryStream()){
   int size=img.Width;
   if(size>=64)img.Save(stream,ImageFormat.Png);
   else using(var b=new BinaryWriter(stream,System.Text.Encoding.UTF8,true)){
    int mask=((size+31)/32)*4;
    b.Write(40);b.Write(size);b.Write(2*size);b.Write((ushort)1);b.Write((ushort)32);
    b.Write(0);b.Write(size*size*4);b.Write(0);b.Write(0);b.Write(0);b.Write(0);
    for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++)b.Write(img.GetPixel(x,y).ToArgb());
    for(int y=size-1;y>=0;y--){
     var row=new byte[mask];
     for(int x=0;x<size;x++)if(img.GetPixel(x,y).A==0)row[x/8]|=(byte)(128>>(x%8));
     b.Write(row);
    }
   }
   return stream.ToArray();
  }
 }
 public static void Main(){
  int[] sizes={16,20,24,32,40,48,64,96,128,256};
  var images=sizes.Select(Icon).ToArray();
  var frames=images.Select(Bytes).ToArray();
  using(var b=new BinaryWriter(File.Create("Cobblemon.ico"))){
   b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)frames.Length);
   int offset=6+16*frames.Length;
   for(int i=0;i<sizes.Length;i++){
    b.Write((byte)sizes[i]);b.Write((byte)sizes[i]);b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)32);
    b.Write(frames[i].Length);b.Write(offset);offset+=frames[i].Length;
   }
   foreach(var data in frames)b.Write(data);
  }
  images.Last().Save("Cobblemon.png",ImageFormat.Png);
  using(var preview=new Bitmap(650,290)){
   using(var g=Graphics.FromImage(preview)){
    g.Clear(Paint(0x242835));g.FillRectangle(Brushes.WhiteSmoke,325,0,325,290);
    g.DrawImageUnscaled(images.Last(),33,16);
    int left=339;
    for(int k=0;k<7;k++){
     g.DrawImageUnscaled(images[k],left,60-sizes[k]/2);
     left+=sizes[k]+7;
    }
    g.DrawImageUnscaled(images[7],365,146);g.DrawImageUnscaled(images[8],484,130);
   }
   preview.Save("sizes.png",ImageFormat.Png);
  }
 }
}
