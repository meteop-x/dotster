using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Dotster;

namespace Desk {
 public sealed class Card {
  public string Id, Title, Status, Detail, Updated, Source, Project, Resume;
  public int? Percent;
  public bool Local;
  public DateTime Stamp {
   get {
    DateTime t;
    return DateTime.TryParse(Updated, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t)
      ? t.ToUniversalTime() : DateTime.MinValue;
   }
  }
  public bool Stale(DateTime now, int limit) {
   return Status=="running" && (Stamp==DateTime.MinValue || (now-Stamp).TotalMinutes>=limit);
  }
  public bool Closed {get{return Status=="complete" || Status=="cancelled";}}
  public string Key {get{return Source+"\n"+Id;}}
 }
 public static class Data {
  public static readonly string Home=Path.Combine(Store.DefaultDirectory,"Desk");
  public static readonly string Machine=Environment.MachineName;
  public static readonly Encoding Utf=new UTF8Encoding(false,true);
  public static string PathFor(string name){return Path.Combine(Home,name);}
  public static string Read(string file,int limit) {
   FileInfo info=new FileInfo(file);
   if((info.Attributes & FileAttributes.ReparsePoint)!=0 || info.Length>limit) throw new IOException("Недоступная ссылка или слишком большой файл: "+info.Name);
   return File.ReadAllText(file,Utf);
  }
  public static void Save(string path,string content){
   string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    using(FileStream fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    using(StreamWriter sw=new StreamWriter(fs,Utf))sw.Write(content);
    if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  public static List<Card> LocalCards(State state){
   return Commands.Sorted(state).Select(t=>new Card{Source=Machine,Local=true,Id=t.id,Title=t.title,
    Status=t.status,Updated=t.updated,Detail=t.detail,Resume=t.resume,Project=t.project,Percent=t.progress}).ToList();
  }
  static string Clean(string value){return (value??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');}
  public static string Export(IEnumerable<Card> cards){
   return String.Join("\n",cards.Where(c=>c.Local && !c.Closed).Select(c=>String.Join("\t",new[]{
    c.Id,Clean(c.Title),c.Status,c.Updated,c.Percent.ToString()})));
  }
  public static IEnumerable<Card> Peer(string content,string machine){
   foreach(string line in content.Split('\n')){
    if(String.IsNullOrWhiteSpace(line))continue;
    string[] f=line.TrimEnd('\r').Split('\t'); int n;
    if(f.Length!=5||!Commands.ValidID(f[0])||!Commands.Statuses.Contains(f[2])||f[1].Length>200)throw new FormatException("Неверный снимок "+machine);
    Card c=new Card{Id=f[0],Title=f[1],Status=f[2],Updated=f[3],Source=machine};
    if(Int32.TryParse(f[4],out n)&&n>=0&&n<=100)c.Percent=n;
    yield return c;
   }
  }
  public static IEnumerable<Card> Registry(string md,string stamp){
   string section="";int i=0;
   string fence=null;
   foreach(string raw in md.Split('\n')){
    i++;string s=raw.Trim();
    if(s.StartsWith("~~~")||s.StartsWith("```")){
     if(fence==null)fence=s.Substring(0,3);else if(s.StartsWith(fence))fence=null;
     continue;
    }
    if(fence!=null||s.Length==0)continue;
    if(s.StartsWith("#")){section=s.TrimStart('#',' ');continue;}
    Match m=Regex.Match(s,@"^(?:[-*+]|\d+[.)])\s+(?:\[([ xX✓-])\]\s*)?(.+)$");
    string title,status="queued";
    if(m.Success){
     title=m.Groups[2].Value;
     if("xX✓".Contains(m.Groups[1].Value)&&m.Groups[1].Value.Length>0)status="complete";
     if(m.Groups[1].Value=="-")status="deferred";
    }else if(s.StartsWith("|") && s.IndexOf('|',1)>0){
     string[] a=s.Trim('|').Split('|').Select(v=>v.Trim()).ToArray();
     if(a.All(v=>Regex.IsMatch(v,@"^:?-*:?$"))||a.Any(v=>Regex.IsMatch(v,@"^(задача|статус|название|status|task)$",RegexOptions.IgnoreCase)))continue;
     title=String.Join(" · ",a.Where(v=>v.Length>0));
     if(a.Any(v=>Regex.IsMatch(v,@"^(готово|выполнено|закрыто|done|✅)$",RegexOptions.IgnoreCase)))status="complete";
     else if(a.Any(v=>Regex.IsMatch(v,@"^(ожидание|жду ответа|waiting)$",RegexOptions.IgnoreCase)))status="waiting";
    }else continue;
    yield return new Card{Id=i.ToString(),Source="Реестр.md",Project=section,Title=title,Status=status,
     Detail="Строка "+i+" · дата относится ко всему файлу\n"+s,Updated=stamp};
   }
  }
  public static string SignalPath(string root,string id){
   if(!Commands.ValidID(id))throw new ArgumentException("Некорректный идентификатор");
   return Path.Combine(root,"control-"+BitConverter.ToString(Encoding.ASCII.GetBytes(id)).Replace("-","")+".txt");
  }
  public static string Signal(string root,string id){
   string path=SignalPath(root,id);
   if(!File.Exists(path))return "";
   string v=Read(path,80).Trim();
   if(v!="pause" && v!="resume" && v!="")throw new FormatException("Неизвестный запрос");
   return v;
  }
  public static IEnumerable<Card> Schedule(string content){
   int i=0;
   foreach(string line in content.Split('\n')){
    i++;if(String.IsNullOrWhiteSpace(line)||line.StartsWith("#"))continue;
    string[] fields=line.TrimEnd('\r').Split('\t');
    if(fields.Length<2)throw new FormatException("Расписание, строка "+i+": нужен разделитель TAB");
    yield return new Card{Source="Расписание",Id=i.ToString(),Title=fields[0],Status="schedule",
      Detail=fields[1],Project=fields.Length>2?fields[2]:"",Updated=fields.Length>3?fields[3]:""};
   }
  }
 }
}
