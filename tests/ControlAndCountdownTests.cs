// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ImageNdi;
static class ControlAndCountdownTests {
 const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static object Get(object o,string name){return o.GetType().GetField(name,Flags).GetValue(o);}
 static void Put(object o,string name,object value){o.GetType().GetField(name,Flags).SetValue(o,value);}
 static object Call(object o,string name,params object[] args){return o.GetType().GetMethod(name,Flags).Invoke(o,args);}
 sealed class Sender:IVideoSender {public void Send(byte[] p,int w,int h,int f){Thread.Sleep(10);}public void Dispose(){}}
 sealed class Timed:IFrameSource,IPlaybackSource {public bool Disposed;public VideoPlaybackStatus Status;readonly byte[] frame=new byte[1024];public Timed(){frame[3]=255;Status=VideoPlaybackStatus.FromFrames("movie.mov",20,51,10,true,false);}public string Error{get{return null;}}public byte[] ReadFrame(){return frame;}public byte[] ReadPlaybackFrame(out VideoPlaybackStatus status){status=Status.Copy();return frame;}public void Dispose(){Disposed=true;}}
 static T Pump<T>(Task<T> task){var until=DateTime.UtcNow.AddSeconds(12);while(!task.IsCompleted&&DateTime.UtcNow<until){Application.DoEvents();Thread.Sleep(2);}if(!task.IsCompleted)throw new Exception("Timeout test TCP/UI");return task.GetAwaiter().GetResult();}
 static string[] Send(int port,params string[] lines){return Pump(Task.Run(()=>{using(var client=new TcpClient("127.0.0.1",port)){client.ReceiveTimeout=8000;using(var stream=client.GetStream())using(var reader=new StreamReader(stream,Encoding.UTF8)){var results=new List<string>();foreach(string line in lines){byte[] bytes=Encoding.ASCII.GetBytes(line+"\n");stream.Write(bytes,0,bytes.Length);results.Add(reader.ReadLine());}return results.ToArray();}}}));}
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr GetWindow(IntPtr window,uint command);
 static bool IsAbove(Form upper,Form lower){
  const uint GW_HWNDPREV=3;
  for(IntPtr handle=GetWindow(lower.Handle,GW_HWNDPREV);handle!=IntPtr.Zero;handle=GetWindow(handle,GW_HWNDPREV)){
   if(handle==upper.Handle)return true;
  }
  return false;
 }
 static void Wait(Func<bool> condition){var until=DateTime.UtcNow.AddSeconds(3);while(!condition()&&DateTime.UtcNow<until){Application.DoEvents();Thread.Sleep(5);}if(!condition())throw new Exception("Condizione Program non raggiunta");}
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr GetActiveWindow();
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool PostMessage(IntPtr window,uint message,IntPtr wParam,IntPtr lParam);

 static void CheckWindowClose(string dir,bool pin,bool dirty,Action<bool,string> check){
  string path=Path.Combine(dir,"close-"+pin+"-"+dirty+".ndiproj");
  var data=new Settings();
  ProjectStore.Normalize(data);
  data.Companion.ControlEnabled=true;
  var reservation=new TcpListener(IPAddress.Loopback,0);
  reservation.Start();
  int port=((IPEndPoint)reservation.LocalEndpoint).Port;
  reservation.Stop();
  data.Companion.ControlAddress="127.0.0.1";data.Companion.ControlPort=port;
  ProjectStore.Write(path,data);
  using(var window=new MainWindow(path+".prefs"))
  using(var replyTimer=new System.Windows.Forms.Timer{Interval=80}){
   window.ShowInTaskbar=false;window.StartPosition=FormStartPosition.Manual;window.Location=new Point(-3000,-3000);
   window.Show();Application.DoEvents();
   Call(window,"ApplyProject",ProjectStore.Read(path),path);
   if(pin)check(Send(port,"ALWAYS_ON_TOP_ON")[0]=="OK ALWAYS_ON_TOP_ON","primo piano attivato prima della chiusura");
   var swap=(CheckBox)Get(window,"swap");
   bool savedSwap=swap.Checked;
   if(dirty)swap.Checked=!savedSwap;
   Put(window,"output",new Playout(new Sender(),16,16,50));
   Put(window,"outW",16);Put(window,"outH",16);Put(window,"activeProgramFps",50);
   Put(window,"previewOutput",new Playout(new Sender(),16,16,50));
   Put(window,"previewW",16);Put(window,"previewH",16);Put(window,"previewFps",50);
   var handle=window.Handle;
   int prompts=0;
   bool owned=true,remoteBlocked=true;
   // Native dialog buttons: Yes=6, No=7, Cancel=2. Answer only this test window's popup.
   int answer=dirty?2:7;
   replyTimer.Tick+=delegate{
    var dialog=GetActiveWindow();
    if(dialog==handle||dialog==IntPtr.Zero)return;
    replyTimer.Stop();
    prompts++;owned &= GetWindow(dialog,4)==handle;
    try{remoteBlocked &= Send(port,"ALWAYS_ON_TOP_ON")[0].StartsWith("ERR ");}
    catch(Exception error){Console.Error.WriteLine(error);remoteBlocked=false;}
    PostMessage(dialog,0x111,(IntPtr)answer,IntPtr.Zero);
    replyTimer.Start();
   };
   replyTimer.Start();window.Close();replyTimer.Stop();
   check(prompts==1&&!window.IsDisposed&&owned&&remoteBlocked&&Get(window,"output")!=null&&Get(window,"previewOutput")!=null,
         "annullare la chiusura conserva finestra e flussi attivi");
   check(Send(port,"CONTROL_STATUS")[0].StartsWith("OK CONTROL_STATUS 1 "),"Companion funziona dopo la chiusura annullata");
   prompts=0;answer=dirty&&!pin?7:6;
   replyTimer.Start();window.Close();replyTimer.Stop();
   check(prompts==1&&owned&&remoteBlocked&&window.IsDisposed&&Get(window,"output")==null&&Get(window,"previewOutput")==null,
         "una sola conferma chiude con Companion collegato e due flussi attivi, primo piano "+pin+", modifiche "+dirty);
   check(ProjectStore.Read(path).Swap==(dirty&&answer==6?!savedSwap:savedSwap),"chiusura rispetta la scelta di salvataggio");
  }
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern int GetWindowText(IntPtr window,StringBuilder title,int capacity);
 static void CheckMovedLibraryClose(string dir,Action<bool,string> check){
  string root=Path.Combine(dir,"Grafica"),moved=Path.Combine(dir,"Grafica spostata");
  Directory.CreateDirectory(root);
  string logo=Path.Combine(root,"logo.png"),path=Path.Combine(root,"scaletta.ndiproj");
  using(var image=new Bitmap(16,16))image.Save(logo,System.Drawing.Imaging.ImageFormat.Png);
  var data=new Settings{Root=root,OutputWidth=128,OutputHeight=72};
  ProjectStore.Normalize(data);var block=ProjectStore.AddBlock(data,"Foto");ProjectStore.AddFiles(block,new[]{logo});
  ProjectStore.Write(path,data);
  using(var window=new MainWindow(Path.Combine(dir,"moved.prefs")))
  using(var timer=new System.Windows.Forms.Timer{Interval=80}){
   window.ShowInTaskbar=false;window.StartPosition=FormStartPosition.Manual;window.Location=new Point(-3000,-3000);
   window.Show();Application.DoEvents();Call(window,"ApplyProject",ProjectStore.Read(path),path);
   Directory.Move(root,moved);
   var swap=(CheckBox)Get(window,"swap");swap.Checked=!data.Swap;
   bool save=true,askedForPath=false,unexpected=false;
   timer.Tick+=delegate{
    var dialog=GetActiveWindow();
    if(window.IsDisposed||dialog==IntPtr.Zero||GetWindow(dialog,4)!=window.Handle)return;
    var title=new StringBuilder(160);GetWindowText(dialog,title,title.Capacity);
    if(title.ToString()=="Chiudi NDIPlayer")PostMessage(dialog,0x111,(IntPtr)(save?6:7),IntPtr.Zero);
    else if(title.ToString()=="Cartella del progetto non disponibile - Salva con nome"){
     askedForPath=true;PostMessage(dialog,0x0010,IntPtr.Zero,IntPtr.Zero);
    }else{unexpected=true;PostMessage(dialog,0x111,(IntPtr)1,IntPtr.Zero);}
   };
   timer.Start();window.Close();timer.Stop();
   check(askedForPath&&!unexpected&&!window.IsDisposed&&swap.Checked!=data.Swap&&(string)Get(window,"projectPath")==path,
         "cartella progetto spostata: Salva con nome annullato conserva progetto e modifiche");
   save=false;timer.Start();window.Close();timer.Stop();
   var original=ProjectStore.Read(Path.Combine(moved,"scaletta.ndiproj"));
   check(String.Equals(original.Root,moved,StringComparison.OrdinalIgnoreCase),"la radice del progetto segue la cartella rinominata sul disco");
   check(window.IsDisposed&&!Directory.Exists(root)&&original.Swap==data.Swap&&original.Blocks[0].Files[0]==Path.Combine(moved,"logo.png"),
         "chiusura senza salvare conserva il progetto spostato e non ricrea la vecchia cartella");
  }
  string movedPath=Path.Combine(moved,"scaletta.ndiproj"),movedLogo=Path.Combine(moved,"logo.png");
  using(var reopened=new MainWindow(Path.Combine(dir,"moved.prefs")))
  using(var confirm=new System.Windows.Forms.Timer{Interval=80}){
   reopened.ShowInTaskbar=false;reopened.StartPosition=FormStartPosition.Manual;reopened.Location=new Point(-3000,-3000);
   reopened.Show();Application.DoEvents();
   Call(reopened,"ApplyProject",ProjectStore.Read(movedPath),movedPath);
   var library=(LibraryBrowser)Get(reopened,"files");
   check((string)Get(reopened,"projectPath")==movedPath&&library.SelectedPath==movedLogo&&Get(reopened,"selectedSource")!=null,
         "il progetto riaperto dalla cartella rinominata carica e visualizza l'immagine senza ricollegarla");
   var handle=reopened.Handle;
   confirm.Tick+=delegate{
    var dialog=GetActiveWindow();
    if(dialog!=IntPtr.Zero&&GetWindow(dialog,4)==handle)PostMessage(dialog,0x111,(IntPtr)6,IntPtr.Zero);
   };
   confirm.Start();reopened.Close();confirm.Stop();
   check(reopened.IsDisposed&&!Directory.Exists(root),"il progetto riaperto dopo la rinomina si chiude con Sì");
  }
 }
 public static void Run(Action<bool,string> check){
  var start=VideoPlaybackStatus.FromFrames("a.mov",12,1,25,false,false);check(Math.Abs(start.Remaining-12)<.001&&start.Display().Contains("00:12.0"),"countdown parte dalla durata del video");
  var loop=VideoPlaybackStatus.FromFrames("a.mov",12,326,25,true,false);check(Math.Abs(loop.Position-1)<.001&&loop.Display().Contains("Al prossimo loop: 00:11.0"),"countdown riparte correttamente al giro successivo");
  var end=VideoPlaybackStatus.FromFrames("a.mov",12,300,25,false,true);check(end.Remaining==0&&end.Display().StartsWith("Video terminato"),"countdown senza loop termina a zero");
  check(VideoPlaybackStatus.FromFrames("a",0,1,25,false,false).Display().Contains("non disponibile"),"durata sconosciuta non produce un countdown inventato");
  check(VideoPlaybackStatus.FromFrames("a",3661.2,1,25,false,false).Display().Contains("01:01:01.2"),"countdown supporta video oltre un'ora");
  check(VideoPlaybackStatus.FromFrames("a",Double.NaN,1,25,false,false).Display().Contains("non disponibile"),"metadati di durata non validi non causano eccezioni UI");
  check(!VideoPlaybackStatus.FromFrames("a",12,0,25,false,false).Ready,"countdown distingue avvio da fotogrammi decodificati");
  using(var pgm=new Playout(new Sender(),16,16,50)){var source=new Timed();pgm.CueSource(source,source.ReadFrame(),0,"movie.mov");Wait(()=>pgm.ReadSentPlayback()!=null);var saved=pgm.ReadSentPlayback();saved.Position=999;check(pgm.ReadSentPlayback().Position==5,"monitor countdown conserva snapshot isolato del frame inviato");pgm.Cue(new byte[1024],.3);Wait(()=>pgm.ReadOnAirStatus().Transitioning);check(pgm.ReadSentPlayback()!=null&&!source.Disposed,"countdown e decoder restano attivi durante clear in dissolvenza");Wait(()=>pgm.ReadOnAirStatus().Paths.Length==0);check(pgm.ReadSentPlayback()==null&&source.Disposed,"clear completato rimuove countdown e decoder");}
  CompanionCommand parsed;check(CompanionCommand.TryParse("RESTART",out parsed)&&CompanionCommand.TryParse("VIDEO_STATUS",out parsed)&&!CompanionCommand.TryParse("VIDEO_STATUS 1",out parsed),"parser TCP accetta RESTART e VIDEO_STATUS");check(CompanionCommand.TryParse(" select 0012 ",out parsed)&&parsed.Value=="0012","parser TCP accetta numero e maiuscole/minuscole");check(CompanionCommand.TryParse("play",out parsed)&&parsed.Name=="PLAY"&&CompanionCommand.TryParse("PAUSE",out parsed)&&parsed.Name=="PAUSE"&&!CompanionCommand.TryParse("PLAY 1",out parsed),"parser TCP accetta PLAY e PAUSE senza argomenti");check(!CompanionCommand.TryParse("GO 12",out parsed)&&!CompanionCommand.TryParse("DIGIT 12",out parsed)&&!CompanionCommand.TryParse("SELECT -1",out parsed),"parser rifiuta argomenti non validi senza eseguire comandi");
  foreach(string name in new[]{"CONTROL_STATUS","NDI_START","NDI_STOP","NDI_TOGGLE","NDI_PREVIEW_START","NDI_PREVIEW_STOP","NDI_PREVIEW_TOGGLE","PLAY_PAUSE"})check(CompanionCommand.TryParse(name,out parsed)&&!CompanionCommand.TryParse(name+" 1",out parsed),"parser TCP: "+name);
  var received=new List<string>();using(var server=new CompanionControlServer(IPAddress.Loopback,0,line=>{lock(received)received.Add(line);return "OK "+line;})){
   var result=Pump(Task.Run(()=>{using(var client=new TcpClient("127.0.0.1",server.Port)){client.ReceiveTimeout=3000;using(var stream=client.GetStream())using(var reader=new StreamReader(stream)){var a=Encoding.ASCII.GetBytes("NE");stream.Write(a,0,a.Length);Thread.Sleep(30);a=Encoding.ASCII.GetBytes("XT\r\nPREV\n");stream.Write(a,0,a.Length);return new[]{reader.ReadLine(),reader.ReadLine()};}}}));check(result.SequenceEqual(new[]{"OK NEXT","OK PREV"})&&received.SequenceEqual(new[]{"NEXT","PREV"}),"TCP ricompone pacchetti frammentati e comandi multipli LF/CRLF");
   result=Send(server.Port,new String('X',200),"GO");check(result[0].StartsWith("ERR")&&result[1]=="OK GO","linea TCP eccessiva viene scartata e la connessione resta utilizzabile");
  }
  string dir=Path.Combine(Path.GetTempPath(),"ndi-controls-"+Guid.NewGuid());Directory.CreateDirectory(dir);
  try{
   CheckMovedLibraryClose(dir,check);
   foreach(bool pinWindow in new[]{false,true})foreach(bool dirty in new[]{false,true})CheckWindowClose(dir,pinWindow,dirty,check);
   string a=Path.Combine(dir,"zeta.png"),b=Path.Combine(dir,"alfa.png"),c=Path.Combine(dir,"beta.png");foreach(string file in new[]{a,b,c})using(var image=new Bitmap(8,8)){using(var g=Graphics.FromImage(image))g.Clear(Color.Coral);image.Save(file);}
   using(var browser=new LibraryBrowser()){var handle=browser.Handle;var list=browser.Controls.OfType<ListView>().Single();var h=list.Handle;browser.SetNumbers(new Dictionary<string,string>{{a,"10"},{b,"2"},{c,"001"}});browser.SetFiles(new List<string>{a,b,c});browser.SetPreferences(true,128);browser.SelectPaths(new[]{b});check(browser.NavigateKey(Keys.Right)&&browser.SelectedPath==c,"freccia destra percorre tutte le miniature in ordine lineare");check(browser.NavigateKey(Keys.Right)&&browser.SelectedPath==c,"ultima miniatura non ricomincia dalla prima");browser.NavigateKey(Keys.Left);check(browser.SelectedPath==b,"freccia sinistra torna alla miniatura precedente");browser.SortByColumn(1);check(browser.PathsInView.SequenceEqual(new[]{c,b,a}),"ordinamento numerico considera 1, 2 e 10");browser.SortByColumn(1);check(browser.PathsInView.SequenceEqual(new[]{a,b,c}),"secondo clic inverte ordinamento numerico");browser.SortByColumn(0);check(browser.PathsInView.SequenceEqual(new[]{b,c,a})&&browser.SelectedPath==b,"ordinamento nome conserva la selezione");browser.RestoreManualOrder();check(browser.PathsInView.SequenceEqual(new[]{a,b,c})&&!browser.Sorted,"ordine manuale ripristina la playlist originale");browser.SortByColumn(2);check(browser.PathsInView.Last()==b,"ordinamento Stato usa lo stato selezionato al momento del clic");browser.SortByColumn(3);check(browser.PathsInView.SequenceEqual(new[]{b,c,a}),"ordinamento Percorso segue il percorso completo");browser.SetNumbers(new Dictionary<string,string>{{a,"10"},{b,"2"}});browser.SortByColumn(1);check(browser.PathsInView.SequenceEqual(new[]{b,a,c}),"file senza numero restano in fondo");browser.SortByColumn(1);check(browser.PathsInView.SequenceEqual(new[]{a,b,c}),"file senza numero restano in fondo anche in ordine decrescente");browser.RestoreManualOrder();
    var grid=Enumerable.Range(0,9).Select(i=>Path.Combine(dir,"grid-"+i+".png")).ToList();browser.Size=new Size(350,400);browser.SetPreferences(true,64);browser.SetFiles(grid);int edge=-1;for(int i=0;i<8;i++)if(list.GetItemRect(i+1).Top>list.GetItemRect(i).Top){edge=i;break;}check(edge>=0,"griglia test dispone miniature su più righe");browser.SelectPaths(new[]{grid[edge]});var message=Message.Create(list.Handle,0x100,(IntPtr)Keys.Right,IntPtr.Zero);var arguments=new object[]{message,Keys.Right};bool handled=(bool)list.GetType().GetMethod("ProcessCmdKey",Flags).Invoke(list,arguments);check(handled&&browser.SelectedPath==grid[edge+1],"tasto destro reale passa dall'ultima colonna alla riga successiva");arguments=new object[]{message,Keys.Left};handled=(bool)list.GetType().GetMethod("ProcessCmdKey",Flags).Invoke(list,arguments);check(handled&&browser.SelectedPath==grid[edge],"tasto sinistro reale passa alla riga precedente");}
   var data=new Settings{Root=dir,OutputWidth=16,OutputHeight=16,OutputFps=50};var first=ProjectStore.AddBlock(data,"Uno");var second=ProjectStore.AddBlock(data,"Due");ProjectStore.AddFiles(first,new[]{a,b,c});ProjectStore.AddFiles(second,new[]{a,c});ProjectStore.Normalize(data);first.Numbers[a]="1";first.Numbers[b]="2";first.Numbers[c]="10";second.Numbers[a]="12";second.Numbers[c]="1";data.ActiveBlockId=first.Id;
   using(var reserved=new TcpListenerScope()){data.Companion.ControlPort=reserved.Port;}data.Companion.ControlEnabled=true;data.Companion.ControlAddress="127.0.0.1";string prefs=Path.Combine(dir,"prefs.json");File.WriteAllText(prefs,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(data));
   using(var window=new MainWindow(prefs)){window.ShowInTaskbar=false;window.StartPosition=FormStartPosition.Manual;window.Location=new Point(-3000,-3000);window.Show();Application.DoEvents();((CheckBox)Get(window,"swap")).Checked=false;var browser=(LibraryBrowser)Get(window,"files");var pgm=new Playout(new Sender(),16,16,50);Put(window,"output",pgm);Put(window,"outW",16);Put(window,"outH",16);Put(window,"activeProgramFps",50);pgm.Cue(Renderer.Render(a,16,16,new Placement()),0,a);Wait(()=>pgm.ReadOnAirStatus().Paths.Contains(a));var listener=(CompanionControlServer)Get(window,"controlServer");int port=listener.Port;check(Send(port,"VIDEO_STATUS")[0]=="OK VIDEO_STATUS none ?","stato video TCP distingue immagine in Program");check(Send(port,"RESTART")[0].StartsWith("ERR"),"restart senza video restituisce errore");
    var pin=(CheckBox)Get(window,"alwaysOnTop");
    using(var other=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-3000,-3000)}){
     other.Show();other.Activate();
     check(Send(port,"ALWAYS_ON_TOP_ON")[0]=="OK ALWAYS_ON_TOP_ON"&&pin.Checked&&window.TopMost&&IsAbove(window,other),"Companion porta davanti la finestra in secondo piano");
     foreach(var previous in new[]{FormWindowState.Normal,FormWindowState.Maximized}){
      window.WindowState=previous;window.WindowState=FormWindowState.Minimized;
      check(Send(port,"ALWAYS_ON_TOP_ON")[0]=="OK ALWAYS_ON_TOP_ON"&&window.TopMost&&window.WindowState==previous,"richiamo ripetuto ripristina la finestra "+previous);
     }
     check(Send(port,"ALWAYS_ON_TOP_OFF")[0]=="OK ALWAYS_ON_TOP_OFF"&&!pin.Checked&&!window.TopMost,"Companion disattiva la casella primo piano");
     window.WindowState=FormWindowState.Normal;
    }
    check(Send(port,"CONTROL_STATUS")[0]=="OK CONTROL_STATUS 1 1 0","TAKE disponibile con Preview valida e Program attivo");
    var previewStream=new Playout(new Sender(),16,16,50);Put(window,"previewOutput",previewStream);Put(window,"previewW",16);Put(window,"previewH",16);Put(window,"previewFps",50);
    check(Send(port,"CONTROL_STATUS")[0]=="OK CONTROL_STATUS 1 1 1","stato NDI riporta anche Preview attivo");check(Send(port,"NDI_PREVIEW_START")[0]=="OK NDI_PREVIEW_START"&&Object.ReferenceEquals(Get(window,"previewOutput"),previewStream),"avvio Preview idempotente conserva il flusso");
    check(Send(port,"NDI_PREVIEW_TOGGLE","CONTROL_STATUS","NDI_PREVIEW_STOP").SequenceEqual(new[]{"OK NDI_PREVIEW_TOGGLE","OK CONTROL_STATUS 1 1 0","OK NDI_PREVIEW_STOP"})&&Object.ReferenceEquals(Get(window,"output"),pgm),"toggle e arresto Preview lasciano Program attivo");
    var previewName=(TextBox)Get(window,"previewChannelName");string savedPreviewName=previewName.Text;previewName.Text=((TextBox)Get(window,"channelName")).Text;
    check(Send(port,"NDI_PREVIEW_START","NDI_PREVIEW_TOGGLE").All(reply=>reply.StartsWith("ERR "))&&Get(window,"previewOutput")==null&&Object.ReferenceEquals(Get(window,"output"),pgm),"avvio e toggle Preview con nome Program rifiutati senza alterare flussi");previewName.Text=savedPreviewName;
    Send(port,"DIGIT 9");check(Send(port,"CONTROL_STATUS")[0]=="OK CONTROL_STATUS 1 0 0","numero non confermato disabilita feedback TAKE");Send(port,"CANCEL");
    check(Send(port,"NDI_START")[0]=="OK NDI_START"&&Object.ReferenceEquals(Get(window,"output"),pgm),"avvio NDI idempotente conserva Program");
    check(Send(port,"PLAY_PAUSE")[0]=="ERR Nessun video in onda","toggle senza video restituisce errore");
    var controlStatus=(Label)Get(window,"controlStatus");check(controlStatus.Text.Contains("senza autenticazione")&&controlStatus.Text.Contains("rete protetta"),"avviso TCP visibile anche all'avvio con configurazione salvata");
    var focus=(TextBox)Get(window,"search");focus.Focus();var replies=Send(port,"NEXT");check(replies[0]=="OK NEXT"&&browser.SelectedPath==b&&pgm.ReadOnAirStatus().Paths.SequenceEqual(new[]{a}),"NEXT TCP prepara solo Preview senza alterare Program");check(focus.Focused,"comandi TCP funzionano senza focus sulla libreria e non lo spostano");
    check(Send(port,"SELECT 10")[0]=="OK SELECT 10"&&browser.SelectedPath==c,"SELECT TCP richiama numero nel blocco attivo");check(Send(port,"GO")[0]=="OK GO","GO TCP accetta selezione valida");Wait(()=>pgm.ReadOnAirStatus().Paths.SequenceEqual(new[]{c}));
    replies=Send(port,"SELECT 999","GO");check(replies.All(x=>x.StartsWith("ERR"))&&pgm.ReadOnAirStatus().Paths.SequenceEqual(new[]{c}),"numero assente blocca GO evitando invio di selezione precedente");Send(port,"CANCEL");
    replies=Send(port,"NEXT_BLOCK");check(replies[0]=="OK BLOCK Due"&&browser.SelectedPath==a&&pgm.ReadOnAirStatus().Paths.SequenceEqual(new[]{c}),"cambio blocco TCP seleziona primo file senza cambiare Program");
    replies=Send(port,"DIGIT 1","DIGIT 2");check(replies.Last()=="OK NUMBER 12"&&browser.SelectedPath==a,"tastierino Companion compone numero separato dalla selezione");check(Send(port,"GO")[0].StartsWith("ERR"),"GO non invia se il numero composto non è confermato");replies=Send(port,"ENTER","GO");check(replies[0]=="OK SELECT 12"&&replies[1]=="OK GO","ENTER seleziona e GO invia con numerazione indipendente per blocco");Wait(()=>pgm.ReadOnAirStatus().Paths.SequenceEqual(new[]{a}));
    replies=Send(port,"DIGIT 9","DIGIT 8","BACKSPACE","CANCEL");check(replies[2]=="OK NUMBER 9"&&replies[3]=="OK CANCEL","BACKSPACE e CANCEL correggono il numero remoto");
    ((NumericUpDown)Get(window,"escClearFade")).Value=1200;check(Send(port,"CLEAR_FADE")[0]=="OK CLEAR_FADE"&&pgm.Clearing,"CLEAR_FADE TCP usa la dissolvenza dedicata anche con cambio foto in cut");check(Send(port,"CLEAR_CUT")[0]=="OK CLEAR_CUT","CLEAR_CUT interrompe immediatamente la dissolvenza");Wait(()=>pgm.ReadOnAirStatus().Paths.Length==0);check(browser.SelectedPath==a&&Get(window,"output")!=null,"clear remoto lascia Preview e canale NDI invariati");
    replies=Send(port,"PREV_BLOCK","PREV_BLOCK");check(replies[0]=="OK BLOCK Uno"&&replies[1].StartsWith("ERR"),"PREV_BLOCK torna al precedente e si ferma al primo blocco");
    var timed=new Timed();pgm.CueSource(timed,timed.ReadFrame(),0,"movie.mov");Wait(()=>pgm.ReadSentPlayback()!=null);Send(port,"NEXT");Call(window,"UpdateProgramCountdown");check(((Control)Get(window,"programCountdown")).Text.Contains("Al prossimo loop: 00:15.0"),"countdown segue Program anche dopo cambio selezione in Preview");
    var current=(Settings)Get(window,"settings");check(current.Blocks[0].Files.SequenceEqual(new[]{a,b,c}),"navigazione e richiami non riscrivono playlist");string project=Path.Combine(dir,"show.ndiproj");ProjectStore.Write(project,current);var loaded=ProjectStore.Read(project);check(loaded.Companion.ControlEnabled&&loaded.Companion.ControlPort==port&&loaded.Companion.Copy().ControlAddress=="127.0.0.1","progetto e copia configurazione conservano ricezione TCP separata");check(Send(port,"NDI_STOP","CONTROL_STATUS","NDI_STOP").SequenceEqual(new[]{"OK NDI_STOP","OK CONTROL_STATUS 0 0 0","OK NDI_STOP"}),"arresto NDI idempotente e feedback aggiornato");
    current.Companion.ControlEnabled=false;Call(window,"ApplyCompanionControl");check(controlStatus.Text=="Comandi TCP: spenti","avviso TCP rimosso quando la ricezione viene disattivata");
   }
  }finally{Directory.Delete(dir,true);}
 }
 sealed class TcpListenerScope:IDisposable {readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);public int Port{get{return ((IPEndPoint)listener.LocalEndpoint).Port;}}public TcpListenerScope(){listener.Start();}public void Dispose(){listener.Stop();}}
}
