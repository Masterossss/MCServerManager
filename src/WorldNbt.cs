using System;
using System.IO;
using System.IO.Compression;
using System.Text;

class WorldNbt {
 public string Name, Version;
 public static WorldNbt Read(string file){
  var info=new WorldNbt();
  using(var gzip=new GZipStream(File.OpenRead(file),CompressionMode.Decompress))
  using(var reader=new BinaryReader(gzip)){
   if(reader.ReadByte()!=10)throw new InvalidDataException("存档不是有效的 Java 版 NBT。");
   ReadString(reader);
   info.Compound(reader,"",0);
   if(info.Name==null)throw new InvalidDataException("该文件缺少 Java 版世界的 LevelName 信息。");
  }
  return info;
 }
 static int Int32(BinaryReader r)=>r.ReadByte()<<24|r.ReadByte()<<16|r.ReadByte()<<8|r.ReadByte();
 static string ReadString(BinaryReader r){
  int n=r.ReadByte()<<8|r.ReadByte();
  byte[] data=r.ReadBytes(n);
  if(data.Length!=n)throw new EndOfStreamException();
  return Encoding.UTF8.GetString(data);
 }
 void Compound(BinaryReader reader,string path,int depth){
  if(depth>128)throw new InvalidDataException("NBT 嵌套过深。");
  while(true){
   int kind=reader.ReadByte();
   if(kind==0)return;
   string key=ReadString(reader);
   Value(reader,kind,path+"/"+key,depth+1);
  }
 }
 void Value(BinaryReader r,int kind,string path,int depth){
  if(depth>128)throw new InvalidDataException("NBT 嵌套过深。");
  switch(kind){
   case 1: Skip(r,1);break;
   case 2: Skip(r,2);break;
   case 3: case 5: Skip(r,4);break;
   case 4: case 6: Skip(r,8);break;
   case 7: Skip(r,Int32(r));break;
   case 8:
    string text=ReadString(r);
    if(path=="/Data/LevelName")Name=text;
    if(path=="/Data/Version/Name")Version=text;
    break;
   case 9:
    int itemKind=r.ReadByte(), count=Int32(r);
    if(count<0||count>4000000||itemKind==0&&count!=0)throw new InvalidDataException("NBT 列表无效。");
    for(int i=0;i<count;i++)Value(r,itemKind,"",depth+1);
    break;
   case 10: Compound(r,path,depth);break;
   case 11: Skip(r,4L*Int32(r));break;
   case 12: Skip(r,8L*Int32(r));break;
   default: throw new InvalidDataException("未知 NBT 类型。");
  }
 }
 static void Skip(BinaryReader r,long length){
  if(length<0||length>16000000)throw new InvalidDataException("NBT 数据长度无效。");
  while(length>0){
   int n=(int)Math.Min(length,32768);
   if(r.ReadBytes(n).Length!=n)throw new EndOfStreamException();
   length-=n;
  }
 }
}
