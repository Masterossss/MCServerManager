using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class Art {
 public static BitmapSource Horizon(){
  int w=416,h=52;
  int[] a=new int[w*h];
  var rng=new Random(43);
  Action<int,int,int> put=(x,y,c)=>{if(x>=0&&x<w&&y>=0&&y<h)a[y*w+x]=c;};
  Func<int,int,double,int> mix=(x,y,t)=>{t=Math.Min(1,Math.Max(0,t));int result=0;for(int s=0;s<24;s+=8)result|=((int)(((x>>s)&255)*(1-t)+((y>>s)&255)*t))<<s;return result;};
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   double d=Math.Sqrt(Math.Pow((x-303)*.6,2)+(y-25)*(y-25));
   int col=mix(0x182044,0x7384C0,(y/3)*3/34.0);
   col=mix(col,0xFF988D,Math.Max(0,1-d/60)*Math.Min(1,y*.055));
   if(d<17)col=mix(col,0xFFBC86,.29);
   if(Math.Sqrt((x-303)*(x-303)+(y-23)*(y-23))<8)col=y<25?0xFFF4C2:0xFFDA9D;
   put(x,y,col);
  }
  for(int i=0;i<87;i++){int x=rng.Next(128,w),y=rng.Next(1,19);if(Math.Abs(x-303)>13){put(x,y,0xA1CDED);if(i%12==0){put(x-1,y,0x94B6ED);put(x+1,y,0x94B6ED);put(x,y-1,0x94B6ED);put(x,y+1,0x94B6ED);put(x,y,0xFFFFFF);}}}
  for(int i=0;i<20;i++){int x=rng.Next(172,w),y=rng.Next(13,30);for(int j=0;j<rng.Next(8,34);j++)put(x+j,y,y>21?0xFFC6A9:0xA39ACF);}
  int[] colors={0x525987,0x364D70,0x245064,0x143945,0x102C39};
  for(int k=0;k<5;k++){
   double noise=0;
   for(int x=0;x<w;x++){
    noise=noise*.91+rng.NextDouble()*1.6-.8;
    int y=(int)(28+4.8*k+4*Math.Cos(x*.067+k*2.3)+3*Math.Cos(x*.115-k)+noise+Math.Max(0,11-Math.Abs(x-303)*.35));
    if(k==0)y-=(int)Math.Max(0,17-Math.Abs(x-242)*.78);
    for(int j=y;j<h;j++)put(x,j,colors[k]);
    if(k==0&&y<20)for(int j=y;j<y+3+(int)(2*Math.Sin(x));j++)put(x,j,j==y?0xFFDDDC:0xBCABCE);
    if(k==1&&y>35)for(int j=36;j<52;j++)put(x,j,Math.Abs(x-303)<rng.Next(2,9)?0xF2BEAA:0x6589AA);
    if(k<2||x%2!=0||rng.NextDouble()>.56)continue;
    int height=rng.Next(4,9+3*(k-2));
    if(k==4&&(x==358||x==188||x==394))height=28;
    for(int j=0;j<height;j++){
     int ww=j==0?0:(int)((.48+(j%4)*.18)*j*.32);
     for(int n=-ww;n<=ww;n++)put(x+n,y-height+j,colors[k]);
    }
   }
  }
  var b=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,a,w*4);b.Freeze();return b;
 }
 public static BitmapSource Avatar(string key){
  int f=0;foreach(char c in key)f=(f*31+c)&65535;
  int[] a=new int[100];int hair=new[]{0x41304A,0x23334E,0x503938,0x2B4049}[f%4], baseC=new[]{0x8C96ED,0x5CCABF,0xD69967,0x74ADDB,0xBD93DA}[f%5];
  var rnd=new Random(f);for(int y=0;y<10;y++)for(int x=0;x<10;x++){
   int c=baseC;
   if(x>=1&&x<=8&&y>=1&&y<=8){
    c=y<=3||y==4&&x%3==0||y<=5&&(x==1||x==8)?hair:0xEAC1A0;
    if(y==5&&x>=2&&x<=7&&x!=4&&x!=5)c=x==2||x==7?0xFFF5ED:0x253446;
    if(y==7&&(x==4||x==5))c=0xB36C63;
    if(rnd.NextDouble()<.2)c-=0x090806;
   }
   a[y*10+x]=c;
  }
  return BitmapSource.Create(10,10,96,96,PixelFormats.Bgr32,null,a,40);
 }
}

