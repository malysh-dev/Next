using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Windows.Forms;

namespace Cdz {
  public partial class Desk {
    internal static string ReadDocx(Stream stream,out bool images){
      images=false;
      var text=new StringBuilder();
      const string word="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
      using(var archive=new ZipArchive(stream,ZipArchiveMode.Read,true)){
        var file=archive.GetEntry("word/document.xml");
        if(file==null||file.Length>4500000||archive.Entries.Count>1200)throw new InvalidDataException();
        foreach(var part in archive.Entries)if(part.FullName.StartsWith("word/media/",StringComparison.Ordinal))images=true;
        var opt=new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4500000};
        using(var s=file.Open())using(var xml=XmlReader.Create(s,opt)){
          bool content=false;
          while(xml.Read()){
            if(xml.NodeType==XmlNodeType.Text&&content)text.Append(xml.Value);
            if(xml.NamespaceURI==word){
              if(xml.LocalName=="t")content=xml.IsStartElement()&&!xml.IsEmptyElement;
              if(xml.LocalName=="p"&&xml.NodeType==XmlNodeType.EndElement||xml.LocalName=="br"&&xml.IsStartElement())text.AppendLine();
              if(xml.LocalName=="tab"&&xml.IsStartElement())text.Append(" ");
              if(xml.LocalName=="drawing"||xml.LocalName=="pict")images=true;
            }
            if(text.Length>7500)throw new InvalidDataException("Слишком длинный документ. Скопируйте только нужное условие.");
          }
        }
      }
      return text.ToString().Trim();
    }
    void LoadDocument(string note){
      if(Find(note)==null||working)return;
      using(var pick=new OpenFileDialog{Title="Добавить текст задания",Filter="Документы Word (*.docx)|*.docx",Multiselect=false,CheckFileExists=true,RestoreDirectory=true}){
        if(pick.ShowDialog(this)!=DialogResult.OK)return;
        try{
          if(new FileInfo(pick.FileName).Length>24000000)throw new IOException();
          bool images;string content;
          using(var s=File.OpenRead(pick.FileName))content=ReadDocx(s,out images);
          if(content.Length==0){Toast("В документе нет текста. Прикрепите снимок задания.");return;}
          if(!closed)ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="document",id=note,content,images}));
        }catch(InvalidDataException ex){Toast(ex.Message.Contains("Слишком")?ex.Message:"Не удалось прочитать DOCX. Вставьте текст или снимок.");}
         catch{Toast("Не удалось прочитать файл. Прикрепите снимок задания.");}
      }
    }
  }
}
