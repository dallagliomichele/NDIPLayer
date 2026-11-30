// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ImageNdi {
public class WindowPreferences {public List<string> FavoriteFolders {get;set;}public bool AlwaysOnTop {get;set;} public bool DarkMode {get;set;} public string MonitorLayout {get;set;} public Rectangle Bounds {get;set;} public bool Maximized {get;set;} public int LibrarySplitterDistance {get;set;} public int MonitorSplitterDistance {get;set;} public string LastProjectPath {get;set;}}
public class Settings {public int LibraryPaneWidth {get;set;} public int BlockPaneHeight {get;set;} public int PreviewPaneHeight {get;set;} public Dictionary<string,AssetCopy> AssetCopies {get;set;}public CountdownSettings Countdown {get;set;} public AudioConfiguration Audio {get;set;} public Dictionary<string,double> AudioGains {get;set;} public Dictionary<string,double> VideoSpeeds {get;set;} public Dictionary<string,VideoCue> VideoCues {get;set;} public string Root {get;set;} public Dictionary<string,Placement> Images {get;set;} public Dictionary<string,string> ImageNumbers {get;set;} public int? NumberingVersion {get;set;} public bool Thumbnails {get;set;} public int ThumbnailSize {get;set;} public string ChannelName {get;set;} public string PreviewChannelName {get;set;} public List<PlaylistBlock> Blocks {get;set;} public string ActiveBlockId {get;set;} public int OutputWidth {get;set;} public int OutputHeight {get;set;} public int OutputFps {get;set;} public bool Swap {get;set;} public bool Dissolve {get;set;} public int FadeMs {get;set;} public int EscClearMs {get;set;} public CompanionSettings Companion {get;set;} public Settings(){Swap=true;AssetCopies=new Dictionary<string,AssetCopy>(StringComparer.OrdinalIgnoreCase);Countdown=new CountdownSettings();Audio=new AudioConfiguration();AudioGains=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);VideoSpeeds=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);VideoCues=new Dictionary<string,VideoCue>(StringComparer.OrdinalIgnoreCase);Images=new Dictionary<string,Placement>(StringComparer.OrdinalIgnoreCase);ImageNumbers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);ThumbnailSize=128;ChannelName=NdiChannel.DefaultName;Blocks=new List<PlaylistBlock>();OutputWidth=1920;OutputHeight=1080;OutputFps=50;FadeMs=500;EscClearMs=500;Companion=new CompanionSettings();}}
public partial class MainWindow:Form {
 LibraryBrowser files=new LibraryBrowser(); PreviewCanvas preview=new PreviewCanvas{InteractionEnabled=true,Footer="Trascina: posizione · Rotellina: scala · TAKE per applicare",BorderColor=Color.Black}; PreviewCanvas program=new PreviewCanvas{Heading="PROGRAMMA · NDI arrestato",Footer="Nessuna trasmissione",BorderColor=Color.Black}; Label status=new Label();
 NumericUpDown scale=Number(1,1000000,100), x=Number(-8192,16384,960), y=Number(-8192,16384,540), fade=Number(0,10000,500); CommittedNumericUpDown width=Number(16,3840,1920), height=Number(16,2160,1080), fps=Number(1,60,50);
 CheckBox swap=new CheckBox{Name="SwapProgramPreview",Text="Swap Program / Preview",AutoSize=true}; CheckBox dissolve=new CheckBox{Text="Dissolvenza",AutoSize=true}; Button start=new Button{Text="Avvia flusso NDI",AutoSize=true};
 TextBox channelName=new TextBox{Name="NdiChannelName",Width=210,MaxLength=128};
 readonly ToolStripMenuItem alwaysOnTop=new ToolStripMenuItem("Sempre in primo piano"){Name="AlwaysOnTop",CheckOnClick=true};
 Settings settings=new Settings(); string selected; byte[] pending; bool loading; Playout output; int outW,outH; long programSequence; readonly string state;
 bool pointerEditing;decimal dragCenterX,dragCenterY;
 Bitmap selectedSource;
 int activeProgramFps;
 public MainWindow():this(null){}
 public MainWindow(string preferencesPath){Renderer.Initialize();state=preferencesPath??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WatchoutImageNDI","settings.json");Text="NDIPlayer — "+AppVersion.Value;Width=1600;Height=900;MinimumSize=new Size(1150,650);
  x.Name="ImageCenterX";y.Name="ImageCenterY";scale.Name="ImageScale";preview.Name="SelectionPreview";program.Name="ProgramPreview";files.Name="ImageLibrary";width.Name="OutputWidth";height.Name="OutputHeight";x.DecimalPlaces=y.DecimalPlaces=scale.DecimalPlaces=1;
  try{if(File.Exists(state))settings=new JavaScriptSerializer{MaxJsonLength=16*1024*1024}.Deserialize<Settings>(File.ReadAllText(state));if(settings==null||settings.Images==null)settings=new Settings();}catch(Exception){status.Text="Preferenze non leggibili: ripristinate.";}
  try{ProjectStore.Normalize(settings);}catch{settings=new Settings();}
  try{if(File.Exists(state+".window.json"))windowPreferences=new JavaScriptSerializer().Deserialize<WindowPreferences>(File.ReadAllText(state+".window.json"));alwaysOnTop.Checked=windowPreferences!=null&&windowPreferences.AlwaysOnTop;}catch{alwaysOnTop.Checked=false;}
  TopMost=alwaysOnTop.Checked;
  alwaysOnTop.CheckedChanged+=delegate{TopMost=alwaysOnTop.Checked;SaveWindowPreferences();};
  width.Value=Math.Max(16,Math.Min(3840,settings.OutputWidth));height.Value=Math.Max(16,Math.Min(2160,settings.OutputHeight));fps.Value=Math.Max(1,Math.Min(60,settings.OutputFps));fade.Value=Math.Max(0,Math.Min(10000,settings.FadeMs));dissolve.Checked=settings.Dissolve;swap.Checked=settings.Swap;x.Value=width.Value/2;y.Value=height.Value/2;
  channelName.Text=String.IsNullOrWhiteSpace(settings.ChannelName)?NdiChannel.DefaultName:settings.ChannelName;
  channelName.TextChanged+=delegate{settings.ChannelName=channelName.Text;};channelName.Leave+=delegate{Save();};
  files.SourcePath=SourcePath;files.AssetTitle=AssetTitle;
  files.IsModified=AssetModified;files.SetPreferences(settings.Thumbnails,settings.ThumbnailSize);
  files.PreferencesChanged+=delegate{settings.Thumbnails=files.ThumbnailsEnabled;settings.ThumbnailSize=files.ThumbnailSize;Save();};
  var top=new FlowLayoutPanel{Dock=DockStyle.Top,Height=82,AutoScroll=true};Controls.Add(top);
  AddField(top,"Larghezza",width);AddField(top,"Altezza",height);AddField(top,"fps",fps);top.Controls.Add(start);start.Click+=delegate{Toggle();};
  var ndiLink=new LinkLabel{Text="NDI® · ndi.video",AutoSize=true};ndiLink.LinkClicked+=delegate{System.Diagnostics.Process.Start("https://ndi.video/");};top.Controls.Add(ndiLink);
  AddButton(top,"Info",delegate{MessageBox.Show("NDIPlayer "+AppVersion.Value+"\r\nNDI® is a registered trademark of Vizrt NDI AB.\r\nhttps://ndi.video/\r\nRuntime distribuito tramite il redistributable ufficiale, con licenza propria.\r\nAudio: NAudio 1.10.0 Ms-PL, licenza nella cartella audio.\r\nVideo: FFmpeg LGPLv3+, sorgenti e licenze nella cartella video.\r\nhttps://ffmpeg.org/","NDIPlayer — Informazioni");});
  var bottom=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=100};Controls.Add(bottom);AddField(bottom,"Scala %",scale);AddField(bottom,"Centro X px",x);AddField(bottom,"Centro Y px",y);bottom.Controls.Add(dissolve);AddField(bottom,"Cambio media ms",fade);AddField(bottom,"Clear Esc ms",escClearFade);
  AddButton(bottom,"TAKE",delegate{Cue(false);});AddButton(bottom,"CLEAR",delegate{Cue(true);});AddButton(bottom,"Reset posizione",delegate{ApplyPlacement(new Placement{Loop=videoLoop.Checked},true);});
  status.AutoSize=true;bottom.Controls.Add(status);
  var split=librarySplit=new SplitContainer{Width=1500,Dock=DockStyle.Fill,SplitterDistance=350,Panel1MinSize=350,SplitterWidth=10,BackColor=Color.Black};Controls.Add(split);split.BringToFront();files.Dock=DockStyle.Fill;split.Panel1.Controls.Add(files);
  monitorSplit=new SplitContainer{Width=1500,Height=650,Orientation=Orientation.Horizontal,Dock=DockStyle.Fill,SplitterDistance=270,Panel1MinSize=90,Panel2MinSize=130,SplitterWidth=10,BackColor=Color.Black};preview.Dock=DockStyle.Fill;program.Dock=DockStyle.Fill;monitorSplit.Panel1.Controls.Add(preview);monitorSplit.Panel2.Controls.Add(program);split.Panel2.Controls.Add(monitorSplit);
  files.SelectionChanged+=delegate{preview.CancelInteraction();StopSelectionVideo();ResetPreviewPlayback();selected=files.SelectedPath;if(selectedSource!=null){selectedSource.Dispose();selectedSource=null;}Placement p;if(selected==null||!settings.Images.TryGetValue(selected,out p))p=new Placement();string error=null;if(selected!=null)try{selectedSource=Renderer.LoadBitmap(SourcePath(selected));}catch(Exception e){error=e.Message;}ApplyPlacement(p,false);if(error!=null)status.Text=error;};
  files.ImageDoubleClicked+=delegate{Cue(false);};
  foreach(var n in new[]{scale,x,y})n.ValueChanged+=delegate{if(loading)return;ApplyPlacement(PlacementNow(),!pointerEditing);};
  foreach(var n in new[]{width,height})n.ValueChanged+=delegate{if(output==null){preview.CancelInteraction();Placement p;if(selected==null||!settings.Images.TryGetValue(selected,out p))p=new Placement();ApplyPlacement(p,false);}};
  preview.DragStarted+=delegate{pointerEditing=true;dragCenterX=x.Value;dragCenterY=y.Value;};
  preview.DragMoved+=delegate(object sender,PreviewDragEventArgs e){ApplyCenter(dragCenterX+(decimal)e.Delta.X,dragCenterY+(decimal)e.Delta.Y,scale.Value,false);};
  preview.DragCompleted+=delegate{pointerEditing=false;PrepareProgramVideo();Save();};
  preview.ImageDoubleClicked+=delegate{Cue(false);};
  preview.ZoomRequested+=delegate(object sender,PreviewZoomEventArgs e){decimal next=PlacementCoordinates.ZoomPercent(scale.Value,e.Delta,e.Fine);decimal ratio=next/scale.Value;ApplyCenter((decimal)e.Anchor.X+((x.Value-(decimal)e.Anchor.X)*ratio),(decimal)e.Anchor.Y+((y.Value-(decimal)e.Anchor.Y)*ratio),next,true);};
  InitializeCountdown();InitializeVideo(bottom);InitializeProjects(top,split.Panel1);
  InitializePreviewOutput(top);InitializeCompanion(top);InitializeAudio(top,bottom);InitializeShell(top,bottom);
  var wheelFilter=new PointerWheelFilter(this);Application.AddMessageFilter(wheelFilter);Disposed+=delegate{Application.RemoveMessageFilter(wheelFilter);};
  foreach(var n in new[]{width,height,fps,fade})n.ValueChanged+=delegate{if(!loadingProject)Save();};dissolve.CheckedChanged+=delegate{if(!loadingProject)Save();};swap.CheckedChanged+=delegate{if(!loadingProject)Save();};
  var timer=new Timer{Interval=100};timer.Tick+=delegate{UpdateFolderNotification();UpdateSelectionVideo();UpdateThumbnailActivity();UpdateProgram();UpdateProgramCountdown();UpdateAudio();CheckPreviewOutput();RefreshCompanionStatus();UpdateShellStatus();};timer.Start();
  FormClosing+=delegate(object sender,FormClosingEventArgs e){if(e.CloseReason==CloseReason.UserClosing&&MessageBox.Show(this,"Sei sicuro di voler chiudere NDIPlayer?","Chiudi NDIPlayer",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes){e.Cancel=true;return;}if(!ConfirmProjectChange()){e.Cancel=true;return;}SaveWindowPreferences();controlClosing=true;DiscardProgramPreroll();StopCompanionControl();timer.Stop();if(output!=null){output.StopTransparent();BindCompanion(null);output=null;}StopPreviewOutput();Save();};Disposed+=delegate{DisposeFolderTools();timer.Dispose();if(output!=null){output.StopTransparent();BindCompanion(null);output=null;}StopPreviewOutput();BindCompanion(null);companionTcp.Flush(2500);companionTcp.Dispose();if(selectedSource!=null){selectedSource.Dispose();selectedSource=null;}if(audio!=null){audio.Dispose();audio=null;}};
  Resize+=delegate{if(WindowState!=FormWindowState.Minimized)lastWindowState=WindowState;};Shown+=delegate{RestoreWindowPreferences();if(!RestoreLastProject())Scan();};
 }
 static CommittedNumericUpDown Number(int min,int max,int value){return new CommittedNumericUpDown{Minimum=min,Maximum=max,Value=value,Width=72};}
 static void AddField(Control parent,string label,Control field){parent.Controls.Add(new Label{Text=label,AutoSize=true,Margin=new Padding(6,8,0,0)});parent.Controls.Add(field);}
 static void AddButton(Control parent,string text,Action action){var b=new Button{Text=text,AutoSize=true};b.Click+=delegate{action();};parent.Controls.Add(b);}
 int FrameWidth {get{return output!=null?outW:previewOutput!=null?previewW:(int)width.Committed;}}
 int FrameHeight {get{return output!=null?outH:previewOutput!=null?previewH:(int)height.Committed;}}
 Placement PlacementNow(){var placement=PlacementCoordinates.FromCenter(x.Value,y.Value,FrameWidth,FrameHeight,(double)scale.Value/100);placement.Loop=videoLoop.Checked;return placement;}
 void ApplyCenter(decimal cx,decimal cy,decimal percent,bool persist){cx=Math.Max(x.Minimum,Math.Min(x.Maximum,cx));cy=Math.Max(y.Minimum,Math.Min(y.Maximum,cy));var placement=PlacementCoordinates.FromCenter(cx,cy,FrameWidth,FrameHeight,(double)percent/100);placement.Loop=videoLoop.Checked;ApplyPlacement(placement,persist);}
 void ApplyPlacement(Placement p,bool persist){var center=PlacementCoordinates.Center(p,FrameWidth,FrameHeight);loading=true;try{videoLoop.Checked=p.Loop;scale.Value=Math.Max(scale.Minimum,Math.Min(scale.Maximum,(decimal)p.Scale*100));x.Value=Math.Max(x.Minimum,Math.Min(x.Maximum,(decimal)center.X));y.Value=Math.Max(y.Minimum,Math.Min(y.Maximum,(decimal)center.Y));}finally{loading=false;}if(selected!=null&&(persist||pointerEditing||settings.Images.ContainsKey(selected)))settings.Images[selected]=PlacementNow();UpdateResetPlacementColor();RenderPreview();if(persist)Save();}
 void Scan(){folderName.Text=String.IsNullOrEmpty(settings.Root)?"Nessuna cartella":settings.Root;folderTooltip.SetToolTip(folderName,settings.Root);var warnings=new List<string>();catalog=ScanObservedFolder(warnings);RefreshBlocks();UpdateThumbnailLibrary();RefreshVisible();status.Text=files.Count+" immagini visibili · "+warnings.Count+" cartelle non accessibili";}
 void UpdateThumbnailLibrary(){
  string appData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  string directory=appData.Length==0?null:ThumbnailCache.ProjectDirectory(appData,projectPath,settings.Root);
  files.SetThumbnailLibrary(directory,AllAssetKeys().Select(SourcePath));
 }
 void UpdateThumbnailActivity(){
  files.SetThumbnailPlayerIdle(output==null&&previewOutput==null&&!videoPending
   &&(selectionVideo==null||selectionVideo.Paused||selectionVideo.Ended));
 }
 void RenderPreview(){
  DiscardProgramPreroll();PreservePreviewPlayback();StopSelectionVideo();
  int w=FrameWidth,h=FrameHeight;
  try{
   var placement=PlacementNow();
   previewPoster=selectedSource==null?null:Renderer.RenderImage(selectedSource,w,h,placement);
   pending=previewTransformFrame==null?previewPoster:
    Renderer.RepositionFrame(previewTransformFrame,previewTransformSize,previewTransformPlacement,w,h,placement);
   preview.SetFrame(pending==null?null:Renderer.ToBitmap(pending,w,h),w,h);
   ScheduleSelectionVideo();PrepareProgramVideo();PublishPreview();
   status.Text="Anteprima pronta - premi TAKE";
  }catch(Exception e){
   if(previewTransformFrame==null){
    pending=previewPoster=null;preview.SetFrame(null,w,h);PublishPreview();
   }
   status.Text=e.Message;
  }
 }
 void UpdateProgram(){if(output==null)return;var sent=output.ReadSentFrame(ref programSequence);if(sent!=null)program.SetFrame(Renderer.ToBitmap(sent,outW,outH),outW,outH);var live=output.ReadOnAirStatus();files.SetOnAir(live);onAirLabel.Text=(output.Error==null?"":"Ultimo inviato (ERRORE): ")+(live.Paths.Length==0?"trasparente":String.Join(" + ",Array.ConvertAll(live.Paths,AssetTitle)))+(live.Transitioning?" · dissolvenza":"");program.Heading=output.Error==null?"PROGRAMMA · frame inviati":"PROGRAMMA · ERRORE / fermo";program.Footer=output.Error==null?"":"Ultimo frame inviato · "+output.Error;program.Invalidate();status.Text=output.MediaError??(output.Error==null?"NDI attivo":"ERRORE NDI: "+output.Error);}
 void Toggle(){ToggleOutput(true);}
 void ToggleOutput(bool showError){if(output!=null){escapeGesture.Reset();bool clean=output.StopTransparent();BindCompanion(null);output=null;start.Text="Avvia flusso NDI";SetOutputControlLock();status.Text=clean?"Program arrestato dopo clear trasparente":"Program arrestato: errore durante il clear finale";files.SetOnAir(new OnAirStatus());onAirLabel.Text="nessun media";configNotice.Text="";program.Heading="PROGRAMMA · NDI arrestato";program.Footer="Nessuna trasmissione";program.SetFrame(null,outW,outH);RefreshPlacementForActiveFormat();status.Text=clean?"Program arrestato dopo clear trasparente":"Program arrestato: errore durante il clear finale";return;}try{programStartError=null;escapeGesture.Reset();string sourceName=NdiChannel.Validate(channelName.Text);if(previewOutput!=null&&String.Equals(sourceName,previewSourceName,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Il nome Programma coincide con il Preview attivo: arresta Preview prima di rinominare.");channelName.Text=sourceName;settings.ChannelName=sourceName;Save();outW=previewOutput==null?(int)width.Committed:previewW;outH=previewOutput==null?(int)height.Committed:previewH;activeProgramFps=previewOutput==null?(int)fps.Committed:previewFps;if(outW%2!=0)throw new ArgumentException("La larghezza deve essere pari.");programSequence=0;program.Heading="PROGRAMMA · avvio NDI";program.Footer="In attesa del primo frame inviato";program.SetFrame(null,outW,outH);activeProgramSourceName=sourceName;output=new Playout(new NdiSender(sourceName),outW,outH,activeProgramFps);BindCompanion(output);start.Text="Arresta flusso NDI";SetOutputControlLock();RenderPreview();}catch(Exception e){programStartError=e.Message;RefreshOutputIndicators();program.Heading="PROGRAMMA · NDI non avviato";program.Footer=e.Message;program.Invalidate();if(showError)MessageBox.Show(e.Message,"NDI");}}
 bool Cue(bool clear){if(output==null){status.Text="Avvia prima NDI.";return false;}if(output.Error!=null){status.Text="Invio fermo: arresta e riavvia NDI.";return false;}if(!clear&&pending==null){status.Text="Seleziona un'immagine valida.";return false;}string previous=clear||!swap.Checked?null:output.TargetPath;if(!clear&&VideoTools.IsVideo(SourcePath(selected))){try{var source=TakeProgramVideo();System.Threading.SpinWait.SpinUntil(()=>source.DecodedFrames>0||source.Error!=null,1500);if(source.Error!=null){source.Dispose();throw new IOException(source.Error);}output.CueSource(source,source.ReadFrame(),dissolve.Checked?(double)fade.Value/1000:0,selected);SwapPreview(previous);return true;}catch(Exception e){status.Text=e.Message;return false;}}output.Cue(clear?new byte[outW*outH*4]:pending,dissolve.Checked?(double)fade.Value/1000:0,clear?null:selected);SwapPreview(previous);return true;}
 bool AssetModified(string path){Placement p;double v;VideoCue cue;return settings.Images.TryGetValue(path,out p)&&p!=null&&(p.Scale!=1||p.X!=0||p.Y!=0||p.Loop)||settings.AudioGains.TryGetValue(path,out v)&&v!=0||settings.VideoSpeeds.TryGetValue(path,out v)&&v!=1||settings.VideoCues.TryGetValue(path,out cue)&&cue!=null&&(cue.InSeconds!=0||cue.OutSeconds!=0||!cue.AutoStart);}
 void Save(){files.RefreshIndicators(selected);UpdateResetPlacementColor();CaptureProjectControls();UpdateProjectTitle();try{Directory.CreateDirectory(Path.GetDirectoryName(state));string temp=state+".tmp";File.WriteAllText(temp,new JavaScriptSerializer{MaxJsonLength=16*1024*1024}.Serialize(settings));if(File.Exists(state))File.Replace(temp,state,null);else File.Move(temp,state);}catch(Exception e){status.Text="Preferenze non salvate: "+e.Message;}}
 [STAThread] public static void Main(){Application.EnableVisualStyles();Application.Run(new MainWindow());}
}
}
