using System;
using System.IO;
using System.Linq;
using Dotster;
namespace Desk {
 public static class Tests {
  static void Check(bool value,string test){
   if(!value)throw new Exception("FAIL: "+test);
   Console.WriteLine("PASS "+test);
  }
  public static int Main(){
   string root=Path.Combine(Path.GetTempPath(),"desk-test-"+Guid.NewGuid().ToString("N"));
   try{
    Store s=new Store(root);
    Commands.Run(new[]{"task","job","Тест","running","--progress","12","--detail","private","--resume-prompt","hidden"},s);
    Card t=Data.LocalCards(s.Read()).Single();
    Check(t.Stamp!=DateTime.MinValue && !t.Stale(t.Stamp.AddMinutes(29),30),"fresh");
    Check(t.Stale(t.Stamp.AddMinutes(30),30),"threshold");
    string body=Data.Export(new[]{t});
    Check(!body.Contains("private")&&!body.Contains("hidden"),"minimal snapshot");
    Card other=Data.Peer(body,"peer").Single();
    Check(!other.Local && other.Percent==12 && other.Title=="Тест" && Data.Export(new[]{other})=="","read-only peer");
    t.Status="waiting";Check(!t.Stale(DateTime.UtcNow.AddDays(1),30),"no waiting alerts");
    t.Status="complete";Check(Data.Export(new[]{t})=="","closed not exported");
    bool bad=false;try{Data.Peer("bad","peer").ToList();}catch(FormatException){bad=true;}
    Check(bad,"malformed snapshot");
    Card[] md=Data.Registry("# Тест\n- [ ] a\n * [X] b\n~~~\n- ignored\n~~~\n|Задача|Статус|\n|---|---|\n|c|готово|","").ToArray();
    Check(md.Length==3 && md[0].Project=="Тест" && md[1].Closed && md[2].Closed,"markdown");
    Check(Data.Schedule("# skip\nA\tB\tC").Single().Detail=="B","schedule");
    string p=Data.SignalPath(root,t.Id);
    Data.Save(p,"pause");Check(Data.Signal(root,t.Id)=="pause","pause");
    Data.Save(p,"resume");Check(Data.Signal(root,t.Id)=="resume","resume");
    Data.Save(p,"");Check(Data.Signal(root,t.Id)=="" && s.Read().tasks["job"].status=="running","no fabricated status");
    Check(Data.SignalPath(root,"JOB")!=p,"case-sensitive IDs");
    return 0;
   }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
   finally{if(Directory.Exists(root))Directory.Delete(root,true);}
  }
 }
}
