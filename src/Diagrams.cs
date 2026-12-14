using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;

namespace Cdz {
  public static class Diagrams {
    public const int Limit=4;
    public static bool Allowed(string url){
      return url!=null&&Regex.IsMatch(url,@"\Ahttps://budu5\.com/files/panelimage/(?:[0-9]{1,9}/){3}[0-9]{1,10}\.(?:png|jpe?g)\z");
    }
    public static string Label(int index){return "Фрагмент "+"АБВГ"[index];}
    static int U16(byte[] b,int at){return b[at]*256+b[at+1];}
    // Check dimensions before giving an external image to the decoder.
    static Size SizeOf(byte[] b){
      if(b==null||b.Length<24||b.Length>2500000)throw new InvalidDataException();
      if(BitConverter.ToUInt64(b,0)==0x0A1A0A0D474E5089UL&&BitConverter.ToUInt32(b,12)==0x52444849U){
        if(U16(b,16)>0||U16(b,20)>0)throw new InvalidDataException();
        return new Size(U16(b,18),U16(b,22));
      }
      if(U16(b,0)==0xFFD8){
        int pos=2;
        while(pos+8<b.Length&&b[pos]==255){
          int tag=b[pos+1];
          if(tag==255){pos++;continue;}
          var length=U16(b,pos+2);
          if(length<2||pos+2+length>b.Length)break;
          if((tag==192||tag==193||tag==194)&&length>=8)return new Size(U16(b,pos+7),U16(b,pos+5));
          pos+=length+2;
        }
      }
      throw new InvalidDataException();
    }
    public static string Bundle(List<byte[]> images){
      if(images==null||images.Count==0||images.Count>Limit)throw new InvalidDataException();
      var boxes=new List<Rectangle>();
      int width=212,height=0;
      foreach(var bytes in images){
        Size size=SizeOf(bytes);
        if(size.Width<1||size.Height<1||size.Width>2352||size.Height>2328)throw new InvalidDataException();
        int scale=size.Width<96&&size.Height<72?4:1;
        var box=new Rectangle(16,height+40,size.Width*scale,size.Height*scale);
        boxes.Add(box);height=box.Bottom+16;width=Math.Max(width,box.Right+16);
        if(height>2400)throw new InvalidDataException();
      }
      using(var page=new Bitmap(width,height,PixelFormat.Format24bppRgb))
      using(var font=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel))
      using(var stream=new MemoryStream()){
        using(var g=Graphics.FromImage(page)){
          g.Clear(Color.White);
          for(int i=0;i<images.Count;i++){
            var rect=boxes[i];
            g.DrawString(Label(i),font,Brushes.Black,14,rect.Y-34);
            using(var src=new MemoryStream(images[i],false))
            using(var picture=Image.FromStream(src,false,true)){
              if(picture.Size!=SizeOf(images[i])||
                 picture.RawFormat.Guid!=ImageFormat.Jpeg.Guid&&picture.RawFormat.Guid!=ImageFormat.Png.Guid)throw new InvalidDataException();
              if(rect.Size==picture.Size)g.DrawImageUnscaled(picture,rect.Location);
              else{
                g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(picture,rect,0,0,picture.Width,picture.Height,GraphicsUnit.Pixel);
              }
            }
          }
        }
        page.Save(stream,ImageFormat.Png);
        if(stream.Length>1000000)throw new InvalidDataException();
        return "data:image/png;base64,"+Convert.ToBase64String(stream.ToArray());
      }
    }
  }
}
