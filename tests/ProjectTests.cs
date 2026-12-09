// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using ImageNdi;

static class ProjectTests {
 public static string ProofPath;
 static object Get(object target,string field){return typeof(MainWindow).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);}
 static void Set(object target,string field,object value){typeof(MainWindow).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);}
 static object Call(object target,string method,params object[] args){return typeof(MainWindow).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,args);}
 [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)]
 static extern bool MoveWindow(IntPtr window,int x,int y,int width,int height,bool repaint);
 static void ResizeLayoutWindow(Form window,int width,int height){
  // Form.Size clamps even child forms to SystemInformation.MaxWindowTrackSize.
  // Resize the borderless child HWND directly so its normal Resize/Layout events run.
  if(!MoveWindow(window.Handle,0,0,width,height,true))
   throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
  Application.DoEvents();
  if(window.ClientSize!=new Size(width,height))throw new Exception("Dimensione client di prova inattesa: "+window.ClientSize);
 }
 static bool WaitForSentPhoto(Playout output, string path, long afterSequence){
  return SpinWait.SpinUntil(()=>{
   var sent = output.ReadOnAirStatus();
   return sent.Sequence > afterSequence && !sent.Transitioning &&
          sent.Paths.Length == 1 && sent.Paths[0] == path;
  }, 2000);
 }
 public static void Run(Action<bool,string> check){
  var placement=new WindowPreferences{MonitorLayout="same",Bounds=new System.Drawing.Rectangle(-1800,100,1400,800),Maximized=true};check(WindowPlacement.CanRestore(placement,"same")&&!WindowPlacement.CanRestore(placement,"changed"),"posizione finestra ripristinata solo con stessa configurazione monitor");check(!WindowPlacement.CanRestore(new WindowPreferences(),"same"),"vecchie preferenze finestra senza geometria mantengono apertura predefinita");check(WindowPlacement.VisibleBounds(placement.Bounds,new System.Drawing.Rectangle(-1920,0,1920,1080))==placement.Bounds,"coordinate negative su monitor secondario conservate");check(WindowPlacement.VisibleBounds(new System.Drawing.Rectangle(4000,3000,1600,900),new System.Drawing.Rectangle(0,0,1280,720))==new System.Drawing.Rectangle(0,0,1280,720),"posizione non visibile e dimensioni eccessive ricondotte allo schermo");
  string dir=Path.Combine(Path.GetTempPath(),"ndiplayer-project-test-"+Guid.NewGuid());Directory.CreateDirectory(dir);
  try{
   string assets=Path.Combine(dir,"assets");Directory.CreateDirectory(assets);var paths=new List<string>();for(int i=0;i<30;i++){string p=Path.Combine(assets,"Foto "+i.ToString("D2")+".png");using(var bmp=new Bitmap(8,8)){using(var g=Graphics.FromImage(bmp))g.Clear(Color.FromArgb(255,i+10,20,30));bmp.Save(p,System.Drawing.Imaging.ImageFormat.Png);}paths.Add(p);}
   var settings=new Settings{Root=assets,ChannelName="Regia Progetto",OutputWidth=128,OutputHeight=72,OutputFps=50,Dissolve=true,FadeMs=300};
   for(int b=0;b<5;b++){var block=ProjectStore.AddBlock(settings,"Blocco "+(b+1));ProjectStore.AddFiles(block,paths.Skip(b*6).Take(6));}
   check(settings.Blocks.Count==5&&settings.Blocks.All(b=>b.Files.Count==6),"30 foto organizzate in cinque blocchi da sei");
   var first=settings.Blocks[0];ProjectStore.AddFiles(first,new[]{paths[0],paths[6]});check(first.Files.Count==7&&settings.Blocks[1].Files.Contains(paths[6]),"foto condivisa fra blocchi senza duplicati nello stesso blocco");
   ProjectStore.MoveFiles(first,new[]{paths[0],paths[1]},paths[4]);check(first.Files[0]==paths[2]&&first.Files[2]==paths[0]&&first.Files[3]==paths[1],"riordino multiplo mantiene ordine relativo");
   check(ProjectStore.Visible(settings,paths,first.Id,"foto 06").SequenceEqual(new[]{paths[6]}),"ricerca case insensitive limitata al blocco");
   check(ProjectStore.Visible(settings,paths,null,"Foto 2").Count==10,"ricerca nell'intera libreria");
   settings.Images[paths[0]]=new Placement{X=100,Y=-20,Scale=.75};settings.ActiveBlockId=first.Id;string project=Path.Combine(dir,"show.ndiproj");ProjectStore.Write(project,settings);
   check(!File.ReadAllText(project).Contains(dir.Replace("\\","\\\\")),"progetto memorizza percorsi relativi e non duplica immagini");
   var restored=ProjectStore.Read(project);check(restored.Blocks.Count==5&&restored.Blocks[0].Files.SequenceEqual(first.Files)&&restored.Images[paths[0]].X==100&&restored.ChannelName=="Regia Progetto"&&restored.OutputWidth==128,"salva/carica conserva blocchi ordine trasformazioni e formato");
   string moved=Path.Combine(dir,"postazione2");Directory.CreateDirectory(moved);string movedProject=Path.Combine(moved,"show.ndiproj");File.Copy(project,movedProject);var portable=ProjectStore.Read(movedProject);check(portable.Root==Path.Combine(moved,"assets")&&portable.Blocks[0].Files.All(p=>p.StartsWith(moved,StringComparison.OrdinalIgnoreCase)),"progetto copiato risolve immagini rispetto alla nuova cartella");
   ProjectStore.Write(project,restored);check(File.Exists(project+".bak"),"salvataggio sostitutivo conserva backup precedente");
   string relocated=Path.Combine(dir,"altro");ProjectStore.Relocate(restored,relocated);check(restored.Root==relocated&&restored.Images.ContainsKey(Path.Combine(relocated,"Foto 00.png"))&&restored.Blocks[1].Files[0]==Path.Combine(relocated,"Foto 06.png"),"ricollegamento cartella aggiorna playlist e posizioni insieme");
   var copies=ProjectStore.Read(project);copies.VideoCues[paths[0]]=new VideoCue{InSeconds=1,OutSeconds=3,AutoStart=false};
   copies.AudioGains[paths[0]]=-6;copies.VideoSpeeds[paths[0]]=2;
   string copy=ProjectStore.CopyAsset(copies,paths[0]);var copyBlock=copies.Blocks[0];
   check(copyBlock.Files.IndexOf(copy)==copyBlock.Files.IndexOf(paths[0])+1&&ProjectStore.SourcePath(copies,copy)==paths[0]&&!copyBlock.Numbers.ContainsKey(copy),"copia nello stesso blocco con sorgente condivisa e numero libero");
   copies.Images[copy].Scale=.5;copies.VideoCues[copy].InSeconds=2;
   check(copies.Images[paths[0]].Scale==.75&&copies.VideoCues[paths[0]].InSeconds==1&&copies.AudioGains[copy]==-6&&copies.VideoSpeeds[copy]==2,"copia inizializza regolazioni indipendenti");
   string copyProject=Path.Combine(dir,"copies.ndiproj");ProjectStore.Write(copyProject,copies);
   copies=ProjectStore.Read(copyProject);ProjectStore.Relocate(copies,relocated);
   check(copies.Blocks[0].Files.Contains(copy)&&copies.Images[copy].Scale==.5&&copies.VideoCues[copy].InSeconds==2&&ProjectStore.SourcePath(copies,copy)==Path.Combine(relocated,"Foto 00.png"),"copia conserva identità e regolazioni dopo salvataggio e ricollegamento");
   string bad=Path.Combine(dir,"bad.ndiproj");File.WriteAllText(bad,"{\"Version\":99,\"Data\":{}}");bool rejected=false;try{ProjectStore.Read(bad);}catch(InvalidDataException){rejected=true;}check(rejected,"versione progetto sconosciuta rifiutata");
   using(var browser=new LibraryBrowser()){
    browser.Size=new Size(520,500);var handle=browser.Handle;browser.SetPreferences(false,128);browser.SetFiles(paths.Take(3).ToList());browser.SelectPaths(new[]{paths[1],paths[2]});browser.SetOnAir(new OnAirStatus{Paths=new[]{paths[0]}});
    check(browser.SelectedPaths.Count==2&&browser.IndicatorsFor(paths[0])=="IN ONDA"&&browser.IndicatorsFor(paths[1])=="SELEZIONATA","indicatori distinguono selezione multipla e immagine in onda");
    browser.SelectPaths(new[]{paths[0]});check(browser.IndicatorsFor(paths[0]).Contains("SELEZIONATA")&&browser.IndicatorsFor(paths[0]).Contains("IN ONDA"),"stessa immagine può essere selezionata e in onda");
    browser.SelectPaths(new[]{paths[1]});int changes=0;browser.SelectionChanged+=delegate{changes++;};
    var listView=browser.Controls.OfType<BrowserListView>().Single();
    var invalidated=new List<Rectangle>();listView.Invalidated+=delegate(object sender,InvalidateEventArgs e){invalidated.Add(e.InvalidRect);};
    browser.RefreshIndicators(paths[1]);check(invalidated.Count==1&&invalidated[0].Height<listView.ClientSize.Height,"modifica asset ridisegna solo la sua riga");
    invalidated.Clear();browser.SelectPath(paths[2]);check(!invalidated.Any(r=>r.Contains(listView.ClientRectangle)),"cambio selezione non invalida tutta la libreria");browser.SelectPath(paths[1]);changes=0;
    invalidated.Clear();browser.SetOnAir(new OnAirStatus{Paths=new[]{paths[0],paths[1]},Transitioning=true});check(invalidated.Count==2&&invalidated.All(r=>r.Height<listView.ClientSize.Height)&&browser.IndicatorsFor(paths[0]).Contains("IN DISSOLVENZA")&&browser.IndicatorsFor(paths[1]).Contains("IN DISSOLVENZA"),"inizio dissolvenza ridisegna solo le righe coinvolte");
    invalidated.Clear();browser.SetOnAir(new OnAirStatus{Paths=new[]{paths[1]}});check(invalidated.Count==2&&invalidated.All(r=>r.Height<listView.ClientSize.Height)&&!browser.IndicatorsFor(paths[0]).Contains("ONDA")&&browser.IndicatorsFor(paths[1]).Contains("IN ONDA"),"fine dissolvenza ridisegna solo le righe coinvolte");
    invalidated.Clear();browser.SetOnAir(new OnAirStatus{Paths=new[]{paths[1]}});check(invalidated.Count==0,"stato Program invariato non ridisegna la libreria");browser.SetOnAir(new OnAirStatus{Paths=new[]{paths[0]}});
    check(browser.NavigateKey(Keys.Control|Keys.A)&&browser.SelectedPaths.Count==3&&browser.SelectedPath==paths[1]&&changes==0,"Ctrl+A seleziona la vista senza cambiare Preview");
    check(listView.BeforeLeftClick(new Point(20,350))&&browser.SelectedPaths.SequenceEqual(new[]{paths[1]})&&changes==0,"clic fuori riduce alla selezione precedente senza cambiare Preview");
    check(!listView.BeforeLeftClick(new Point(20,350)),"secondo clic fuori delega la deselezione alla ListView");
    if(ProofPath!=null){using(var proof=new Bitmap(1040,500)){using(var g=Graphics.FromImage(proof)){
     using(var detail=new Bitmap(520,500)){browser.DrawToBitmap(detail,new Rectangle(0,0,520,500));g.DrawImageUnscaled(detail,0,0);}
     browser.SetPreferences(true,128);ListView native=null;foreach(Control child in browser.Controls)if(child is ListView)native=(ListView)child;var firstItem=native.Items[0];var deadline=DateTime.UtcNow.AddSeconds(3);while(native.Items[0].ImageIndex==0&&DateTime.UtcNow<deadline){Application.DoEvents();Thread.Sleep(10);}
     using(var thumb=new Bitmap(520,500)){browser.DrawToBitmap(thumb,new Rectangle(0,0,520,500));g.DrawImageUnscaled(thumb,520,0);}
    }proof.Save(ProofPath,System.Drawing.Imaging.ImageFormat.Png);}}
    browser.SetFiles(new List<string>{paths[1]});check(browser.IndicatorsFor(paths[0])=="IN ONDA","filtrare la libreria non cancella stato in onda");
    browser.SetOnAir(new OnAirStatus{Paths=new[]{paths[0],paths[1]},Transitioning=true});check(browser.IndicatorsFor(paths[0])=="IN DISSOLVENZA"&&browser.IndicatorsFor(paths[1]).Contains("IN DISSOLVENZA"),"due indicatori durante dissolvenza");
    browser.SetOnAir(new OnAirStatus());check(!browser.IndicatorsFor(paths[0]).Contains("ONDA"),"clear rimuove indicatori di programma");
   }
   var probe=new Probe();using(var output=new Playout(probe,128,72,50)){
    byte[] red=new byte[128*72*4];red[3]=255;output.Cue(red,0,paths[0]);check(SpinWait.SpinUntil(()=>output.ReadOnAirStatus().Paths.Contains(paths[0]),2000),"indicatore segue primo frame inviato");
    output.Cue(red,.5,paths[1]);check(SpinWait.SpinUntil(()=>output.ReadOnAirStatus().Paths.Length==2,2000),"fade pubblica entrambi i contributi");
    output.Cue(red,.5,paths[2]);check(SpinWait.SpinUntil(()=>output.ReadOnAirStatus().Paths.Length==3,2000),"fade interrotta mantiene tutti i contributi visibili");
    check(SpinWait.SpinUntil(()=>{var s=output.ReadOnAirStatus();return !s.Transitioning&&s.Paths.SequenceEqual(new[]{paths[2]});},2000),"fine fade lascia solo immagine destinazione");
    output.Cue(new byte[red.Length],.1);check(SpinWait.SpinUntil(()=>!output.ReadOnAirStatus().Transitioning&&output.ReadOnAirStatus().Paths.Length==0,2000),"clear fade elimina indicatori dopo il frame trasparente");
   }
   string prefs=Path.Combine(dir,"prefs.json");File.WriteAllText(prefs,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(settings));
   using(var window=new MainWindow(prefs)){
    var browser=(LibraryBrowser)Get(window,"files");var handle=browser.Handle;foreach(Control child in browser.Controls)if(child is ListView){var native=child.Handle;}Call(window,"Scan");
    var libraryMenu=(ToolStripMenuItem)window.MainMenuStrip.Items["LibraryMenu"];
    var favorite=libraryMenu.DropDownItems.Cast<ToolStripItem>().Single(item=>item.Text=="Aggiungi cartella corrente ai preferiti");
    favorite.PerformClick();favorite.PerformClick();
    check(favorite.Enabled&&((WindowPreferences)Get(window,"windowPreferences")).FavoriteFolders.SequenceEqual(new[]{assets}),"preferiti di Libreria aggiunge la cartella senza duplicati");
    var dot=(Label)Get(window,"folderNotification");string incoming=Path.Combine(assets,"nuova.png");
    File.Copy(paths[0],incoming);File.AppendAllText(paths[1],"modifica");File.WriteAllText(Path.Combine(assets,"ignorato.txt"),"test");
    check(SpinWait.SpinUntil(()=>{Call(window,"UpdateFolderNotification");return dot.AccessibleDescription=="2 file da aggiornare";},4000)&&!((List<string>)Get(window,"catalog")).Contains(incoming),"watcher conta aggiunte e modifiche senza aggiornare il catalogo");
    ((ToolStripMenuItem)window.MainMenuStrip.Items["LibraryMenu"]).DropDownItems[1].PerformClick();
    check(dot.AccessibleDescription=="0 file da aggiornare"&&((List<string>)Get(window,"catalog")).Contains(incoming),"Aggiorna acquisisce i file e azzera il conteggio");
    string nested=Directory.CreateDirectory(Path.Combine(assets,"sottocartella")).FullName;
    string nestedMedia=Path.Combine(nested,"nested.png");File.Copy(paths[0],nestedMedia);
    Call(window,"Scan");var blocks=(ListBox)Get(window,"blockList");blocks.SelectedIndex=1;
    check(blocks.SelectedItem.ToString()=="Cartella corrente (31)"&&browser.Count==31&&!browser.PathsInView.Contains(nestedMedia),"Cartella corrente conta e mostra solo i media direttamente nella cartella");
    using(var menu=new ContextMenuStrip()){
     Call(window,"BuildImageMenu",new LibraryContextEventArgs(menu,new[]{paths[0]},paths[0]));
     menu.Items["CopyAsset"].PerformClick();
     string key=browser.SelectedPath;
     check(browser.Count==32&&blocks.SelectedItem.ToString()=="Cartella corrente (32)"&&key!=paths[0]&&ProjectStore.SourcePath((Settings)Get(window,"settings"),key)==paths[0],"Crea copia mostra e seleziona la copia in Cartella corrente");
    }
    blocks.SelectedIndex=0;check(browser.PathsInView.Contains(nestedMedia),"Tutta la libreria include ancora le sottocartelle");
    var probe2=new Probe();var output=new Playout(probe2,128,72,50);try{
     Set(window,"outW",128);Set(window,"outH",72);Set(window,"output",output);output.Cue(new byte[128*72*4],0,paths[0]);check(SpinWait.SpinUntil(()=>output.ReadOnAirStatus().Paths.Contains(paths[0]),2000),"prova integrazione ha una foto già in onda");
     var list=(ListBox)Get(window,"blockList");list.SelectedIndex=3;((TextBox)Get(window,"search")).Text="Foto 07";
     check(output.ReadOnAirStatus().Paths.SequenceEqual(new[]{paths[0]})&&browser.Count==1&&browser.SelectedPath==paths[7],"cambio blocco e ricerca aggiornano preview senza cambiare programma");
     check(((CheckBox)Get(window,"swap")).Checked,"swap attivo per impostazione predefinita");
     check((bool)Call(window,"Cue",false)&&output.TargetPath==paths[7]&&browser.SelectedPath==paths[0]&&((TextBox)Get(window,"search")).Text=="","swap invia la selezione e recupera il precedente Program fuori dal filtro");
     check((bool)Call(window,"Cue",false)&&output.TargetPath==paths[0]&&browser.SelectedPath==paths[7],"invii consecutivi scambiano i due media");
     ((CheckBox)Get(window,"swap")).Checked=false;check((bool)Call(window,"Cue",false)&&output.TargetPath==paths[7]&&browser.SelectedPath==paths[7],"swap disattivato conserva Preview");
     check(ProjectStore.Read(project).Swap,"swap predefinito salvato nel progetto");
     // Foto 00 era già in onda: prima del richiamo deve essere arrivata Foto 07.
     check(WaitForSentPhoto(output, paths[7], output.ReadOnAirStatus().Sequence),
           "Foto 07 è stata trasmessa prima del richiamo di Foto 00");
     long beforeRecall = output.ReadOnAirStatus().Sequence;
     output.Cue(new byte[128*72*4], 0, paths[0]);
     check(WaitForSentPhoto(output, paths[0], beforeRecall),
           "il richiamo di Foto 00 ha trasmesso un nuovo frame prima del cambio progetto");
     var loaded=ProjectStore.Read(project);loaded.OutputWidth=1920;loaded.OutputHeight=1080;loaded.ChannelName="Altro canale";Call(window,"ApplyProject",loaded,project);
     check(Object.ReferenceEquals(Get(window,"output"), output), "il cambio progetto conserva il sender Program");
     check(output.ReadOnAirStatus().Paths.SequenceEqual(new[]{paths[0]}), "il cambio progetto conserva Foto 00 in onda");
     check(loaded.OutputWidth == 1920 && loaded.OutputHeight == 1080, "il progetto caricato conserva il formato 1920x1080");
     check((int)typeof(MainWindow).GetProperty("FrameWidth",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window,null)==128,"preview usa dimensione attiva mentre formato nuovo è differito");
    }finally{Set(window,"output",null);output.Dispose();}
   }
   using(var desktop=new Panel{Size=new Size(1800,1000)})
   using(var responsive=new MainWindow(Path.Combine(dir,"responsive.json"))){
    responsive.TopLevel=false;
    responsive.FormBorderStyle=FormBorderStyle.None;
    desktop.Controls.Add(responsive);
    desktop.CreateControl();
    responsive.ShowInTaskbar=false;
    responsive.Size=responsive.MinimumSize;
    responsive.Show();
    ResizeLayoutWindow(responsive,1600,900);
    var operations=responsive.Controls.Find("OperationControls",true)[0];
    int wideHeight=operations.Height;
    var groups=operations.Controls.Cast<Control>().Where(c=>c is GroupBox).ToArray();
    check(responsive.Size==new Size(1600,900)&&groups.All(g=>g.Left>=0&&g.Right<=operations.ClientSize.Width&&g.Top>=0&&g.Bottom<=operations.ClientSize.Height),
          "barra comandi visibile alla dimensione ampia esplicita (finestra "+responsive.Size+", barra "+operations.ClientSize+")");
    ResizeLayoutWindow(responsive,1150,650);
    var transition=operations.Controls["TransitionGroup"];
    var pin=operations.Controls["AlwaysOnTop"];
    check(pin.Left>=transition.Right&&pin.Top>=transition.Top&&pin.Bottom<=transition.Bottom,"primo piano accanto a Transizioni alla larghezza minima");
    string layout=" (finestra "+responsive.Size+", barra "+operations.ClientSize+", altezza ampia "+wideHeight+")";
    check(operations.Height>wideHeight&&groups.All(g=>g.Left>=0&&g.Right<=operations.ClientSize.Width&&g.Top>=0&&g.Bottom<=operations.ClientSize.Height),
          "barra comandi si riordina senza nascondere gruppi alla dimensione minima"+layout);
    check(operations.Controls.Find("ServiceSummary",true).Length==0&&!((FlowLayoutPanel)operations).AutoScroll&&((Control)Get(responsive,"monitorSplit")).Dock==DockStyle.Fill,
          "footer rimosso e monitor adattabili senza barre di scorrimento");
    ResizeLayoutWindow(responsive,1600,900);
    check(operations.Height==wideHeight&&groups.All(g=>g.Right<=operations.ClientSize.Width&&g.Bottom<=operations.ClientSize.Height),
          "barra comandi torna compatta allargando la finestra");
    responsive.Hide();
   }
   string splitPrefs=Path.Combine(dir,"split-test.json");var savedWindow=new WindowPreferences{MonitorLayout=WindowPlacement.MonitorLayout(),Bounds=new System.Drawing.Rectangle(0,0,1400,850),LibrarySplitterDistance=410};File.WriteAllText(splitPrefs+".window.json",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(savedWindow));
   using(var window=new MainWindow(splitPrefs)){Call(window,"RestoreWindowPreferences");var split=(SplitContainer)Get(window,"librarySplit");check(split.SplitterDistance==410,"divisorio libreria ripristinato dalle preferenze locali");var pv=(Control)Get(window,"preview");var pgm=(Control)Get(window,"program");var monitors=(SplitContainer)Get(window,"monitorSplit");check(monitors.Orientation==Orientation.Horizontal&&pv.Parent.Parent==monitors.Panel1&&pgm.Parent.Parent.Parent==monitors.Panel2,"monitor verticali con Preview sopra e Program sotto");}
   savedWindow.LibrarySplitterDistance=100000;File.WriteAllText(splitPrefs+".window.json",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(savedWindow));using(var window=new MainWindow(splitPrefs)){Call(window,"RestoreWindowPreferences");var split=(SplitContainer)Get(window,"librarySplit");check(split.SplitterDistance<=split.ClientSize.Width-split.SplitterWidth-split.Panel2MinSize,"divisorio salvato fuori intervallo limitato allo spazio disponibile");}
   savedWindow.MonitorSplitterDistance=240;savedWindow.LibrarySplitterDistance=410;File.WriteAllText(splitPrefs+".window.json",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(savedWindow));using(var window=new MainWindow(splitPrefs)){Call(window,"RestoreWindowPreferences");check(((SplitContainer)Get(window,"monitorSplit")).SplitterDistance==240,"divisorio Preview Program ripristinato dalle preferenze locali");}
   string recentProject=Path.Combine(dir,"last.ndiproj");var recentData=new Settings{ChannelName="Progetto ultimo"};ProjectStore.AddBlock(recentData,"Blocco riaperto");ProjectStore.Write(recentProject,recentData);savedWindow.LastProjectPath=recentProject;File.WriteAllText(splitPrefs+".window.json",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(savedWindow));using(var window=new MainWindow(splitPrefs)){Call(window,"RestoreLastProject");check((string)Get(window,"projectPath")==recentProject&&((Settings)Get(window,"settings")).ChannelName=="Progetto ultimo"&&Get(window,"output")==null,"riavvio rilegge ultimo progetto dal disco senza avviare Program");}
   File.Delete(recentProject);File.WriteAllText(splitPrefs+".window.json",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(savedWindow));using(var window=new MainWindow(splitPrefs)){Call(window,"RestoreLastProject");check(((Label)Get(window,"status")).Text.Contains("non ricaricato")&&Get(window,"output")==null,"ultimo progetto mancante segnalato senza arrestare avvio");}
   using(var window=new MainWindow(Path.Combine(dir,"shell.json"))){var take=(Button)window.Controls.Find("TakeButton",true)[0];check(take.Text=="TAKE"&&take.FlatStyle==FlatStyle.Flat&&take.FlatAppearance.BorderSize==0&&take.ForeColor==Color.White&&take.BackColor==Color.FromArgb(190,0,0)&&take.Font.Bold,"TAKE rosso senza bordo con testo bianco in grassetto");var theme=(CheckBox)Get(window,"darkMode");theme.Checked=!theme.Checked;check(take.ForeColor==Color.White&&take.BackColor==Color.FromArgb(190,0,0),"TAKE conserva i colori cambiando tema");theme.Checked=!theme.Checked;var bar=window.Controls.Find("ProgramStateBar",true)[0];check(bar.Controls.OfType<Label>().Any(l=>l.Text=="IN ONDA:")&&((Label)Get(window,"onAirLabel")).Text=="nessun media","barra in onda senza ripetizioni anche a riposo");check(window.Controls.Find("SelectionActions",true)[0].Controls.OfType<Button>().Any(b=>b.Text=="CLEAR")&&((LibraryBrowser)Get(window,"files")).Toolbar.Controls.OfType<Button>().Any(b=>b.Text=="Rimuovi media"),"comandi CLEAR e media rinominati");check(((Label)Get(window,"onAirLabel")).Parent==bar&&window.Controls.Find("ProgramCountdownSummary",true).Length==0,"stato Program sempre nella barra dedicata");check(((Control)Get(window,"previewLamp")).Parent.Name=="PreviewFrameHeader"&&((Control)Get(window,"programLamp")).Parent.Name=="ProgramFrameHeader"&&((Control)Get(window,"start")).Parent.Name=="ProgramFrameHeader"&&((Control)Get(window,"previewStart")).Parent.Name=="PreviewFrameHeader","stati e comandi flussi sopra i rispettivi monitor");var loop=(CheckBox)Get(window,"videoLoop");check(loop.Parent.Name=="VideoCueControls"&&((Control)Get(window,"programCountdown")).Parent==((Control)Get(window,"program")).Parent,"Loop nel gruppo video e countdown nel monitor Program");check(window.Controls.Find("SettingsStorage",true)[0].Controls.Find("OutputWidth",true).Length==1,"formato video raccolto nelle impostazioni e non nella toolbar");Call(window,"ShowSettingsWindow");var dialog=(Form)Get(window,"settingsWindow");check(dialog.Visible&&dialog.Controls.Find("OutputWidth",true).Length==1&&Get(window,"output")==null,"finestra impostazioni separata senza avviare Program");dialog.Close();check(window.Controls.Find("SettingsStorage",true)[0].Controls.Find("OutputWidth",true).Length==1,"chiusura impostazioni conserva controlli e valori");}
   string windowPrefs=Path.Combine(dir,"window-test.json");
   using(var window=new MainWindow(windowPrefs)){
    var menu=(ToolStripMenuItem)window.MainMenuStrip.Items["SettingsMenu"];
    var toggle=(CheckBox)window.Controls.Find("AlwaysOnTop",true).Single();
    check(menu.DropDownItems["AlwaysOnTop"]==null&&toggle.Parent.Name=="OperationControls","primo piano nella barra operativa");
    toggle.Checked=true;
    check(window.TopMost&&toggle.Checked,"la casella mantiene la finestra in primo piano");
    Call(window,"ApplyProject",new Settings(),null);
    check(window.TopMost&&toggle.Checked,"aprire o creare progetto mantiene preferenza finestra");
    menu.DropDownItems[0].PerformClick();
    var dialog=(Form)Get(window,"settingsWindow");
    check(dialog.Visible,"la voce di menu apre la finestra delle impostazioni");
    dialog.Close();
    CheckCompactSearch(window,check);
   }
   using(var window=new MainWindow(windowPrefs)){
    var toggle=(CheckBox)window.Controls.Find("AlwaysOnTop",true).Single();
    check(window.TopMost&&toggle.Checked,"preferenza primo piano ripristinata al riavvio");
    toggle.Checked=false;check(!window.TopMost&&!toggle.Checked,"la casella disattiva il primo piano");
   }
  }finally{Directory.Delete(dir,true);}
 }
 static void CheckCompactSearch(MainWindow window,Action<bool,string> check){
  window.ShowInTaskbar=false;
  window.StartPosition=FormStartPosition.Manual;
  window.Location=new Point(-3000,-3000);
  window.Show();
  var tools=window.Controls.Find("BlockCommands",true)[0];
  var find=window.Controls.Find("LibrarySearch",true)[0];
  var split=(SplitContainer)Get(window,"librarySplit");
  foreach(int width in new[]{350,640}){
   split.SplitterDistance=width;
   Application.DoEvents();
   check(tools.Controls.Cast<Control>().All(button=>button.Bottom<=tools.Height)&&
    find.Top<=tools.Top+tools.Controls.Cast<Control>().Max(button=>button.Bottom)+4&&find.Top>=tools.Bottom,
    "Cerca subito sotto tutti i pulsanti dei blocchi a larghezza "+width);
  }
 }
 sealed class Probe:IVideoSender {public void Send(byte[] frame,int w,int h,int fps){Thread.Sleep(10);}public void Dispose(){}}
}
