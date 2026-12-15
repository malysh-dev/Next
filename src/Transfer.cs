using System;
using System.IO;
using System.Globalization;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Cdz {
  public partial class Desk {
    void SavePackage(MessageIn m){
      bool saved=false;
      try{
        string blob=m.text??"";
        if(blob.Length>2500000||!Regex.IsMatch(blob,@"\ACDZ3\.[A-Za-z0-9+/]{16}\.[A-Za-z0-9+/]+={0,2}\z"))throw new InvalidDataException();
        using(var dialog=new SaveFileDialog {Filter="Записи Next|*.cdz",FileName="Записи.cdz",DefaultExt="cdz",AddExtension=true,OverwritePrompt=true,RestoreDirectory=true}){
          if(dialog.ShowDialog(this)==DialogResult.OK&&String.Equals(Path.GetExtension(dialog.FileName),".cdz",StringComparison.OrdinalIgnoreCase)){
            File.WriteAllText(dialog.FileName,blob,Encoding.ASCII);saved=true;
          }
        }
        Post(new {type="transfer",m.number,saved,message=saved?"":"Сохранение отменено."});
      }catch{Post(new {type="transfer",m.number,message="Не удалось записать файл. Проверьте папку и свободное место."});}
    }
    static bool ValidTransfer(Note n){
      DateTime date;
      if(n==null||!DateTime.TryParseExact(n.due,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date)||
         String.IsNullOrWhiteSpace(n.subject)||String.IsNullOrWhiteSpace(n.task)||String.IsNullOrWhiteSpace(n.answer)||
         n.subject.Length>100||n.task.Length>6000||n.answer.Length>18000||n.why==null||n.why.Length>9000||
         n.extra==null||n.extra.Length>9000||!new[]{"","subject","predicate"}.Contains(n.mark))return false;
      return !Regex.IsMatch(n.subject+n.task+n.answer+n.why+n.extra,@"https?://|@\w|[\u0000\u202A-\u202E\u2066-\u2069]",RegexOptions.IgnoreCase);
    }
    void LoadPackage(MessageIn m){
      if(working||scanning||m.rows==null||m.rows.Count<1||m.rows.Count>75||!m.rows.All(ValidTransfer)){
        Post(new {type="transfer",m.number,message="Дождитесь конца проверки и сверьте файл."});return;
      }
      int added=0;string date="";
      foreach(var item in m.rows){
        var old=data.notes.FirstOrDefault(x=>x.due==item.due&&x.subject==item.subject&&x.task==item.task);
        if(old!=null&&(old.answer.Length>0||old.queued||old.maySend||old.state=="loading"))continue;
        if(old==null){
          old=new Note{id=Data.Key("manual|"+item.subject+"|"+item.due+"|"+item.task),manual=true,
            due=item.due,subject=item.subject,task=item.task,book=data.shelf.Code(item.subject,item.task),summary=Notes.Caption(item.task)};
          data.notes.Add(old);
        }
        old.transferred=true;old.state="ready";old.source="С другого устройства";
        old.answer=item.answer;old.why=item.why;old.extra=item.extra;old.mark=item.mark;old.reason="";
        added++;
        if(date=="")date=old.due;
      }
      if(added>0){data.notes=data.notes.OrderBy(n=>n.due).ThenBy(n=>n.subject).ToList();Save();Send();}
      Post(new {type="transfer",m.number,added,date});
    }
  }
}
