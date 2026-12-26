using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Dotster;

namespace Desk {
 sealed class Snapshot {
  public List<Card> Items=new List<Card>();
  public List<string> Errors=new List<string>();
  public string Markdown="", Info="";
  public void ReadAll(string registry,string folder){
   bool ok=false;
   try{
    Store store=new Store(Store.DefaultDirectory);
    Items.AddRange(Data.LocalCards(store.Read()));
    ok=true;
   }catch(Exception ex){Errors.Add("Dotster · "+ex.Message);}
   if(registry!=""){
    try{
     Markdown=Data.Read(registry,4000000);
     Items.AddRange(Data.Registry(Markdown,File.GetLastWriteTimeUtc(registry).ToString("o")));
    }catch(Exception ex){Errors.Add("Реестр · "+ex.Message);}
   }
   try{
    string path=Data.PathFor("schedule.tsv");
    if(File.Exists(path))Items.AddRange(Data.Schedule(Data.Read(path,500000)));
   }catch(Exception ex){Errors.Add("Расписание · "+ex.Message);}
   if(folder==""){Info="Обмен выключен";return;}
   try{
    if(!Directory.Exists(folder))throw new IOException("Общая папка недоступна");
    string own=Path.Combine(folder,"desk-"+Data.Machine+".tsv");
    if(ok){
     string body=Data.Export(Items);
     if(Data.Utf.GetByteCount(body)>2000000)throw new IOException("Снимок больше 2 МБ");
     if(!File.Exists(own)||Data.Read(own,2000000)!=body)Data.Save(own,body);
    }
    int count=0;
    foreach(string f in Directory.EnumerateFiles(folder,"desk-*.tsv").Take(20)){
     if(String.Equals(own,f,StringComparison.OrdinalIgnoreCase))continue;
     try{
      string name=Path.GetFileNameWithoutExtension(f).Substring(5);
      Items.AddRange(Data.Peer(Data.Read(f,2000000),name).ToList());count++;
     }catch(Exception e){Errors.Add(e.Message);}
    }
    Info="Снимков с других ПК: "+count;
   }catch(Exception ex){Errors.Add("Обмен · "+ex.Message);}
  }
 }

 public sealed class Dashboard : Form {
  readonly ListView table=new ListView();
  readonly TextBox detail=new TextBox(),find=new TextBox();
  readonly Label summary=new Label(),foot=new Label();
  readonly TabControl tabs=new TabControl();
  readonly Timer clock=new Timer{Interval=5000};
  readonly BackgroundWorker bg=new BackgroundWorker();
  readonly List<Button> actions=new List<Button>();
  Snapshot snap=new Snapshot();
  string registry="",folder="";
  int version;
  bool drawing;
  const int Limit=30;
  static readonly Color Ink=Color.FromArgb(236,239,247), Dim=Color.FromArgb(169,183,206),
    Base=Color.FromArgb(21,27,40), Surface=Color.FromArgb(31,40,58),
    Accent=Color.FromArgb(111,222,192), Warning=Color.FromArgb(255,186,108);
  static string Setting(string name){
   string file=Data.PathFor(name);
   return File.Exists(file)?Data.Read(file,8192).Trim():"";
  }
  static Button Add(FlowLayoutPanel panel,string text,Action run){
   Button b=new Button{Text=text,AutoSize=true,Height=32,FlatStyle=FlatStyle.Flat,ForeColor=Ink,BackColor=Color.FromArgb(50,64,89),Margin=new Padding(3)};
   b.FlatAppearance.BorderSize=0;b.Click+=delegate{try{run();}catch(Exception ex){MessageBox.Show(ex.Message,"Dotster Desk");}};
   panel.Controls.Add(b);return b;
  }
  static FlowLayoutPanel Bar(){return new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Padding=new Padding(2)};}
  static void Line(TableLayoutPanel panel,Control c,int h){
   int n=panel.RowStyles.Count;
   panel.RowStyles.Add(h>0?new RowStyle(SizeType.Absolute,h):new RowStyle(SizeType.Percent,100));
   panel.Controls.Add(c,0,n);c.Dock=DockStyle.Fill;
  }
  public Dashboard(){
   Directory.CreateDirectory(Data.Home);
   registry=Setting("registry.path");folder=Setting("exchange.path");
   Text="Dotster Desk  /  "+Data.Machine;
   Font=new Font("Segoe UI",10);BackColor=Base;ForeColor=Ink;
   StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1110,735);MinimumSize=new Size(880,610);
   AutoScaleMode=AutoScaleMode.Dpi;KeyPreview=true;
   TableLayoutPanel panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(14)};
   panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(panel);
   summary.Font=new Font("Segoe UI Semibold",14);summary.ForeColor=Accent;summary.TextAlign=ContentAlignment.MiddleLeft;
   summary.Text="DOTSTER   /   Загрузка…";Line(panel,summary,50);
   FlowLayoutPanel top=Bar();
   top.Controls.Add(new Label{Text="Поиск",Width=54,Height=31,TextAlign=ContentAlignment.MiddleLeft});
   find.Width=185;find.Margin=new Padding(3,6,8,0);find.TextChanged+=delegate{Render();};top.Controls.Add(find);
   Add(top,"Реестр…",PickRegistry);Add(top,"Обмен…",PickExchange);
   Add(top,"Расписание…",PickSchedule);Add(top,"Обновить",RefreshData);
   CheckBox pin=new CheckBox{Text="Поверх окон",AutoSize=true,Margin=new Padding(12,9,0,0)};
   pin.CheckedChanged+=delegate{TopMost=pin.Checked;};top.Controls.Add(pin);Line(panel,top,52);
   foreach(string name in new[]{"Активные","Без обновлений","Мои дела","Автоматизации","История","Весь реестр"})tabs.TabPages.Add(name);
   tabs.SelectedIndexChanged+=delegate{Render();};Line(panel,tabs,34);
   table.View=View.Details;table.FullRowSelect=true;table.MultiSelect=false;table.HideSelection=false;
   table.BackColor=Surface;table.ForeColor=Ink;table.BorderStyle=BorderStyle.None;
   table.Columns.Add("Задача",370);table.Columns.Add("Состояние",164);table.Columns.Add("Прогресс",94);
   table.Columns.Add("Источник",166);table.Columns.Add("Обновлено",160);
   table.Resize+=delegate{table.Columns[0].Width=Math.Max(225,table.ClientSize.Width-610);};
   table.SelectedIndexChanged+=delegate{if(!drawing)Explain();};Line(panel,table,0);
   detail.Multiline=true;detail.ReadOnly=true;detail.ScrollBars=ScrollBars.Vertical;
   detail.BackColor=Base;detail.ForeColor=Ink;detail.BorderStyle=BorderStyle.FixedSingle;Line(panel,detail,120);
   FlowLayoutPanel bottom=Bar();
   actions.Add(Add(bottom,"Запросить паузу",delegate{Request("pause");}));
   actions.Add(Add(bottom,"Продолжить",delegate{Request("resume");}));
   actions.Add(Add(bottom,"Снять запрос",delegate{Request("");}));
   Add(bottom,"Копировать шаг",delegate{Card c=Selected();if(c!=null)Clipboard.SetText(String.IsNullOrWhiteSpace(c.Resume)?c.Title:c.Resume);});
   Add(bottom,"Исходная панель",delegate{new StudioWindow().Show(this);});Line(panel,bottom,51);
   foot.AutoEllipsis=true;foot.ForeColor=Dim;foot.TextAlign=ContentAlignment.MiddleLeft;Line(panel,foot,52);
   bg.DoWork+=delegate(object o,DoWorkEventArgs e){
    string[] paths=(string[])e.Argument;Snapshot s=new Snapshot();s.ReadAll(paths[0],paths[1]);e.Result=s;
   };
   bg.RunWorkerCompleted+=delegate(object o,RunWorkerCompletedEventArgs e){
    if(IsDisposed||Disposing)return;
    if(e.Error!=null){foot.Text=e.Error.Message;return;}
    if(started!=version){RefreshData();return;}
    snap=(Snapshot)e.Result;Render();
   };
   clock.Tick+=delegate{RefreshData();};Shown+=delegate{RefreshData();clock.Start();};
   FormClosed+=delegate{clock.Stop();clock.Dispose();};
   KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.F5)RefreshData();};
  }
  int started;
  void RefreshData(){
   if(bg.IsBusy)return;started=version;bg.RunWorkerAsync(new[]{registry,folder});
  }
  void PickRegistry(){
   using(OpenFileDialog d=new OpenFileDialog{Filter="Markdown|*.md|Все файлы|*.*",Title="Выберите реестр, доступ только для чтения"}){
    if(d.ShowDialog(this)!=DialogResult.OK)return;
    Data.Read(d.FileName,4000000);
    Data.Save(Data.PathFor("registry.path"),d.FileName);registry=d.FileName;version++;
    tabs.SelectedIndex=2;RefreshData();
   }
  }
  void PickSchedule(){
   using(OpenFileDialog d=new OpenFileDialog{Filter="Расписание|*.tsv;*.txt",Title="Импорт расписания • UTF-8"}){
    if(d.ShowDialog(this)!=DialogResult.OK)return;
    string body=Data.Read(d.FileName,500000);
    int n=Data.Schedule(body).Count();
    if(n==0||MessageBox.Show("Заменить локальное расписание? Записей: "+n,"Импорт",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    string path=Data.PathFor("schedule.tsv");
    if(File.Exists(path))Data.Save(path+"."+Guid.NewGuid().ToString("N")+".bak",Data.Read(path,500000));
    Data.Save(path,body);version++;tabs.SelectedIndex=3;RefreshData();
   }
  }
  void PickExchange(){
   if(folder!=""){
    if(MessageBox.Show("Выключить обмен с папкой "+folder+"?\nУже записанные снимки останутся в ней.","Обмен",MessageBoxButtons.YesNo)==DialogResult.Yes){
     Data.Save(Data.PathFor("exchange.path"),"");folder="";version++;RefreshData();
    }
    return;
   }
   using(FolderBrowserDialog d=new FolderBrowserDialog{Description="Выберите отдельную приватную папку, синхронизированную на двух ПК"}){
    if(d.ShowDialog(this)!=DialogResult.OK)return;
    if(MessageBox.Show("В "+d.SelectedPath+" будут сохраняться имя ПК, ID, названия, статусы, время и проценты незавершённых задач Dotster. Доступ к ним получат все, кто видит папку. Включить обмен?","Обмен",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    Data.Save(Data.PathFor("exchange.path"),d.SelectedPath);folder=d.SelectedPath;version++;RefreshData();
   }
  }
  Card Selected(){return table.SelectedItems.Count==0?null:table.SelectedItems[0].Tag as Card;}
  void Request(string value){
   Card c=Selected();if(c==null||!c.Local||c.Closed)return;
   Data.Save(Data.SignalPath(Data.Home,c.Id),value);Explain();
  }
  void Explain(){
   Card c=Selected();foreach(Button b in actions)b.Enabled=c!=null&&c.Local&&!c.Closed;
   if(c==null){
    detail.Text=tabs.SelectedIndex==5?snap.Markdown:table.Items.Count>0?"Выбери строку для просмотра подробностей.":
     tabs.SelectedIndex==3?"Импортируй локальное расписание в формате TSV. Изменения в облаке сюда автоматически не поступают.":
     tabs.SelectedIndex==2?"Выбери файл кнопкой «Реестр…». Исходный текст доступен на вкладке «Весь реестр».":
     tabs.SelectedIndex==1?"Нет активных задач без обновлений дольше "+Limit+" минут.":"Здесь пока нет задач. Статусы поступают через DotsterCLI.";
    return;
   }
   string signal="";
   if(c.Local&&!c.Closed){
    try{
     string request=Data.Signal(Data.Home,c.Id);
     signal=request==""?"Пауза и продолжение требуют поддержки исполнителя.":(request=="pause"?"Запрошена пауза":"Запрошено продолжение")+" · подтверждение смотри в статусе задачи.";
    }catch(Exception ex){signal=ex.Message;}
   }
   string nextText=String.Join(Environment.NewLine,new[]{c.Title+"  /  "+c.Source+"  /  "+c.Id,c.Project,c.Detail,c.Resume,signal}.Where(s=>!String.IsNullOrEmpty(s)));
   if(detail.Text!=nextText)detail.Text=nextText;
  }
  static string When(DateTime t){return t==DateTime.MinValue?"—":t.ToLocalTime().ToString("dd.MM.yyyy HH:mm");}
  void Render(){
   int tab=tabs.SelectedIndex;DateTime now=DateTime.UtcNow;
   List<Card> all=snap.Items;
   var jobs=all.Where(c=>c.Source!="Реестр.md"&&c.Status!="schedule").ToList();
   var live=jobs.Where(c=>!c.Closed).ToList();
   var stale=live.Where(c=>c.Stale(now,Limit)).ToList();
   DateTime last=jobs.Where(c=>c.Local).Select(c=>c.Stamp).DefaultIfEmpty(DateTime.MinValue).Max();
   summary.Text="DOTSTER   /   "+live.Count+" активных     ·     "+stale.Count+" без обновлений     ·     Последняя запись ПК   "+When(last);
   foot.ForeColor=snap.Errors.Count>0?Warning:Dim;
   foot.Text=(snap.Errors.Count>0?String.Join("   /   ",snap.Errors):snap.Info+"   ·   "+Data.Machine+"   ·   Чтение каждые 5 с")+
    Environment.NewLine+(tab==3?"Локальный снимок расписания. Время обновления относится к импорту.":tab==2?"Реестр доступен только для чтения. Время указано для файла.":tab==5?registry:"Метка «Нет связи?» означает, что у задачи нет новых записей "+Limit+" мин. Это не доказывает остановку.");
   IEnumerable<Card> rows=tab==0?live:tab==1?stale:tab==2?all.Where(c=>c.Source=="Реестр.md"):tab==3?all.Where(c=>c.Status=="schedule"):tab==4?jobs.Where(c=>c.Closed):Enumerable.Empty<Card>();
   if(tab==0||tab==4)rows=rows.OrderByDescending(c=>c.Stamp);
   string q=find.Text.Trim();
   if(q.Length!=0)rows=rows.Where(c=>(c.Title+" "+c.Source+" "+c.Project+" "+c.Detail+" "+c.Id).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
   Card previous=Selected();string key=previous==null?"":previous.Key;
   int scroll=table.Items.Count==0||table.TopItem==null?0:table.TopItem.Index;
   drawing=true;table.BeginUpdate();
   try{
    table.Items.Clear();
    if(tab==5){
     int n=0;
     foreach(string line in snap.Markdown.Split('\n')){
      n++;if(line.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
      table.Items.Add(new ListViewItem(new[]{line.TrimEnd('\r'),"Строка "+n,"","Реестр.md",""}){Tag=new Card{Source="Текст",Id=n.ToString(),Title=line}});
      if(table.Items.Count>=5000)break;
     }
    }
    foreach(Card c in rows){
     bool old=c.Stale(now,Limit);
     string status=c.Status=="schedule"?c.Detail:old?"Нет связи?":Commands.Label(c.Status);
     ListViewItem item=new ListViewItem(new[]{c.Title,status,c.Percent.HasValue?c.Percent.Value+"%":"—",c.Source,When(c.Stamp)});
     item.Tag=c;item.ForeColor=old||c.Status=="failed"||c.Status=="blocked"?Warning:c.Status=="running"?Accent:c.Closed?Dim:Ink;
     table.Items.Add(item);if(c.Key==key)item.Selected=true;
    }
    if(table.Items.Count>0 && table.SelectedItems.Count==0 && tab!=5)table.Items[0].Selected=true;
   }finally{table.EndUpdate();drawing=false;}
   if(scroll>0&&scroll<table.Items.Count)table.TopItem=table.Items[scroll];
   Explain();
  }
  [STAThread]public static int Main(string[] args){
   try{
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    if(args.Length==1&&args[0]=="--check-ui"){
     using(Dashboard window=new Dashboard()){window.CreateControl();window.Render();}
     return 0;
    }
    bool created;
    using(var instance=new System.Threading.Mutex(true,@"Local\DotsterDesk",out created)){
     if(!created){MessageBox.Show("Dotster Desk уже запущен.");return 0;}
     Application.Run(new Dashboard());
    }
    return 0;
   }catch(Exception e){MessageBox.Show(e.Message,"Dotster Desk");return 1;}
  }
 }
}
