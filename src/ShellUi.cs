// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
namespace ImageNdi {
public sealed class CommittedNumericUpDown:NumericUpDown {
 decimal committed;
 // Value validates and autocorrects the text being typed; Committed does not until the field is left.
 public decimal Committed {get{return UserEdit?committed:Value;}}
 protected override void OnEnter(EventArgs e){committed=Value;base.OnEnter(e);}
 protected override void OnValueChanged(EventArgs e){committed=Value;base.OnValueChanged(e);}
}
public partial class MainWindow {
 readonly Label folderName=new Label{Name="CurrentFolder",AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
 bool mainMenuActive;
 readonly MonitorRateLabel previewRates=new MonitorRateLabel("PreviewFrameRates");
 readonly MonitorRateLabel programRates=new MonitorRateLabel("ProgramFrameRates");
 Button[] resolutionPresets;
 Panel settingsStorage;TabControl settingsTabs;Form settingsWindow;CheckBox darkMode;Panel previewFrame,programFrame;readonly Label outputFormat=new Label{AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight};
 Button resetPlacementButton;
 void UpdateResetPlacementColor(){if(resetPlacementButton==null)return;bool dark=darkMode!=null&&darkMode.Checked;resetPlacementButton.BackColor=selected!=null&&AssetModified(selected)?(dark?Color.FromArgb(110,55,55):Color.FromArgb(255,210,210)):(dark?Color.FromArgb(38,40,44):SystemColors.Control);}
 static Button FindButton(Control parent,string text){foreach(Control child in parent.Controls){var button=child as Button;if(button!=null&&button.Text==text)return button;var nested=FindButton(child,text);if(nested!=null)return nested;}return null;}
 static FlowLayoutPanel ShellRow(){return new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(5,2,5,0),Margin=new Padding(0)};}
 static void MoveButton(Control from,Control to,string text,string renamed){var button=FindButton(from,text);if(button==null)throw new InvalidOperationException("Comando mancante: "+text);button.Text=renamed;if(renamed=="Reset posizione")button.Name="ResetPlacement";button.AutoSize=false;button.Height=28;button.Width=Math.Max(90,TextRenderer.MeasureText(renamed,button.Font).Width+22);button.Dock=DockStyle.None;to.Controls.Add(button);}
 static void ShellField(Control parent,string title,Control field){var pair=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,Margin=new Padding(0)};AddField(pair,title,field);parent.Controls.Add(pair);}
 static GroupBox OperationGroup(string name,string title,Control content){content.Dock=DockStyle.None;content.Margin=Padding.Empty;content.AutoSize=true;((FlowLayoutPanel)content).AutoSizeMode=AutoSizeMode.GrowAndShrink;var group=new GroupBox{Name=name,Text=title,Height=54,Width=content.PreferredSize.Width+12,Margin=new Padding(3,0,3,0),Padding=Padding.Empty};group.Controls.Add(content);content.Location=new Point(5,16);return group;}
 TableLayoutPanel CreateMainHeader(){
  var file=new ToolStripMenuItem("&File"){Name="FileMenu"};
  file.DropDownItems.Add("Nuovo progetto",null,delegate{if(ConfirmProjectChange())ApplyProject(new Settings(),null);});
  file.DropDownItems.Add("Apri progetto…",null,delegate{OpenProject();});
  file.DropDownItems.Add(new ToolStripSeparator());
  file.DropDownItems.Add("Salva progetto",null,delegate{WriteProject(false);});
  file.DropDownItems.Add("Salva con nome…",null,delegate{WriteProject(true);});

  var library=new ToolStripMenuItem("&Libreria"){Name="LibraryMenu"};
  library.DropDownItems.Add(SourceFolderMenu("Apri cartella",false));
  library.DropDownItems.Add("Aggiorna",null,delegate{Scan();});
  library.DropDownItems.Add(SourceFolderMenu("Ricollega cartella",true));
  library.DropDownItems.Add("Aggiungi cartella corrente ai preferiti",null,delegate{AddCurrentFolderFavorite();});

  var preferences=new ToolStripMenuItem("&Impostazioni"){Name="SettingsMenu"};
  preferences.DropDownItems.Add("Apri impostazioni…",null,delegate{ShowSettingsWindow();});
  preferences.DropDownItems.Add(alwaysOnTop);

  var menu=new MenuStrip{Name="MainMenu",Dock=DockStyle.Fill,Margin=Padding.Empty};
  menu.Items.AddRange(new ToolStripItem[]{file,library,preferences});
  menu.MenuActivate+=delegate{mainMenuActive=true;escapeGesture.Reset();};
  menu.MenuDeactivate+=delegate{mainMenuActive=false;};
  MainMenuStrip=menu;
  var header=new TableLayoutPanel{Name="MainHeader",Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,RowCount=2,ColumnCount=1,Margin=Padding.Empty};
  header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  header.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
  header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  var menuRow=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=4,RowCount=1,Margin=Padding.Empty};
  menuRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  menuRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  menuRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  menuRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));
  outputFormat.Margin=new Padding(0,0,8,0);
  menuRow.Controls.Add(menu,0,0);
  menuRow.Controls.Add(folderNotification,1,0);
  menuRow.Controls.Add(folderName,2,0);
  menuRow.Controls.Add(outputFormat,3,0);
  header.Controls.Add(menuRow,0,0);
  var stateBar=new TableLayoutPanel{Name="ProgramStateBar",Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=new Padding(10,0,10,0)};
  stateBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,85));
  stateBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  stateBar.Controls.Add(new Label{Text="IN ONDA:",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font(Font,FontStyle.Bold)},0,0);
  onAirLabel.AutoSize=false;onAirLabel.AutoEllipsis=true;onAirLabel.Dock=DockStyle.Fill;onAirLabel.TextAlign=ContentAlignment.MiddleLeft;
  stateBar.Controls.Add(onAirLabel,1,0);
  header.Controls.Add(stateBar,0,1);
  return header;
 }
 void InitializeShell(FlowLayoutPanel oldTop,FlowLayoutPanel oldBottom){
  var oldHeader=oldTop.Parent;var header=CreateMainHeader();
  settingsStorage=new Panel{Name="SettingsStorage",Visible=false};Controls.Add(settingsStorage);settingsTabs=new TabControl{Name="SettingsTabs",Dock=DockStyle.Fill};settingsStorage.Controls.Add(settingsTabs);
  var videoPage=new TabPage("Video e NDI");var videoPanel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16),AutoScroll=true};var format=ShellRow();format.Dock=DockStyle.None;format.AutoSize=true;format.AutoSizeMode=AutoSizeMode.GrowAndShrink;format.Height=34;ShellField(format,"Larghezza",width);ShellField(format,"Altezza",height);ShellField(format,"fps",fps);var presets=new Button[2];for(int i=0;i<2;i++){int w=i==0?1920:3840,h=i==0?1080:2160;var preset=new Button{Name="ResolutionPreset"+w+"x"+h,Text=w+"×"+h,AutoSize=true};preset.Click+=delegate{width.Value=w;height.Value=h;};format.Controls.Add(preset);presets[i]=preset;}resolutionPresets=presets;videoPanel.Controls.Add(format);AddButton(videoPanel,"Copia risoluzione Preview",CopyPreviewResolution);channelName.Width=420;previewChannelName.Width=420;channelName.Dock=previewChannelName.Dock=DockStyle.None;ShellField(videoPanel,"Nome NDI Program",channelName);ShellField(videoPanel,"Nome NDI Preview",previewChannelName);videoPanel.Controls.Add(new Label{Text="Arresta entrambi i flussi per cambiare formato. Il nome di ogni flusso si cambia quando è arrestato.",AutoSize=true,MaximumSize=new Size(620,0)});videoPanel.Controls.Add(configNotice);AddButton(videoPanel,"Salva impostazioni video",Save);videoPage.Controls.Add(videoPanel);settingsTabs.TabPages.Add(videoPage);
  darkMode=new CheckBox{Name="DarkMode",Text="Modalità scura",AutoSize=true,Checked=windowPreferences!=null&&windowPreferences.DarkMode};darkMode.CheckedChanged+=delegate{if(windowPreferences==null)windowPreferences=new WindowPreferences();windowPreferences.DarkMode=darkMode.Checked;ApplyShellTheme();SaveWindowPreferences();};videoPanel.Controls.Add(darkMode);
  var audioPage=new TabPage("Audio");var audioPanel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16)};audioNotice.MaximumSize=new Size(660,0);audioPanel.Controls.Add(audioNotice);AddButton(audioPanel,"Configura uscite Program e ascolto Preview…",delegate{RunSettingsAction(ShowAudioDialog);});audioPanel.Controls.Add(new Label{Text="Schede WDM/WASAPI o ASIO, coppie stereo e correzione video.\r\nGain per file, mute e vumeter rimangono nella schermata principale.",AutoSize=true});audioPage.Controls.Add(audioPanel);settingsTabs.TabPages.Add(audioPage);
  settingsTabs.TabPages.Add(CreateLibrarySettingsPage());
  var companionPage=new TabPage("Companion");var companionPanel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16),AutoScroll=true};companionStatus.MaximumSize=new Size(660,0);controlStatus.MaximumSize=new Size(660,0);companionPanel.Controls.Add(companionStatus);AddButton(companionPanel,"Notifiche TCP e test stringhe…",delegate{RunSettingsAction(ShowCompanionDialog);});companionPanel.Controls.Add(controlStatus);AddButton(companionPanel,"Comandi TCP in ingresso…",delegate{RunSettingsAction(ShowControlDialog);});companionPage.Controls.Add(companionPanel);settingsTabs.TabPages.Add(companionPage);
  var infoPage=new TabPage("Informazioni");var infoPanel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(16)};infoPanel.Controls.Add(new Label{Name="LicenseSummary",Text="NDIPlayer è distribuito con licenza MIT.\r\nCopyright © 2026 Michele Dallaglio.\r\nFFmpeg, NDI e le altre dipendenze hanno licenze proprie.",AutoSize=true,MaximumSize=new Size(650,0)});AddButton(infoPanel,"Leggi licenza MIT…",ShowMitLicense);MoveButton(oldTop,infoPanel,"Info","Versione e licenze…");foreach(Control child in oldTop.Controls.Cast<Control>().ToArray())if(child is LinkLabel)infoPanel.Controls.Add(child);infoPage.Controls.Add(infoPanel);settingsTabs.TabPages.Add(infoPage);settingsTabs.TabPages.Add(CreateCountdownSettingsPage());

  var operations=new FlowLayoutPanel{Name="OperationControls",Dock=DockStyle.Bottom,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoScroll=false,Padding=new Padding(5,2,5,2),Margin=Padding.Empty};
  var actions=ShellRow();actions.Name="SelectionActions";MoveButton(oldBottom,actions,"TAKE","TAKE");var take=FindButton(actions,"TAKE");take.Name="TakeButton";take.FlatStyle=FlatStyle.Flat;take.FlatAppearance.BorderSize=0;take.FlatAppearance.MouseOverBackColor=Color.FromArgb(220,0,0);take.FlatAppearance.MouseDownBackColor=Color.FromArgb(160,0,0);take.Font=new Font(take.Font.FontFamily,14,FontStyle.Bold);MoveButton(oldBottom,actions,"CLEAR","CLEAR");actions.Controls.Add(swap);remoteNumberStatus.AutoSize=true;actions.Controls.Add(remoteNumberStatus);operations.Controls.Add(OperationGroup("PlayoutGroup","Messa in onda",actions));var transition=ShellRow();transition.Controls.Add(dissolve);ShellField(transition,"Cambio ms",fade);ShellField(transition,"Clear Esc ms",escClearFade);operations.Controls.Add(OperationGroup("TransitionGroup","Transizioni",transition));
  var placement=ShellRow();ShellField(placement,"Scala %",scale);ShellField(placement,"Centro X",x);ShellField(placement,"Centro Y",y);MoveButton(oldBottom,placement,"Reset posizione","Reset posizione");operations.Controls.Add(OperationGroup("PlacementGroup","Posizione e scala",placement));var sound=ShellRow();ShellField(sound,"Gain video dB",audioGain);ShellField(sound,"Velocità video ×",videoSpeed);sound.Controls.Add(muteProgram);sound.Controls.Add(mutePreview);operations.Controls.Add(OperationGroup("SoundGroup","Audio e velocità",sound));
  videoCueControls.Controls.Add(videoLoop);operations.Controls.Add(OperationGroup("VideoCueGroup","Video: intervallo e lettura",videoCueControls));videoStatus.AutoSize=false;videoStatus.Width=120;videoStatus.Height=38;videoStatus.AutoEllipsis=true;videoStatus.Margin=new Padding(3,8,3,0);operations.Controls.Add(videoStatus);
  CenterOperationControls(operations);Resize+=delegate{ResizeOperationControls(operations,ClientSize.Width);PerformLayout();};
  InstallMonitorHeaders();Controls.Remove(oldHeader);oldHeader.Dispose();oldBottom.Controls.Remove(status);Controls.Remove(oldBottom);oldBottom.Dispose();Controls.Add(header);Controls.Add(operations);ResizeOperationControls(operations,ClientSize.Width);librarySplit.BringToFront();UpdateShellStatus();Disposed+=delegate{if(settingsWindow!=null)settingsWindow.Dispose();status.Dispose();settingsTabs.Dispose();};
  videoPanel.Controls.Add(new Label{Text="Motore grafico: "+Renderer.BackendName,AutoSize=true,MaximumSize=new Size(620,0)});
  resetPlacementButton=FindButton(operations,"Reset posizione");ApplyShellTheme();
 }
 static void ResizeOperationControls(FlowLayoutPanel operations,int widthAvailable){int available=Math.Max(1,widthAvailable-operations.Padding.Horizontal),used=0,rowHeight=0,total=operations.Padding.Vertical;foreach(Control item in operations.Controls){int width=item.Width+item.Margin.Horizontal,height=item.Height+item.Margin.Vertical;if(used>0&&used+width>available){total+=rowHeight;rowHeight=0;used=0;}used+=width;rowHeight=Math.Max(rowHeight,height);}int desired=total+rowHeight;if(operations.Height!=desired)operations.Height=desired;}
 static void CenterOperationControls(Control parent){foreach(Control child in parent.Controls){if(parent is FlowLayoutPanel){child.Anchor=AnchorStyles.None;child.Margin=new Padding(child.Margin.Left,3,child.Margin.Right,3);}CenterOperationControls(child);}}
 void InstallMonitorHeaders(){preview.ShowHeadingTitle=false;program.ShowHeadingTitle=false;preview.ShowResolutionText=false;program.ShowResolutionText=false;previewFrame=WrapMonitor(monitorSplit.Panel1,"PreviewFrame","PREVIEW",previewLamp,previewStart,previewOutputStatus,previewRates);programFrame=WrapMonitor(monitorSplit.Panel2,"ProgramFrame","PROGRAM",programLamp,start,programSource,programRates);}
 void CopyPreviewResolution(){if(output!=null||previewOutput!=null){configNotice.Text="Arresta entrambi i flussi prima di cambiare risoluzione.";return;}if(selected==null||selectedSource==null){configNotice.Text="Seleziona prima un asset valido nella Preview.";return;}try{Size size=VideoTools.IsVideo(SourcePath(selected))?VideoMetadata.Dimensions(SourcePath(selected)):selectedSource.Size;if(size.Width<16||size.Width>3840||size.Width%2!=0||size.Height<16||size.Height>2160)throw new ArgumentException("Risoluzione sorgente fuori dai limiti NDI (larghezza pari, 16–3840 × 16–2160).");width.Value=size.Width;height.Value=size.Height;configNotice.Text="Risoluzione Preview copiata: "+size.Width+" × "+size.Height+". FPS invariati.";Save();}catch(Exception e){configNotice.Text=e.Message;}}
 static Panel WrapMonitor(Control parent,string name,string title,Label lamp,Button button,Label source,MonitorRateLabel rates){
  var frame=new Panel{Name=name,Dock=DockStyle.Fill,Padding=new Padding(4)};
  foreach(Control child in parent.Controls.Cast<Control>().ToArray()){parent.Controls.Remove(child);frame.Controls.Add(child);}
  var bar=new Panel{Name=name+"Header",Dock=DockStyle.Top,Height=36,Padding=new Padding(6,3,6,3)};
  var heading=new Label{Name=name+"Title",Text=title,TextAlign=ContentAlignment.MiddleLeft,Font=new Font(SystemFonts.DefaultFont,FontStyle.Bold),AutoEllipsis=true};
  button.Dock=DockStyle.None;button.AutoSize=false;
  lamp.Dock=DockStyle.None;lamp.AutoSize=false;
  source.Dock=DockStyle.None;source.AutoSize=false;source.AutoEllipsis=true;source.TextAlign=ContentAlignment.MiddleLeft;
  bar.Controls.AddRange(new Control[]{heading,button,lamp,source,rates});
  Action layout=delegate{
   int left=bar.Padding.Left,top=bar.Padding.Top,height=Math.Max(1,bar.ClientSize.Height-bar.Padding.Vertical);
   heading.SetBounds(left,top,90,height);
   button.SetBounds(left+90,top,164,height);
   lamp.SetBounds(left+258,top,95,height);
   int statusWidth=Math.Max(0,bar.ClientSize.Width-bar.Padding.Horizontal-353);
   int ratesWidth=rates.Text.Length==0?0:Math.Min(statusWidth,rates.GetPreferredSize(Size.Empty).Width+8);
   source.SetBounds(left+353,top,statusWidth-ratesWidth,height);
   rates.SetBounds(left+353+source.Width,top,ratesWidth,height);
  };
  bar.Resize+=delegate{layout();};
  rates.TextChanged+=delegate{layout();};
  layout();
  frame.Controls.Add(bar);parent.Controls.Add(frame);return frame;
 }
 void ApplyShellTheme(){bool dark=darkMode!=null&&darkMode.Checked;Color surface=dark?Color.FromArgb(38,40,44):SystemColors.Control;Color text=dark?Color.Gainsboro:SystemColors.ControlText;ApplyThemeTree(this,surface,text);MainMenuStrip.BackColor=dark?surface:SystemColors.MenuBar;if(dark&&!SystemInformation.HighContrast)MainMenuStrip.Renderer=new DarkMenuRenderer();else MainMenuStrip.RenderMode=ToolStripRenderMode.System;librarySplit.Panel1.BackColor=Color.Black;UpdateResetPlacementColor();UpdateSearchIndicator();folderNotification.ForeColor=Color.Red;if(settingsWindow!=null)ApplyThemeTree(settingsWindow,surface,text);files.SetDarkMode(dark);RefreshOutputIndicators();}
 static void ApplyThemeTree(Control root,Color surface,Color text){if(root is PreviewCanvas||root is CountdownLabel||root is AudioMeterControl||root is VideoTransportBar)return;if(root is TextBox||root is NumericUpDown||root is ComboBox||root is ListBox||root is ListView){root.BackColor=surface==SystemColors.Control?SystemColors.Window:Color.FromArgb(52,54,58);root.ForeColor=text;}else if(root is TrackBar){root.BackColor=surface;root.ForeColor=text;}else if(root is Button){bool take=root.Name=="TakeButton";root.BackColor=take?Color.FromArgb(190,0,0):surface;root.ForeColor=take?Color.White:text;((Button)root).UseVisualStyleBackColor=false;}else if(root is Panel||root is TableLayoutPanel||root is FlowLayoutPanel||root is TabPage||root is TabControl||root is Form||root is GroupBox){root.BackColor=surface;root.ForeColor=text;}else if(root is Label||root is CheckBox){root.ForeColor=text;}foreach(Control child in root.Controls)ApplyThemeTree(child,surface,text);}
 void ApplyMonitorFrameColors(){Color programColor=output!=null&&output.Error==null?Color.FromArgb(150,20,25):Color.Black;Color previewColor=previewOutput!=null&&previewOutput.Error==null?Color.FromArgb(23,105,57):Color.Black;SetFrameColor(programFrame,programColor);SetFrameColor(previewFrame,previewColor);if(preview.BackColor!=previewColor)preview.BackColor=previewColor;}
 static void SetFrameColor(Panel frame,Color color){if(frame!=null)frame.BackColor=color;}
 TabPage CreateLibrarySettingsPage(){
  var page=new TabPage("Libreria");
  var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16)};
  var clear=new Button{Name="ClearThumbnailCache",Text="Svuota cache miniature",AutoSize=true};
  var feedback=new Label{AutoSize=true,MaximumSize=new Size(650,0)};
  clear.Click+=async delegate{
   clear.Enabled=false;
   feedback.Text="Svuotamento in corso…";
   try{
    await files.ClearThumbnailCache();
    feedback.Text=files.ThumbnailsEnabled
     ?"Cache del progetto svuotata. Le miniature visibili vengono ricreate."
     :"Cache del progetto svuotata.";
   }catch(Exception error){
    feedback.Text="Impossibile svuotare la cache del progetto. "+error.Message;
   }finally{clear.Enabled=true;}
  };
  panel.Controls.Add(new Label{Text="Miniature salvate su questo PC per il progetto corrente.",AutoSize=true});
  panel.Controls.Add(clear);
  panel.Controls.Add(feedback);
  page.Controls.Add(panel);
  return page;
 }
 void RunSettingsAction(Action action){var window=settingsWindow;if(window!=null)window.Hide();try{action();}finally{if(window!=null&&!window.IsDisposed){window.Show(this);window.Activate();}}}
 void ShowMitLicense(){try{string path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LICENSE");string license=System.IO.File.ReadAllText(path);MessageBox.Show(settingsWindow,license,"NDIPlayer — Licenza MIT",MessageBoxButtons.OK,MessageBoxIcon.Information);}catch(Exception e){MessageBox.Show(settingsWindow,"Impossibile leggere il file LICENSE: "+e.Message,"Licenza MIT",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
 void ShowSettingsWindow(){if(settingsWindow!=null&&!settingsWindow.IsDisposed){settingsWindow.Activate();return;}LoadCountdownEditor();settingsWindow=new Form{Text="Impostazioni NDIPlayer",Name="SettingsWindow",Size=new Size(800,460),MinimumSize=new Size(720,400),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};settingsWindow.Controls.Add(settingsTabs);settingsTabs.Visible=true;settingsWindow.FormClosed+=delegate{if(!IsDisposed){settingsStorage.Controls.Add(settingsTabs);Save();}settingsWindow=null;};ApplyShellTheme();settingsWindow.Show(this);}
 void UpdateShellStatus(){
  var stream=output??previewOutput;
  outputFormat.Text=stream==null?width.Committed+" × "+height.Committed+" · "+fps.Committed+"p":
   output!=null?outW+" × "+outH+" · "+activeProgramFps+"p":previewW+" × "+previewH+" · "+previewFps+"p";
  long now=Stopwatch.GetTimestamp();
  programRates.Update(output,output==null||output.Error!=null?null:output.CurrentVideo,now);
  previewRates.Update(previewOutput,selectionVideo,now);
  RefreshOutputIndicators();
 }
}

 sealed class DarkMenuRenderer : ToolStripProfessionalRenderer {
  internal DarkMenuRenderer():base(new Colors()){RoundedEdges=false;}
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
   e.TextColor=e.Item.Enabled?Color.Gainsboro:Color.FromArgb(155,157,162);
   base.OnRenderItemText(e);
  }
  protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){
   e.ArrowColor=e.Item.Enabled?Color.Gainsboro:Color.Gray;
   base.OnRenderArrow(e);
  }
  sealed class Colors : ProfessionalColorTable {
   readonly Color surface=Color.FromArgb(38,40,44),selected=Color.FromArgb(53,66,81),border=Color.FromArgb(81,87,96);
   public override Color MenuStripGradientBegin{get{return surface;}}
   public override Color MenuStripGradientEnd{get{return surface;}}
   public override Color ToolStripDropDownBackground{get{return surface;}}
   public override Color ImageMarginGradientBegin{get{return surface;}}
   public override Color ImageMarginGradientMiddle{get{return surface;}}
   public override Color ImageMarginGradientEnd{get{return surface;}}
   public override Color MenuBorder{get{return border;}}
   public override Color MenuItemBorder{get{return border;}}
   public override Color MenuItemSelected{get{return selected;}}
   public override Color MenuItemSelectedGradientBegin{get{return selected;}}
   public override Color MenuItemSelectedGradientEnd{get{return selected;}}
   public override Color MenuItemPressedGradientBegin{get{return selected;}}
   public override Color MenuItemPressedGradientMiddle{get{return selected;}}
   public override Color MenuItemPressedGradientEnd{get{return selected;}}
   public override Color SeparatorDark{get{return border;}}
   public override Color SeparatorLight{get{return surface;}}
  }
 }
}
